using System;
using System.Collections.Generic;
using Storehand.Providers;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Exec;
using Storehand.Events;
using Storehand.Select;
using SelectorSpec = Storehand.Core.Lang.SelectorSpec;

namespace Storehand.Game
{
    /// <summary>
    /// Executes SCRIPT_SPEC v0.41 blocks: `take` fills the `memory` staging list (or moves
    /// directly with `to`), `put` drains memory, `within` scopes both sides, verbs act
    /// on items and `pour` handles liquid containers plus the faucet/drain special words.
    /// </summary>
    internal sealed partial class LegacyBlockExecutor
    {
        private readonly LegacySelector _selector;
        private readonly Mover _mover;
        private readonly LegacyFieldRegistry _fields;
        private readonly LegacyCondEvaluator _conds;

        public LegacyBlockExecutor(LegacySelector selector, Mover mover, LegacyFieldRegistry fields)
        {
            _selector = selector;
            _mover = mover;
            _fields = fields;
            _conds = new LegacyCondEvaluator(fields);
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
            public LegacyPartTotals Totals;


            public Context(GameEvent evt)
            {
                Event = evt;
            }
        }

        public RunResult Run(Block block)
        {
            return Run(block, null);
        }

        public RunResult Run(Block block, GameEvent evt)
        {
            var result = new RunResult();
            if (block == null || block.Hooks.Count == 0) { result.Skipped = true; return result; }
            _selector.Language = block.Language;
            _selector.RebuildRoots();
            if (!_selector.Active) { result.Skipped = true; return result; }
            if (block.When != null && !_conds.EvalWorld(block.When, evt)) { result.Skipped = true; return result; }

            var context = new Context(evt);
            try
            {
                RunStatements(block.Statements, context, result, 0);
            }
            catch (Exception error)
            {
                result.Error = error.Message;
                ShLog.Warn("[exec] " + block + " 异常: " + error.Message);
            }
            finally
            {
                if (context.Memory.Count > 0)
                {
                    ShLog.Info("[exec] 暂存剩余 " + context.Memory.Count + " 件（块结束清空）");
                }
            }
            return result;
        }

        private void RunStatements(IReadOnlyList<Statement> statements, Context context, RunResult result, int depth)
        {
            if (context.Aborted) return;
            for (int i = 0; i < statements.Count; i++)
            {
                if (context.Aborted) break;
                Statement statement = statements[i];
                if (context.Memory.Count > 0)
                {
                    // Recheck references after earlier statements may have changed their container.
                    context.Memory.RemoveAll(item => item == null || item.parentInventory == null);
                }
                var take = statement as Take;
                if (take != null) { RunTake(take, context, result); continue; }
                var put = statement as Put;
                if (put != null) { RunPut(put, context, result); continue; }
                if (statement is Forget)
                {
                    if (context.Memory.Count > 0) ShLog.Info("[exec] forget 清空暂存 " + context.Memory.Count + " 件");
                    context.Memory.Clear();
                    continue;
                }
                var pour = statement as Pour;
                if (pour != null) { RunPour(pour, context, result); continue; }
                var within = statement as Within;
                if (within != null)
                {
                    var spaces = Expand(within.Scope, Scope(context), context);
                    if (spaces.Count == 0)
                    {
                        result.Stats.SkippedStatements++;
                        continue;
                    }
                    context.Scopes.Add(spaces);
                    RunStatements(within.Body, context, result, depth + 1);
                    context.Scopes.RemoveAt(context.Scopes.Count - 1);
                    continue;
                }
                var verb = statement as Verb;
                if (verb != null) { RunVerb(verb, context, result); continue; }
                var pin = statement as Pin;
                if (pin != null) { RunPin(pin, context, result); continue; }
                var use = statement as UseOn;
                if (use != null) { RunUseOn(use, context, result); continue; }
            }
        }

        // ------------------------------------------------------------- take/put

