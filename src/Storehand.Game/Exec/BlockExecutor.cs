using System;
using System.Collections.Generic;
using Storehand.Providers;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Exec;
using Storehand.Events;
using Storehand.Select;
using System.Linq;

namespace Storehand.Game
{
    /// <summary>
    /// Executes SCRIPT_SPEC v0.41 blocks: `take` fills the `memory` staging list (or moves
    /// directly with `to`), `put` drains memory, `within` scopes both sides, verbs act
    /// on items and `pour` handles liquid containers plus the faucet/drain special words.
    /// </summary>
    internal sealed partial class BlockExecutor
    {
        private readonly Selector _selector;
        private readonly Mover _mover;
        private readonly FieldRegistry _fields;
        private readonly CondEvaluator _conds;

        public BlockExecutor(Selector selector, Mover mover, FieldRegistry fields)
        {
            _selector = selector;
            _mover = mover;
            _fields = fields;
            _conds = new CondEvaluator(fields);
        }

#if STOREHAND_DEV_BUILD
        internal Action<GameItem, int> Observe;
#endif

        public sealed class RunResult
        {
            public bool Skipped;
            public string Error;
            public readonly Storehand.Exec.ExecStats Stats = new Storehand.Exec.ExecStats();
        }

        private sealed class Context
        {
            public readonly Dictionary<GameItem, int> Depths = new Dictionary<GameItem, int>();
            public readonly List<GameItem> Memory = new List<GameItem>();
            public readonly List<List<Hit>> Scopes = new List<List<Hit>>();
            public readonly GameEvent Event;
            public bool Aborted;
            public PartTotals Totals;

            public Context(GameEvent evt)
            {
                Event = evt;
            }
        }

#if STOREHAND_DEV_BUILD
        public RunResult Run(Block block, GameEvent evt = null) => Compile(block).Execute(evt);
#endif

        private delegate void ActionStep(Context context, RunResult result);
        private delegate void SortStep(List<GameItem> items, Dictionary<GameItem, int> depths, PartTotals totals);

        internal sealed class CompiledBlock
        {
            public string Path;
            public int Line;
            public IReadOnlyList<string> Hooks;
            public Func<GameEvent, RunResult> Execute;
            public override string ToString() => Path + ":" + Line;
        }

        internal CompiledBlock Compile(Block block, bool releaseScene = false)
        {
            var language = block.Language;
            var when = Filter(block.When);
            ActionStep body;
            bindingLanguage = language;
            try { body = CompileSequence(block.Statements, block.Path); }
            finally { bindingLanguage = null; }
            var hooks = block.Hooks.Hooks.ToArray();
            return new CompiledBlock
            {
                Path = block.Path, Line = block.Line, Hooks = hooks,
                Execute = evt =>
                {
                    try { return ExecuteBlock(evt); }
                    finally
                    {
                        if (releaseScene) _selector.BindScene(Array.Empty<string>());
                    }
                }
            };

            RunResult ExecuteBlock(GameEvent evt)
            {
                var result = new RunResult();
                _selector.Language = language;
                _selector.RebuildRoots();
                if (hooks.Length == 0 || !_selector.Active || (when != null && !when(QueryTarget.World(evt))))
                {
                    result.Skipped = true;
                    return result;
                }
                var context = new Context(evt);
                try { body(context, result); }
                catch (Exception error)
                {
                    result.Error = error.Message;
                    ShLog.Warn("[exec] " + result.Error);
                }
                finally
                {
                    if (context.Memory.Count > 0)
                        ShLog.Info("[exec] 暂存剩余 " + context.Memory.Count + " 件（块结束清空）");
                }
                return result;
            }
        }

