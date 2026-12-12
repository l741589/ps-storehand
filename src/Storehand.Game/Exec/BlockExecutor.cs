using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Storehand.Core.Exec;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Providers;
using Storehand.Game;
using Storehand.Select;

namespace Storehand.Exec
{
    internal sealed class ExecStats
    {
        public int Taken;
        public int Moved;
        public int Failed;
        public int SkippedStatements;
        public readonly List<string> Notes = new List<string>();

        public string Summary
        {
            get
            {
                return "taken=" + Taken + " moved=" + Moved + " failed=" + Failed + " skipped=" + SkippedStatements;
            }
        }
    }

    /// <summary>
    /// Executes one compiled block against the live world: take fills an implicit queue,
    /// put drains it through Mover. Conditions are evaluated through the field registry.
    /// </summary>
    internal sealed class BlockExecutor : IExecutorWorld
    {
        private const int MaxOperations = 200;
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

        private readonly Storehand.Select.Selector _selector;
        private readonly Mover _mover;
        private readonly FieldRegistry _fields;

        public BlockExecutor(Storehand.Select.Selector selector, Mover mover, FieldRegistry fields)
        {
            _selector = selector;
            _mover = mover;
            _fields = fields;
        }

        public sealed class RunResult
        {
            public bool Skipped;
            public readonly ExecStats Stats = new ExecStats();
            public string Error;
        }

        public RunResult Run(Block block)
        {
            var result = new RunResult();
            if (block == null)
            {
                result.Error = "block=null";
                return result;
            }

            var core = new Storehand.Core.Exec.Executor(this);
            Storehand.Core.Exec.ExecStats stats = core.Run(block);
            result.Skipped = core.ConditionFailed;
            result.Stats.Taken = stats.Taken;
            result.Stats.Moved = stats.Moved;
            result.Stats.Failed = stats.Failed;
            result.Stats.SkippedStatements = stats.Skipped;
            if (stats.Remaining > 0) result.Stats.Notes.Add("队列剩余 " + stats.Remaining);
            return result;
        }
        // ------------------------------------------------ IExecutorWorld adapter

        private sealed class ItemHandle : IItemHandle
        {
            public GameItem Item;

            public int Uid
            {
                get { return Item != null ? Item.uniqueId : 0; }
            }

            public bool IsAlive
            {
                get { return Item != null; }
            }
        }

        private sealed class ContainerHandle : IContainerHandle
        {
            public GameInventory Inventory;
            public string Key { get; set; }

            public IReadOnlyList<IItemHandle> Items
            {
                get
                {
                    var list = new List<IItemHandle>();
                    if (Inventory != null && Inventory.childItems != null)
                    {
                        for (int i = 0; i < Inventory.childItems.Count; i++)
                        {
                            GameItem item = Inventory.childItems[i];
                            if (item != null) list.Add(new ItemHandle { Item = item });
                        }
                    }
                    return list;
                }
            }
        }

        public List<IItemHandle> ResolveSourceItems(AddressSpec address, Cond with)
        {
            var result = new List<IItemHandle>();
            List<GameInventory> scope = Resolve(new[] { address }, with);
            for (int s = 0; s < scope.Count; s++)
            {
                GameInventory inventory = scope[s];
                if (inventory == null || inventory.childItems == null) continue;
                for (int i = 0; i < inventory.childItems.Count; i++)
                {
                    GameItem item = inventory.childItems[i];
                    if (item != null) result.Add(new ItemHandle { Item = item });
                }
            }
            return result;
        }

        public List<IContainerHandle> ResolveTargets(AddressSpec[] addresses, Cond with)
        {
            var result = new List<IContainerHandle>();
            List<GameInventory> scope = Resolve(addresses, with);
            for (int i = 0; i < scope.Count; i++)
            {
                if (scope[i] == null) continue;
                result.Add(new ContainerHandle { Inventory = scope[i], Key = scope[i].identifier });
            }
            return result;
        }

