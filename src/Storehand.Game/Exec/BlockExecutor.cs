using System;
using System.Collections.Generic;
using Storehand.Providers;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Exec;
using Storehand.Events;
using Storehand.Select;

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
        internal BlockExecutor(Selector selector, Mover mover)
        {
            _selector = selector;
            _mover = mover;
        }

        public sealed class RunResult
        {
            public bool Skipped;
            public string Error;
            public readonly Storehand.Exec.ExecStats Stats = new Storehand.Exec.ExecStats();
        }

        internal RunResult Run(CompiledBlock block, GameEvent evt = null)
        {
            var previous = _selector.Language;
            try { return block.Execute(this, evt); }
            finally
            {
                _selector.Language = previous;
                _selector.BindScene(Array.Empty<string>());
            }
        }

        private sealed class Context
        {
            public readonly Dictionary<GameItem, int> Depths = new Dictionary<GameItem, int>();
            public readonly List<GameItem> Memory = new List<GameItem>();
            public readonly List<List<Hit>> Scopes = new List<List<Hit>>();
            public readonly GameEvent Event;
            public bool Aborted;
            public PartTotals Totals;

            public readonly BlockExecutor Executor;

            public Context(BlockExecutor executor, GameEvent evt)
            {
                Executor = executor;
                Event = evt;
            }
        }

        private delegate void ActionStep(Context context, RunResult result);
        private sealed class SortStep
        {
            public Func<GameItem, QueryTarget, FieldValue?> Read;
            public Comparison<FieldValue> Compare;
        }

        private sealed class Ranking
        {
            public int? Limit;
            public SortStep Sort;

            public void Apply<T>(List<T> items, Func<T, FieldValue?> read)
            {
                if (Sort != null && items.Count > 1)
                {
                    var rows = new List<(T Item, FieldValue? Value, int Index)>(items.Count);
                    for (int i = 0; i < items.Count; i++) rows.Add((items[i], read(items[i]), i));
                    rows.Sort((a, b) =>
                    {
                        if (a.Value.HasValue != b.Value.HasValue) return a.Value.HasValue ? -1 : 1;
                        int c = a.Value.HasValue ? Sort.Compare(a.Value.Value, b.Value.Value) : 0;
                        return c != 0 ? c : a.Index.CompareTo(b.Index);
                    });
                    for (int i = 0; i < rows.Count; i++) items[i] = rows[i].Item;
                }
                if (Limit.HasValue && items.Count > Limit.Value)
                    items.RemoveRange(Limit.Value, items.Count - Limit.Value);
            }
        }

        internal sealed class CompiledBlock
        {
            public string Path;
            public int Line;
            public IReadOnlyList<string> Hooks;
            public Func<BlockExecutor, GameEvent, RunResult> Execute;
            public override string ToString() => Path + ":" + Line;
        }

        private void RunTake(SourcePlan source, AddressGroup to, Overflow overflow, Context context, RunResult result)
        {
            var candidates = ResolveItems(source, context, true);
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
            if (to == null || to.Paths[0].Memory)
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

        private void RunPut(SelectionPlan what, RuntimePredicate where, AddressGroup to, Ranking ranking, Overflow overflow, Context context, RunResult result)
        {
            context.Totals = new PartTotals();
            var candidates = Collect(MemorySource, what, where, context);
            candidates.RemoveAll(i => !Mover.CanTake(i));
            var destinations = Destinations(to, context);
            RankItems(candidates, ranking, true, context);
            context.Totals = null;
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

        private List<Destination> Destinations(AddressGroup addresses, Context context)
        {
            var result = new List<Destination>();
            var scope = Scope(context);
            foreach (var hit in Expand(addresses, scope, context))
                result.Add(new Destination { Spaces = hit.Spaces, Cell = hit.Address.Cell,
                    Machine = hit.Address.Machine ? hit.Item : null });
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

        private List<GameItem> ResolveItems(SourcePlan itemRef, Context context, bool movable = false)
        {
            if (itemRef == null) return new List<GameItem>();
            context.Totals = new PartTotals();
            var items = Collect(itemRef.From, itemRef.What, itemRef.Where, context);
            if (movable) items.RemoveAll(item => !Mover.CanTake(item));
            RankItems(items, itemRef.Ranking, itemRef.FromMemory, context);
            context.Totals = null;
            return items;
        }

        private static void RankItems(List<GameItem> items, Ranking ranking, bool memory, Context context)
        {
            ranking.Apply(items, item =>
            {
                int depth = 0;
                if (!memory) context.Depths.TryGetValue(item, out depth);
                return ranking.Sort.Read(item, QueryTarget.ForItem(item, depth, context.Event, context.Totals));
            });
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