        private ActionStep CompileSequence(IEnumerable<Statement> statements, string path)
        {
            var steps = statements.Select(s => (Run: CompileStatement(s, path),
                Location: path + ":" + s.Line + ":" + s.Column + " " + s.Keyword)).ToArray();
            return (ctx, result) =>
            {
                foreach (var step in steps)
                {
                    if (ctx.Aborted) break;
                    if (ctx.Memory.Count > 0)
                        ctx.Memory.RemoveAll(item => item == null || item.parentInventory == null);
                    try { step.Run(ctx, result); }
                    catch (Exception error) when (!(error is StatementError))
                    {
                        throw new StatementError(step.Location, error);
                    }
                }
            };
        }

        private sealed class StatementError : Exception
        {
            public StatementError(string location, Exception cause) : base(location + ": " + cause.Message, cause) { }
        }

        private ActionStep CompileStatement(Statement statement, string path)
        {
            if (statement is Take take)
            {
                var source = Source(take.Source);
                var to = Addresses(take.To);
                var sort = CompileSort(take.Sort);
                var limit = take.Count;
                var overflow = take.Overflow;
                return (ctx, result) => RunTake(source, to, sort, limit, overflow, ctx, result);
            }
            if (statement is Put put)
            {
                var what = Selection(put.What);
                var where = Filter(put.Where);
                var to = Addresses(put.To);
                var sort = CompileSort(put.Sort);
                var limit = put.Count;
                var overflow = put.Overflow;
                return (ctx, result) => RunPut(what, where, to, sort, limit, overflow, ctx, result);
            }
            if (statement is Forget) return (ctx, _) =>
            {
                if (ctx.Memory.Count > 0) ShLog.Info("[exec] forget 清空暂存 " + ctx.Memory.Count + " 件");
                ctx.Memory.Clear();
            };
            if (statement is Within within)
            {
                var scope = Addresses(within.Scope);
                var body = CompileSequence(within.Body, path);
                return (ctx, result) =>
                {
                    var spaces = Expand(scope, Scope(ctx), ctx);
                    if (spaces.Count == 0) { result.Stats.SkippedStatements++; return; }
                    ctx.Scopes.Add(spaces);
                    try { body(ctx, result); }
                    finally { ctx.Scopes.RemoveAt(ctx.Scopes.Count - 1); }
                };
            }
            if (statement is Verb verb)
            {
                var target = Source(verb.Target);
                var action = CompileVerb(verb.VerbKind);
                return (ctx, result) => RunVerb(target, action, ctx, result);
            }
            if (statement is Pin pin)
            {
                var target = Source(pin.Target);
                bool state = pin.State;
                return (ctx, result) => RunPin(target, state, ctx, result);
            }
            if (statement is UseOn use)
            {
                var source = Source(use.Source);
                var target = Source(use.Target);
                return (ctx, result) => RunUseOn(source, target, ctx, result);
            }
            if (statement is Pour pour)
            {
                var from = Source(pour.From.Ref);
                var to = Source(pour.To.Ref);
                bool faucet = pour.From.Faucet, drain = pour.To.Drain;
                return (ctx, result) => RunPour(from, to, faucet, drain, ctx, result);
            }
            throw new InvalidOperationException(statement.Keyword);
        }

        private void RunTake(SourcePlan source, AddressPlan[] to, SortStep sort, int? limit, Overflow overflow, Context context, RunResult result)
        {
            context.Totals = new PartTotals();
            var candidates = Collect(source.From, source.What, source.Where, context);
            candidates.RemoveAll(item => !Mover.CanTake(item));
            sort?.Invoke(candidates, context.Depths, context.Totals);
            context.Totals = null;
            if (limit.HasValue && candidates.Count > limit.Value)
            {
                candidates.RemoveRange(limit.Value, candidates.Count - limit.Value);
            }

            if (candidates.Count == 0)
            {
                result.Stats.SkippedStatements++;
                return;
            }

#if STOREHAND_DEV_BUILD
            if (Observe != null)
                foreach (var candidate in candidates)
                    Observe(candidate, context.Depths.TryGetValue(candidate, out var depth) ? depth : 0);
#endif
            if (to == null || to[0].Memory)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (AddToMemory(context, candidates[i])) result.Stats.Taken++;
                }
                return;
            }