        public List<IItemHandle> ResolveLiquidItems(AddressSpec[] addresses, Cond cond)
        {
            var result = new List<IItemHandle>();
            List<GameItem> items = ResolveLiquidItemsCore(addresses, cond);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null) result.Add(new ItemHandle { Item = items[i] });
            }
            return result;
        }

        public List<IItemHandle> Pick(List<IItemHandle> candidates, NameSpec[] names, SortSpec sort)
        {
            var kept = new List<GameItem>();
            if (candidates != null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var handle = candidates[i] as ItemHandle;
                    if (handle == null || handle.Item == null) continue;
                    if (_selector.MatchesAny(handle.Item, names)) kept.Add(handle.Item);
                }
            }
            _selector.SortItems(kept, sort);

            var result = new List<IItemHandle>(kept.Count);
            for (int i = 0; i < kept.Count; i++) result.Add(new ItemHandle { Item = kept[i] });
            return result;
        }

        public bool EvalItem(Cond cond, IItemHandle item)
        {
            var handle = item as ItemHandle;
            if (handle == null || handle.Item == null) return false;
            return Eval(cond, new EvalContext(FieldScope.Item, handle.Item, null, 0));
        }

        public bool EvalContainer(Cond cond, IContainerHandle container)
        {
            var handle = container as ContainerHandle;
            if (handle == null) return false;
            GameItem owner = handle.Inventory != null ? handle.Inventory.parent as GameItem : null;
            return Eval(cond, new EvalContext(FieldScope.Container, null, owner, 0));
        }

        public bool EvalWorld(Cond cond)
        {
            return Eval(cond, new EvalContext(FieldScope.World, null, null, 0));
        }

        public bool TryMove(IItemHandle item, IContainerHandle target, out string reason)
        {
            reason = "无效句柄";
            var itemHandle = item as ItemHandle;
            var containerHandle = target as ContainerHandle;
            if (itemHandle == null || itemHandle.Item == null || containerHandle == null || containerHandle.Inventory == null)
            {
                return false;
            }
            return _mover.TryMove(itemHandle.Item, containerHandle.Inventory, out reason);
        }

        public long Pour(IItemHandle source, IItemHandle target)
        {
            var from = source as ItemHandle;
            var to = target as ItemHandle;
            if (from == null || to == null || from.Item == null || to.Item == null) return 0;

            long moved = 0;
            try
            {
                long before = LiquidTotal(from.Item);
                LiquidContainerHelper.TransferLiquid(to.Item, from.Item);
                long after = LiquidTotal(from.Item);
                moved = before - after;
                if (moved <= 0) moved = TransferParts(from.Item, to.Item);
            }
            catch (Exception e)
            {
                ShLog.Warn("pour: " + e.Message);
            }
            return moved;
        }

        public long FillFromFaucet(IItemHandle target)
        {
            if (!FaucetUnlocked())
            {
                ShLog.Info("[exec] 水龙头未解锁，跳过灌装");
                return 0;
            }
            var handle = target as ItemHandle;
            if (handle == null || handle.Item == null) return 0;
            long capacity = TagLong(handle.Item, "LIQUID_CONTAINER_CAPACITY");
            long before = LiquidTotal(handle.Item);
            long room = capacity - before;
            if (room <= 0) return 0;
            try
            {
                LiquidContainerHelper.AddLiquid(handle.Item, (int)room);
            }
            catch (Exception e)
            {
                ShLog.Warn("faucet: " + e.Message);
            }
            if (LiquidTotal(handle.Item) <= before) AddWaterPart(handle.Item, room);
            long after = LiquidTotal(handle.Item);
            return after > before ? after - before : 0;
        }

        private static bool FaucetUnlocked()
        {
            string[] ids = { "RUSTWATER_TAP", "GUTTERFLOW_TAP" };
            for (int i = 0; i < ids.Length; i++)
            {
                try
                {
                    object value = ModReflect.CallStatic(typeof(NetworkUpgrade), "IsUnlocked", new object[] { ids[i] });
                    if (value is bool && (bool)value) return true;
                }
                catch (Exception)
                {
                    // upgrade system unavailable on this version
                }
            }
            return false;
        }

        private static void AddWaterPart(GameItem item, long amount)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null) return;
            TagState tag;
            if (!state.TryGetTag("CURRENT_PART_WATER", out tag) || tag == null) return;
            tag.SetInt((int)(tag.valueInt + amount));
        }

        public long Drain(IItemHandle source)
        {
            var handle = source as ItemHandle;
            if (handle == null || handle.Item == null) return 0;
            long volume = LiquidTotal(handle.Item);
            if (volume <= 0) return 0;
            try
            {
                LiquidContainerHelper.RemoveVolume(handle.Item, (int)volume);
            }
            catch (Exception e)
            {
                ShLog.Warn("drain: " + e.Message);
            }

            // RemoveVolume still uses the legacy tags on 1.0.1.5; zero the parts ourselves.
            if (LiquidTotal(handle.Item) > 0) ZeroParts(handle.Item);
            long after = LiquidTotal(handle.Item);
            return after < volume ? volume - after : 0;
        }

        private static void ZeroParts(GameItem item)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null || state.dict == null) return;
            foreach (var pair in state.dict)
            {
                if (pair.Key != null && pair.Key.StartsWith("CURRENT_PART_") && pair.Value != null)
                    pair.Value.SetInt(0);
            }
        }

        public void Log(string message)
        {
            ShLog.Info("[exec] " + message);
        }
        private List<GameItem> ResolveLiquidItemsCore(AddressSpec[] addresses, Cond cond)
        {
            var found = new List<GameItem>();
            var seen = new HashSet<int>();
            if (addresses == null) return found;

            for (int a = 0; a < addresses.Length; a++)
            {
                AddressSpec address = addresses[a];
                if (address == null || address.Name == null) continue;

                NameSpec spec = address.Name;
                var candidates = new List<GameItem>();
                GameInventory root = null;
                bool isRoot = spec.Kind == NameKind.Bare && spec.Modifiers.Length == 0 &&
                              _selector.Roots.TryGetValue(spec.Text, out root) && root != null;
                if (isRoot)
                {
                    CollectLiquid(root, candidates);
                }
                else if (spec.Kind == NameKind.Backtick && int.TryParse(spec.Text, out int uid))
                {
                    List<GameItem> live = _selector.AllLiveItemsGraph();
                    for (int i = 0; i < live.Count; i++)
                    {
                        if (live[i] != null && live[i].uniqueId == uid) candidates.Add(live[i]);
                    }
                }
                else
                {
                    List<GameItem> live = _selector.AllLiveItemsGraph();
                    for (int i = 0; i < live.Count; i++)
                    {
                        if (_selector.Matches(live[i], spec)) candidates.Add(live[i]);
                    }
                }

                for (int i = 0; i < candidates.Count; i++)
                {
                    GameItem item = candidates[i];
                    if (item == null || !item.IsTag("LIQUID_CONTAINER_TAG")) continue;
                    if (!seen.Add(item.uniqueId)) continue;
                    if (cond != null && !Eval(cond, new EvalContext(FieldScope.Item, item, null, 0))) continue;
                    found.Add(item);
                }
            }
            return found;
        }

        private static void CollectLiquid(GameInventory inventory, List<GameItem> into)
        {
            if (inventory == null || inventory.childItems == null) return;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (item != null && item.IsTag("LIQUID_CONTAINER_TAG")) into.Add(item);
            }
        }

        private static bool IsNamed(AddressSpec[] addresses, string name)
        {
            if (addresses == null || addresses.Length != 1 || addresses[0] == null || addresses[0].Name == null) return false;
            NameSpec spec = addresses[0].Name;
            return spec.Kind == NameKind.Bare && string.Equals(spec.Text, name, StringComparison.OrdinalIgnoreCase);
        }

        private static long LiquidTotal(GameItem item)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null || state.dict == null) return 0;
            long total = 0;
            foreach (var pair in state.dict)
            {
                if (pair.Key != null && pair.Key.StartsWith("CURRENT_PART_") && pair.Value != null)
                    total += pair.Value.valueInt;
            }
            return total;
        }

        private static long TagLong(GameItem item, string key)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null) return 0;
            TagState tag;
            if (!state.TryGetTag(key, out tag) || tag == null) return 0;
            return tag.valueInt;
        }

        /// <summary>
        /// Moves liquid by rewriting CURRENT_PART_* tags proportionally. Returns the volume moved.
        /// </summary>
        private static long TransferParts(GameItem source, GameItem target)
        {
            long sourceTotal = LiquidTotal(source);
            if (sourceTotal <= 0) return 0;

            long capacity = TagLong(target, "LIQUID_CONTAINER_CAPACITY");
            long room = capacity - LiquidTotal(target);
            if (room <= 0) return 0;

            long amount = Math.Min(sourceTotal, room);
            if (amount <= 0) return 0;

            TagSystem from = source.modifiedState ?? source.state;
            TagSystem to = target.modifiedState ?? target.state;
            if (from == null || from.dict == null || to == null || to.dict == null) return 0;

            long moved = 0;
            foreach (var pair in from.dict)
            {
                if (pair.Key == null || !pair.Key.StartsWith("CURRENT_PART_") || pair.Value == null) continue;
                long part = pair.Value.valueInt;
                if (part <= 0) continue;

                long share = part * amount / sourceTotal;
                if (share <= 0) continue;

                TagState destination;
                if (!to.TryGetTag(pair.Key, out destination) || destination == null) continue;

                pair.Value.SetInt((int)(part - share));
                destination.SetInt(destination.GetInt() + (int)share);
                moved += share;
            }
            return moved;
        }

        // ---------------------------------------------------------- conditions

        internal readonly struct EvalContext
        {
            public readonly FieldScope Scope;
            public readonly GameItem Item;
            public readonly GameItem Container;
            public readonly int Depth;

            public EvalContext(FieldScope scope, GameItem item, GameItem container, int depth)
            {
                Scope = scope;
                Item = item;
                Container = container;
                Depth = depth;
            }
        }

        public bool Eval(Cond cond, in EvalContext ctx)
        {
            if (cond == null) return true;

            var and = cond as CondAnd;
            if (and != null) return Eval(and.Left, in ctx) && Eval(and.Right, in ctx);

            var or = cond as CondOr;
            if (or != null) return Eval(or.Left, in ctx) || Eval(or.Right, in ctx);

            var not = cond as CondNot;
            if (not != null) return !Eval(not.Inner, in ctx);

            var has = cond as CondHas;
            if (has != null) return EvalHas(has, in ctx);

            var cmp = cond as CondCompare;
            if (cmp != null) return EvalCompare(cmp, in ctx);

            var like = cond as CondLike;
            if (like != null) return EvalLike(like, in ctx);

            var regexp = cond as CondRegexp;
            if (regexp != null) return EvalRegexp(regexp, in ctx);

            var @in = cond as CondIn;
            if (@in != null) return EvalIn(@in, in ctx);

            return false;
        }

        private bool EvalHas(CondHas has, in EvalContext ctx)
        {
            var scope = new List<GameInventory>();
            if (has.Subject == null)
            {
                if (ctx.Container == null) return false;
                GameInventory inventory = Storehand.Select.Selector.InventoryOf(ctx.Container);
                if (inventory == null) return false;
                scope.Add(inventory);
            }
            else
            {
                scope = _selector.Resolve(new[] { has.Subject }, null);
            }
            if (scope.Count == 0) return false;

            NameSpec[] names = has.What != null ? has.What.Items : null;
            int count = 0;
            for (int i = 0; i < scope.Count; i++) count += _selector.Pick(new[] { scope[i] }, names, SortSpec.Default, null).Count;

            if (!has.HasComparison) return count > 0;
            return CompareNumber(count, has.Op, has.Count);
        }

        private bool EvalCompare(CondCompare cmp, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(cmp.Path, in ctx, out value)) return false;
            if (cmp.ImplicitTrue) return ToBool(value);
            return Compare(value, cmp.Op, cmp.Value);
        }

        private bool EvalLike(CondLike like, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(like.Path, in ctx, out value)) return false;
            string pattern = "^" + Regex.Escape(like.Pattern).Replace("%", ".*").Replace("_", ".") + "$";
            return MatchString(value, pattern, true);
        }

        private bool EvalRegexp(CondRegexp regexp, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(regexp.Path, in ctx, out value)) return false;
            return MatchString(value, regexp.Pattern, false);
        }

        private bool EvalIn(CondIn @in, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(@in.Path, in ctx, out value)) return false;
            for (int i = 0; i < @in.Values.Length; i++)
            {
                if (Compare(value, CompareOp.Equal, @in.Values[i])) return true;
            }
            return false;
        }

        private bool TryRead(FieldPath path, in EvalContext ctx, out FieldValue value)
        {
            value = default(FieldValue);
            if (path == null || path.IsEventField) return false;

            FieldContext fctx = ctx.Scope == FieldScope.Container
                ? FieldContext.ForContainer(ctx.Container, ctx.Depth)
                : FieldContext.ForItem(ctx.Item, ctx.Depth);
            if (ctx.Scope == FieldScope.World) fctx = FieldContext.World();

            return _fields.TryGet(in fctx, path.Name, out value);
        }

        // --------------------------------------------------------- comparison

        private static bool Compare(FieldValue field, CompareOp op, ValueLiteral literal)
        {
            if (literal == null) return false;

            if (field.Kind == FieldKind.Set)
            {
                bool contains = SetContains(field, literal.Text);
                switch (op)
                {
                    case CompareOp.Equal: return contains;
                    case CompareOp.NotEqual: return !contains;
                    default: return false;
                }
            }

            if (field.Kind == FieldKind.Bool || literal.Kind == ValueKind.Bool)
            {
                bool expected = literal.Kind == ValueKind.Bool ? literal.BoolValue : true;
                bool equal = field.Kind == FieldKind.Bool && field.BoolValue == expected;
                switch (op)
                {
                    case CompareOp.NotEqual: return !equal;
                    default: return equal;
                }
            }

            if (field.Kind == FieldKind.String || literal.Kind == ValueKind.String || literal.Kind == ValueKind.Identifier)
            {
                string a = field.Kind == FieldKind.String ? field.StringValue : field.AsLong().ToString();
                string b = literal.Text ?? string.Empty;
                int cmp = string.CompareOrdinal(a, b);
                return Apply(cmp, op);
            }

            return CompareNumber(field.AsDouble(), op, LiteralNumber(literal));
        }

        private static bool CompareNumber(double actual, CompareOp op, double expected)
        {
            int cmp = actual.CompareTo(expected);
            return Apply(cmp, op);
        }

        private static bool Apply(int cmp, CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return cmp == 0;
                case CompareOp.NotEqual: return cmp != 0;
                case CompareOp.Less: return cmp < 0;
                case CompareOp.LessEqual: return cmp <= 0;
                case CompareOp.Greater: return cmp > 0;
                case CompareOp.GreaterEqual: return cmp >= 0;
            }
            return false;
        }

        private static double LiteralNumber(ValueLiteral literal)
        {
            switch (literal.Kind)
            {
                case ValueKind.Int: return literal.IntValue;
                case ValueKind.Decimal: return literal.Number;
                case ValueKind.Volume:
                    switch (literal.Unit)
                    {
                        case VolumeUnit.Liter: return literal.Number * 1000000d;
                        case VolumeUnit.Milliliter: return literal.Number * 1000d;
                        default: return literal.Number;
                    }
                case ValueKind.Percent: return literal.Number;
                default: return 0d;
            }
        }

        private static bool SetContains(FieldValue field, string text)
        {
            if (field.SetValue == null || text == null) return false;
            foreach (string item in field.SetValue)
            {
                if (string.Equals(item, text, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool ToBool(FieldValue value)
        {
            if (value.Kind == FieldKind.Bool) return value.BoolValue;
            if (value.IsNumeric) return value.AsLong() != 0;
            if (value.Kind == FieldKind.Set) return value.SetValue != null && value.SetValue.Count > 0;
            return !string.IsNullOrEmpty(value.StringValue);
        }

        private static bool MatchString(FieldValue value, string pattern, bool isLike)
        {
            if (value.Kind == FieldKind.Set && value.SetValue != null)
            {
                foreach (string item in value.SetValue)
                {
                    if (MatchText(item, pattern, isLike)) return true;
                }
                return false;
            }
            return MatchText(value.StringValue ?? "", pattern, isLike);
        }

        private static bool MatchText(string text, string pattern, bool isLike)
        {
            if (text == null) return false;
            try
            {
                if (isLike) return Regex.IsMatch(text, pattern, RegexOptions.None, RegexTimeout);
                return Regex.IsMatch(text, "^(?:" + pattern + ")$", RegexOptions.None, RegexTimeout);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------ helpers

        private List<GameInventory> Resolve(AddressSpec[] addresses, Cond with)
        {
            List<GameInventory> scope = _selector.Resolve(addresses, null);
            if (with == null || scope.Count == 0) return scope;

            var kept = new List<GameInventory>();
            for (int i = 0; i < scope.Count; i++)
            {
                GameInventory inventory = scope[i];
                GameItem container = inventory.parent as GameItem;
                var ctx = container != null
                    ? new EvalContext(FieldScope.Container, null, container, 0)
                    : new EvalContext(FieldScope.World, null, null, 0);
                if (Eval(with, in ctx)) kept.Add(inventory);
            }
            return kept;
        }
    }
}