        private void RunTake(Take take, Context context, RunResult result)
        {
            var sources = take.Source.FromMemory ? new[] { new Addr { Memory = true } } : take.Source.From;
            context.Totals = new LegacyPartTotals();
            var candidates = Collect(sources, take.Source.What, take.Source.Where, context);
            candidates.RemoveAll(item => !Mover.CanTake(item));
            Sort(candidates, take.Source.Options.Sort, context.Depths, context.Totals);
            context.Totals = null;
            if (take.Source.Options.Count.HasValue && candidates.Count > take.Source.Options.Count.Value)
            {
                candidates.RemoveRange(take.Source.Options.Count.Value, candidates.Count - take.Source.Options.Count.Value);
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
            if (take.To == null || take.To[0].Memory)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (AddToMemory(context, candidates[i])) result.Stats.Taken++;
                }
                return;
            }

            var destinations = Destinations(take.To, context);
            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];

                var status = MoveOne(item, destinations, result);
                if (status == MoveStatus.Moved) RemoveFromMemory(context, item);
                if (status == MoveStatus.Full)
                {
                    if (take.Overflow == Overflow.Stop)
                    {
                        context.Aborted = true;
                        return;
                    }
                }
            }
        }

        private void RunPut(Put put, Context context, RunResult result)
        {
            context.Totals = new LegacyPartTotals();
            var candidates = Collect(new[] { new Addr { Memory = true } }, put.What, put.Where, context);
            candidates.RemoveAll(i => !Mover.CanTake(i));
            var destinations = Destinations(put.To, context);
            Sort(candidates, put.Options.Sort, null, context.Totals);
            context.Totals = null;
            if (put.Options.Count.HasValue && candidates.Count > put.Options.Count.Value)
            {
                candidates.RemoveRange(put.Options.Count.Value, candidates.Count - put.Options.Count.Value);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];

                var status = MoveOne(item, destinations, result);
                if (status == MoveStatus.Moved)
                {
                    RemoveFromMemory(context, item);
                }
                else if (status == MoveStatus.Full && put.Overflow == Overflow.Stop)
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

        private List<Destination> Destinations(Addr[] addresses, Context context)
        {
            var result = new List<Destination>();
            var scope = Scope(context);
            foreach (var addr in addresses)
            foreach (var hit in Expand(new[] { addr }, scope, context))
                result.Add(new Destination { Spaces = hit.Spaces, Cell = addr.Cell,
                    Machine = addr.Name.Next == null && addr.Name.Kind == NameKind.Bare &&
                        addr.Pane == null && RootNames.Machine(addr.Name.Text) ? hit.Item : null });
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

        private static bool CountFits(int count, HasSpec has)
        {
            if (!has.HasComparison) return count >= 1;
            switch (has.Op)
            {
                case CompareOp.Equal: return count == has.Count;
                case CompareOp.NotEqual: return count != has.Count;
                case CompareOp.Greater: return count > has.Count;
                case CompareOp.GreaterEqual: return count >= has.Count;
                case CompareOp.Less: return count < has.Count;
                case CompareOp.LessEqual: return count <= has.Count;
                default: return count >= 1;
            }
        }

        internal void Sort(List<GameItem> items, SortKeySpec sort, Dictionary<GameItem, int> depths, LegacyPartTotals totals = null)
        {
            if (sort == null || !sort.Specified) return;
            var key = sort.Path == "basevalue" ? "base_value" : sort.Path;
            var kind = sort.BoundKind ?? FieldKind.Item;
            var definition = _fields.Definition(kind, key);
            if (!_fields.Sortable(definition)) throw new InvalidOperationException("Cannot sort by " + key);
            var ordered = (IOrdered)_fields.Kind(definition.Kind);
            var values = new Dictionary<GameItem, FieldValue>();
            var order = new Dictionary<GameItem, int>();
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                order[item] = i;
                int depth = 0;
                depths?.TryGetValue(item, out depth);
                var ctx = kind == FieldKind.Inventory ? LegacyQueryTarget.ForItem(item, depth, null, totals)
                    : LegacyQueryTarget.ForSelection(item, null, depth, null, totals);
                if (!_fields.TryGet(in ctx, key, out var value, kind)) continue;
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
                int c = sort.Descending ? ordered.CompareSame(y, x) : ordered.CompareSame(x, y);
                return c == 0 ? order[a].CompareTo(order[b]) : c;
            });
        }

        // --------------------------------------------------------------- verbs

        private void RunVerb(Verb verb, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(verb.Target, context);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];

                switch (verb.VerbKind)
                {
                    case VerbKind.Activate:
                        if (item.MayActivateSlotItem() && item.CanActivateSlotItem()) item.ActivateSlotItem();
                        else { result.Stats.SkippedStatements++; ShLog.Info("[exec] activate 跳过: " + LegacySelector.DisplayName(item)); }
                        break;
                    case VerbKind.Toggle:
                        if (item.MayToggleSlotItem() && item.CanToggleSlotItem()) item.ToggleSlotItem();
                        else { result.Stats.SkippedStatements++; ShLog.Info("[exec] toggle 跳过: " + LegacySelector.DisplayName(item)); }
                        break;
                    default:
                        GameItem unloaded = item.TryUnloadAll(true);
                        if (unloaded == null) { result.Stats.SkippedStatements++; ShLog.Info("[exec] unload 跳过: " + LegacySelector.DisplayName(item)); }
                        break;
                }
                if (verb.Target.FromMemory) RemoveFromMemoryIfGone(context, item);
            }
        }

        private void RunPin(Pin pin, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(pin.Target, context);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];

                if (!ItemPinHelper.MayPin(item)) { result.Stats.SkippedStatements++; continue; }
                ItemPinHelper.SetPinned(item, pin.State);
            }
        }

        private void RunUseOn(UseOn use, Context context, RunResult result)
        {
            List<GameItem> sources = ResolveItems(use.Source, context);
            List<GameItem> targets = ResolveItems(use.Target, context);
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
                    ShLog.Info("[exec] use 跳过: " + LegacySelector.DisplayName(source) + "（没有可作用目标）");
                    continue;
                }
                source.Target(target);
                if (use.Source.FromMemory) RemoveFromMemoryIfGone(context, source);
                if (use.Target.FromMemory) RemoveFromMemoryIfGone(context, target);
            }
        }

        // --------------------------------------------------------------- pour

        private void RunPour(Pour pour, Context context, RunResult result)
        {
            if (pour.From == null || pour.To == null) return;

            if ((pour.From.Faucet && _selector.Fixture("faucet") == null) ||
                (pour.To.Drain && _selector.Fixture("drain") == null))
            {
                result.Stats.SkippedStatements++;
                return;
            }
            var sources = ResolveItems(pour.From.Ref, context);
            var targets = ResolveItems(pour.To.Ref, context);
            int before = result.Stats.Moved;
            if (pour.From.Faucet)
            {
                foreach (var target in targets)
                    if (LiquidOps.FillFromFaucet(target) > 0) result.Stats.Moved++;
            }
            else foreach (var source in sources)
            {
                if (pour.To.Drain)
                {
                    if (LiquidOps.Drain(source) > 0) result.Stats.Moved++;
                }
                else foreach (var target in targets)
                {
                    if (LiquidOps.Total(source) <= 0) break;
                    if (source != target && LiquidOps.Pour(source, target) > 0) result.Stats.Moved++;
                }
                if (pour.From.Ref.FromMemory) RemoveFromMemoryIfGone(context, source);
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

        private List<GameItem> ResolveItems(ItemRef itemRef, Context context)
        {
            if (itemRef == null) return new List<GameItem>();
            Addr[] sources = itemRef.FromMemory ? new[] { new Addr { Memory = true } } :
                itemRef.From;
            return Collect(sources, itemRef.What, itemRef.Where, context);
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

        private static string TakeDescription(Take take)
        {
            if (take.Source.What == null || take.Source.What.Items.Length == 0) return "*";
            return take.Source.What.Items[0].Text ?? "*";
        }

    }
}