            var destinations = Destinations(to, context);
            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];

                var status = MoveOne(item, destinations, result);
                if (status == MoveStatus.Moved) RemoveFromMemory(context, item);
                if (status == MoveStatus.Full)
                {
                    if (overflow == Overflow.Stop)
                    {
                        context.Aborted = true;
                        return;
                    }
                }
            }
        }

        private void RunPut(SelectionPlan what, TargetPredicate where, AddressPlan[] to, SortStep sort, int? limit, Overflow overflow, Context context, RunResult result)
        {
            context.Totals = new PartTotals();
            var candidates = Collect(MemorySource, what, where, context);
            candidates.RemoveAll(i => !Mover.CanTake(i));
            var destinations = Destinations(to, context);
            sort?.Invoke(candidates, null, context.Totals);
            context.Totals = null;
            if (limit.HasValue && candidates.Count > limit.Value)
            {
                candidates.RemoveRange(limit.Value, candidates.Count - limit.Value);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];

                var status = MoveOne(item, destinations, result);
                if (status == MoveStatus.Moved)
                {
                    RemoveFromMemory(context, item);
                }
                else if (status == MoveStatus.Full && overflow == Overflow.Stop)
                {
                    context.Aborted = true;
                    return;
                }
            }
        }

        private enum MoveStatus { Moved, Skipped, Full }

        private sealed class Destination
        {
            public List<GameInventory> Spaces;
            public GameItem Machine;
            public CellSpec Cell;
        }

        private List<Destination> Destinations(AddressPlan[] addresses, Context context)
        {
            var result = new List<Destination>();
            var scope = Scope(context);
            foreach (var addr in addresses)
            foreach (var hit in Expand(new[] { addr }, scope, context))
                result.Add(new Destination { Spaces = hit.Spaces, Cell = addr.Cell,
                    Machine = addr.Machine ? hit.Item : null });
            return result;
        }

        private MoveStatus MoveOne(GameItem item, List<Destination> destinations, RunResult result)
        {
            if (!Mover.CanTake(item)) return MoveStatus.Skipped;
            foreach (var destination in destinations)
            {
                var targets = destination.Spaces;
                var cell = destination.Cell;
                var machine = destination.Machine;
                if (cell.Kind == CellKind.Keep && item.modifiedShape != null)
                    cell = new CellSpec(CellKind.At, item.modifiedShape.minX, item.modifiedShape.minY, 0, false);
                if (machine != null)
                {
                    if (targets.Contains(item.parentInventory) && cell.Kind == CellKind.Auto) return MoveStatus.Moved;
                    if (cell.Kind != CellKind.At)
                    {
                        if (!_mover.TryRoute(item, machine, targets, out _)) continue;
                        result.Stats.Moved++;
                        return MoveStatus.Moved;
                    }
                    var chosen = machine.TryFindOneValidInventorySlot(item)?.inventory;
                    if (!targets.Contains(chosen)) continue;
                    targets = new List<GameInventory> { chosen };
                }
                foreach (var target in targets)
                {
                    if (target is GameSlotInventory && cell.Kind == CellKind.At)
                    {
                        if (cell.X != 0 || cell.Y != 0 || cell.Rot != 0 || cell.Flip) continue;
                        if (target == item.parentInventory) return MoveStatus.Moved;
                        if (!_mover.TryMove(item, target, out _)) continue;
                        result.Stats.Moved++;
                        return MoveStatus.Moved;
                    }
                    var shape = item.modifiedShape;
                    if (target == item.parentInventory && (cell.Kind != CellKind.At ||
                        (shape?.minX == cell.X && shape.minY == cell.Y &&
                        (cell.Rot == 0 || shape.orientation == cell.Rot / 90) && (!cell.Flip || shape.flipped))))
                        return MoveStatus.Moved;
                    if (target != item.parentInventory && !Mover.CanPut(item, target)) continue;
                    bool moved = cell.Kind == CellKind.At
                        ? _mover.TryMoveToCell(item, target, cell.X, cell.Y, cell.Rot, cell.Flip, out _)
                        : _mover.TryMove(item, target, out _);
                    if (!moved) continue;
                    result.Stats.Moved++;
                    return MoveStatus.Moved;
                }
            }
            result.Stats.Failed++;
            return MoveStatus.Full;
        }

        // ------------------------------------------------------------- select

#if STOREHAND_DEV_BUILD
        internal void Sort(List<GameItem> items, SortKeySpec sort, Dictionary<GameItem, int> depths, PartTotals totals = null)
            => CompileSort(sort)?.Invoke(items, depths, totals);
#endif

        private SortStep CompileSort(SortKeySpec sort)
        {
            if (sort == null || !sort.Specified) return null;
            var key = sort.Path == "basevalue" ? "base_value" : sort.Path;
            var kind = sort.BoundKind ?? FieldKind.Item;
            var definition = _fields.Definition(kind, key);
            if (!_fields.Sortable(definition)) throw new InvalidOperationException("Cannot sort by " + key);
            var ordered = (IOrdered)_fields.Kind(definition.Kind);
            bool descending = sort.Descending;
            var reader = _fields.Bind(kind, key);
            return (items, depths, totals) =>
            {
                var values = new Dictionary<GameItem, FieldValue>();
                var order = new Dictionary<GameItem, int>();
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    order[item] = i;
                    int depth = 0;
                    depths?.TryGetValue(item, out depth);
                    var ctx = kind == FieldKind.Inventory ? QueryTarget.ForItem(item, depth, null, totals)
                        : QueryTarget.ForSelection(item, null, depth, null, totals);
                    if (!ctx.TryResolve(kind, out var receiver) || !(reader.Read(receiver, ctx.Context) is FieldValue value)) continue;
                    if (value.Kind != definition.Kind) throw new InvalidOperationException("Field kind mismatch: " + key);
                    var language = _selector.Language;
                    if (language != null && value.Kind == FieldKind.String)
                    {
                        if ((key == "name" || key == "item:name") && !GeneralHelper.HasCustomName(item))
                            value = FieldValue.String(language.Display("item", item.identifier));
                        else if (definition.ValueCatalog != null)
                            value = FieldValue.String(language.Display(definition.ValueCatalog, (string)value.Receiver));
                    }
                    values[item] = value;
                }
                items.Sort((a, b) =>
                {
                    bool left = values.TryGetValue(a, out var x);
                    bool right = values.TryGetValue(b, out var y);
                    if (left != right) return left ? -1 : 1;
                    if (!left) return order[a].CompareTo(order[b]);
                    int c = descending ? ordered.CompareSame(y, x) : ordered.CompareSame(x, y);
                    return c == 0 ? order[a].CompareTo(order[b]) : c;
                });
            };
        }

        // --------------------------------------------------------------- verbs

        private static Action<GameItem, RunResult> CompileVerb(VerbKind verb)
        {
            switch (verb)
            {
                case VerbKind.Activate: return (item, result) =>
                {
                    if (item.MayActivateSlotItem() && item.CanActivateSlotItem()) item.ActivateSlotItem();
                    else { result.Stats.SkippedStatements++; ShLog.Info("[exec] activate 跳过: " + Selector.DisplayName(item)); }
                };
                case VerbKind.Toggle: return (item, result) =>
                {
                    if (item.MayToggleSlotItem() && item.CanToggleSlotItem()) item.ToggleSlotItem();
                    else { result.Stats.SkippedStatements++; ShLog.Info("[exec] toggle 跳过: " + Selector.DisplayName(item)); }
                };
                default: return (item, result) =>
                {
                    if (item.TryUnloadAll(true) == null)
                    { result.Stats.SkippedStatements++; ShLog.Info("[exec] unload 跳过: " + Selector.DisplayName(item)); }
                };
            }
        }

        private void RunVerb(SourcePlan target, Action<GameItem, RunResult> action, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(target, context);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];

                action(item, result);
                if (target.FromMemory) RemoveFromMemoryIfGone(context, item);
            }
        }

        private void RunPin(SourcePlan target, bool state, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(target, context);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];

                if (!ItemPinHelper.MayPin(item)) { result.Stats.SkippedStatements++; continue; }
                ItemPinHelper.SetPinned(item, state);
            }
        }

        private void RunUseOn(SourcePlan from, SourcePlan to, Context context, RunResult result)
        {
            List<GameItem> sources = ResolveItems(from, context);
            List<GameItem> targets = ResolveItems(to, context);
            for (int i = 0; i < sources.Count; i++)
            {
                GameItem source = sources[i];
                GameItem target = null;
                for (int k = 0; k < targets.Count; k++)
                {
                    if (targets[k] != null && source.CanTarget(targets[k])) { target = targets[k]; break; }
                }

                if (target == null || !source.MayTarget(target))
                {
                    result.Stats.SkippedStatements++;
                    ShLog.Info("[exec] use 跳过: " + Selector.DisplayName(source) + "（没有可作用目标）");
                    continue;
                }
                source.Target(target);
                if (from.FromMemory) RemoveFromMemoryIfGone(context, source);
                if (to.FromMemory) RemoveFromMemoryIfGone(context, target);
            }
        }

        // --------------------------------------------------------------- pour

        private void RunPour(SourcePlan from, SourcePlan to, bool faucet, bool drain, Context context, RunResult result)
        {

            if ((faucet && _selector.Fixture("faucet") == null) ||
                (drain && _selector.Fixture("drain") == null))
            {
                result.Stats.SkippedStatements++;
                return;
            }
            var sources = ResolveItems(from, context);
            var targets = ResolveItems(to, context);
            int before = result.Stats.Moved;
            if (faucet)
            {
                foreach (var target in targets)
                    if (LiquidOps.FillFromFaucet(target) > 0) result.Stats.Moved++;
            }
            else foreach (var source in sources)
            {
                if (drain)
                {
                    if (LiquidOps.Drain(source) > 0) result.Stats.Moved++;
                }
                else foreach (var target in targets)
                {
                    if (LiquidOps.Total(source) <= 0) break;
                    if (source != target && LiquidOps.Pour(source, target) > 0) result.Stats.Moved++;
                }
                if (from.FromMemory) RemoveFromMemoryIfGone(context, source);
            }
            if (result.Stats.Moved == before) result.Stats.SkippedStatements++;
        }

        // ------------------------------------------------------------- memory

        private static bool AddToMemory(Context context, GameItem item)
        {
            if (item == null) return false;
            for (int i = 0; i < context.Memory.Count; i++)
            {
                if (context.Memory[i] != null && context.Memory[i].uniqueId == item.uniqueId) return false;
            }
            context.Memory.Add(item);
            return true;
        }

        private static void RemoveFromMemory(Context context, GameItem item)
        {
            for (int i = 0; i < context.Memory.Count; i++)
            {
                if (context.Memory[i] != null && item != null && context.Memory[i].uniqueId == item.uniqueId)
                {
                    context.Memory.RemoveAt(i);
                    return;
                }
            }
        }

        private static void RemoveFromMemoryIfGone(Context context, GameItem item)
        {
            if (item == null)
            {
                return;
            }
            if (item.parentInventory == null) RemoveFromMemory(context, item);
        }

        private List<GameItem> ResolveItems(SourcePlan itemRef, Context context)
        {
            if (itemRef == null) return new List<GameItem>();
            return Collect(itemRef.From, itemRef.What, itemRef.Where, context);
        }

        private static void AddUnique(List<GameItem> list, GameItem item)
        {
            if (item == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].uniqueId == item.uniqueId) return;
            }
            list.Add(item);
        }

    }
}
