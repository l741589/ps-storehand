using System;
using System.Collections.Generic;
using Storehand.Providers;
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
    /// directly with `to`), `put` drains memory, `within` supplies default sources, verbs act
    /// on items and `pour` handles liquid containers plus the faucet/drain special words.
    /// </summary>
    internal sealed class BlockExecutor
    {
        private const int MaxOperations = 500;
        private static readonly Addr DefaultAddr = new Addr { Name = NameSpec.Bare("default") };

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

        public sealed class RunResult
        {
            public bool Skipped;
            public string Error;
            public readonly Storehand.Exec.ExecStats Stats = new Storehand.Exec.ExecStats();
        }

        private sealed class Context
        {
            public readonly List<GameItem> Memory = new List<GameItem>();
            public readonly List<Addr[]> Scopes = new List<Addr[]>();
            public readonly GameEvent Event;
            public bool Aborted;
            public int Ops;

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
            if (depth > 16 || context.Aborted) return;
            for (int i = 0; i < statements.Count; i++)
            {
                if (context.Aborted || context.Ops >= MaxOperations) break;
                Statement statement = statements[i];
                if (context.Memory.Count > 0)
                {
                    // Recheck references after earlier statements may have changed their container.
                    var reachable = new HashSet<GameItem>(_selector.AllLiveItemsGraph(32, 10000));
                    context.Memory.RemoveAll(item => !reachable.Contains(item));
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
                    if (_selector.ResolveAddresses(within.Scope, null).Count == 0)
                    {
                        result.Stats.SkippedStatements++;
                        continue;
                    }
                    context.Scopes.Add(within.Scope);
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
            Addr[] sources = take.Source.From.Length > 0
                ? take.Source.From
                : (context.Scopes.Count > 0 ? context.Scopes[context.Scopes.Count - 1] : new[] { DefaultAddr });

            List<GameItem> candidates;
            if (take.Per && take.Count.HasValue)
            {
                candidates = new List<GameItem>();
                for (int i = 0; i < sources.Length; i++)
                {
                    List<GameItem> one = Collect(sources[i], take.Source.What, take.Source.Where, context);
                    one.RemoveAll(item => !Mover.CanTake(item));
                    Sort(one, take.Sort);
                    int limit = Math.Min(take.Count.Value, one.Count);
                    for (int k = 0; k < limit; k++) AddUnique(candidates, one[k]);
                }
            }
            else
            {
                candidates = Collect(sources, take.Source.What, take.Source.Where, context);
                candidates.RemoveAll(item => !Mover.CanTake(item));
                Sort(candidates, take.Sort);
                if (take.Count.HasValue && candidates.Count > take.Count.Value)
                {
                    candidates.RemoveRange(take.Count.Value, candidates.Count - take.Count.Value);
                }
            }

            if (candidates.Count == 0)
            {
                result.Stats.SkippedStatements++;
                return;
            }

            if (take.To == null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (AddToMemory(context, candidates[i])) result.Stats.Taken++;
                }
                return;
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];
                context.Ops++;
                var status = MoveOne(item, take.To, result, context);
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
            List<GameItem> candidates = new List<GameItem>();
            for (int i = 0; i < context.Memory.Count; i++)
            {
                GameItem item = context.Memory[i];
                if (!Mover.CanTake(item)) continue;
                if (put.What != null && put.What.Items.Length > 0 && !_selector.MatchesAny(item, put.What.Items)) continue;
                if (put.Where != null && !_conds.EvalItem(put.Where, item, context.Event)) continue;
                candidates.Add(item);
            }

            Sort(candidates, put.Sort);
            if (put.Count.HasValue && candidates.Count > put.Count.Value)
            {
                candidates.RemoveRange(put.Count.Value, candidates.Count - put.Count.Value);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                GameItem item = candidates[i];
                context.Ops++;
                var status = MoveOne(item, put.To, result, context);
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

        private MoveStatus MoveOne(GameItem item, Addr[] addresses, RunResult result, Context context)
        {
            bool attempted = false;
            foreach (var addr in addresses)
            {
                if (!Mover.CanTake(item)) break;
                var targets = _selector.ResolveAddresses(new[] { addr }, null);
                targets.RemoveAll(inv => (addr.With != null && !_conds.EvalContainer(addr.With, inv, context.Event)) ||
                    (addr.Has != null && !MatchesHas(inv, addr.Has)) || !Mover.CanPut(item, inv));
                if (targets.Count == 0) continue;
                var cell = addr.Cell;
                var machine = addr.Name?.Kind == NameKind.Bare && string.IsNullOrEmpty(addr.Pane) &&
                    RootNames.Machine(addr.Name.Text) ? _selector.Fixture(addr.Name.Text) : null;
                if (machine != null)
                {
                    attempted = true;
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
                    attempted = true;
                    bool moved = cell.Kind == CellKind.At
                        ? _mover.TryMoveToCell(item, target, cell.X, cell.Y, cell.Rot, cell.Flip, out _)
                        : _mover.TryMove(item, target, out _);
                    if (!moved) continue;
                    result.Stats.Moved++;
                    return MoveStatus.Moved;
                }
            }
            if (!attempted)
            {
                result.Stats.SkippedStatements++;
                return MoveStatus.Skipped;
            }
            result.Stats.Failed++;
            return MoveStatus.Full;
        }

        // ------------------------------------------------------------- select

        private List<GameItem> Collect(Addr[] addresses, SelectorSpec what, Cond where, Context context)
        {
            var result = new List<GameItem>();
            for (int i = 0; i < addresses.Length; i++)
            {
                List<GameItem> one = Collect(addresses[i], what, where, context);
                for (int k = 0; k < one.Count; k++) AddUnique(result, one[k]);
            }
            return result;
        }

        private List<GameItem> Collect(Addr addr, SelectorSpec what, Cond where, Context context)
        {
            var result = new List<GameItem>();
            if (addr == null) return result;
            if (addr.Memory)
            {
                foreach (var item in context.Memory)
                    if ((what == null || _selector.MatchesAny(item, what.Items)) &&
                        (where == null || _conds.EvalItem(where, item, context.Event))) AddUnique(result, item);
                return result;
            }
            var unresolved = new List<string>();
            List<GameInventory> inventories = _selector.ResolveAddresses(new[] { addr }, unresolved);
            for (int i = 0; i < inventories.Count; i++)
            {
                GameInventory inventory = inventories[i];
                if (inventory == null || inventory.childItems == null) continue;
                if (addr.With != null && !_conds.EvalContainer(addr.With, inventory, context.Event)) continue;
                if (addr.Has != null && !MatchesHas(inventory, addr.Has)) continue;
                for (int k = 0; k < inventory.childItems.Count; k++)
                {
                    GameItem item = inventory.childItems[k];
                    if (!Selector.Owned(item)) continue;
                    if (addr.Cell.Kind == CellKind.At &&
                        (item.modifiedShape == null || !item.modifiedShape.Intersects(addr.Cell.X, addr.Cell.Y))) continue;
                    if (what != null && what.Items.Length > 0 && !_selector.MatchesAny(item, what.Items)) continue;
                    if (where != null && !_conds.EvalItem(where, item, context.Event)) continue;
                    AddUnique(result, item);
                }
            }
            return result;
        }

        private bool MatchesHas(GameInventory inventory, HasSpec has)
        {
            int count = has.What != null && has.What.Items.Length > 0
                ? _selector.CountMatches(inventory, has.What.Items)
                : (inventory.childItems == null ? 0 : inventory.childItems.Count);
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

        private void Sort(List<GameItem> items, SortKeySpec sort)
        {
            SortSpec spec = MapSort(sort);
            _selector.SortItems(items, spec);
        }

        private static SortSpec MapSort(SortKeySpec sort)
        {
            if (sort == null || !sort.Specified) return SortSpec.Default;
            string key = (sort.Path ?? "").ToLowerInvariant();
            SortKey mapped = SortKey.Uid;
            switch (key)
            {
                case "value": mapped = SortKey.Value; break;
                case "base_value":
                case "basevalue": mapped = SortKey.BaseValue; break;
                case "size": mapped = SortKey.Size; break;
                case "id": mapped = SortKey.Id; break;
                case "name": mapped = SortKey.Name; break;
                default: mapped = SortKey.Uid; break;
            }
            return new SortSpec(mapped, sort.Descending);
        }

        // --------------------------------------------------------------- verbs

        private void RunVerb(Verb verb, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(verb.Target, context);
            for (int i = 0; i < items.Count && context.Ops < MaxOperations; i++)
            {
                GameItem item = items[i];
                context.Ops++;
                switch (verb.VerbKind)
                {
                    case VerbKind.Activate:
                        if (item.MayActivateSlotItem() && item.CanActivateSlotItem()) item.ActivateSlotItem();
                        else { result.Stats.SkippedStatements++; ShLog.Info("[exec] activate 跳过: " + Selector.DisplayName(item)); }
                        break;
                    case VerbKind.Toggle:
                        if (item.MayToggleSlotItem() && item.CanToggleSlotItem()) item.ToggleSlotItem();
                        else { result.Stats.SkippedStatements++; ShLog.Info("[exec] toggle 跳过: " + Selector.DisplayName(item)); }
                        break;
                    default:
                        GameItem unloaded = item.TryUnloadAll(true);
                        if (unloaded == null) { result.Stats.SkippedStatements++; ShLog.Info("[exec] unload 跳过: " + Selector.DisplayName(item)); }
                        break;
                }
                if (verb.Target.FromMemory) RemoveFromMemoryIfGone(context, item);
            }
        }

        private void RunPin(Pin pin, Context context, RunResult result)
        {
            List<GameItem> items = ResolveItems(pin.Target, context);
            for (int i = 0; i < items.Count && context.Ops < MaxOperations; i++)
            {
                GameItem item = items[i];
                context.Ops++;
                if (!ItemPinHelper.MayPin(item)) { result.Stats.SkippedStatements++; continue; }
                ItemPinHelper.SetPinned(item, pin.State);
            }
        }

        private void RunUseOn(UseOn use, Context context, RunResult result)
        {
            List<GameItem> sources = ResolveItems(use.Source, context);
            List<GameItem> targets = ResolveItems(use.Target, context);
            for (int i = 0; i < sources.Count && context.Ops < MaxOperations; i++)
            {
                GameItem source = sources[i];
                GameItem target = null;
                for (int k = 0; k < targets.Count; k++)
                {
                    if (targets[k] != null && source.CanTarget(targets[k])) { target = targets[k]; break; }
                }
                context.Ops++;
                if (target == null || !source.MayTarget(target))
                {
                    result.Stats.SkippedStatements++;
                    ShLog.Info("[exec] use 跳过: " + Selector.DisplayName(source) + "（没有可作用目标）");
                    continue;
                }
                source.Target(target);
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
            if (pour.From.Faucet && pour.To.Ref != null)
            {
                GameItem target = FirstLiquidItem(pour.To.Ref, context);
                if (target == null) { result.Stats.SkippedStatements++; ShLog.Info("[exec] faucet 目标不存在"); return; }
                context.Ops++;
                long filled = LiquidOps.FillFromFaucet(target);
                if (filled > 0) result.Stats.Moved++; else result.Stats.SkippedStatements++;
                return;
            }

            if (pour.To.Drain && pour.From.Ref != null)
            {
                GameItem source = FirstLiquidItem(pour.From.Ref, context);
                if (source == null) { result.Stats.SkippedStatements++; ShLog.Info("[exec] drain 源不存在"); return; }
                context.Ops++;
                long drained = LiquidOps.Drain(source);
                if (drained > 0) result.Stats.Moved++; else result.Stats.SkippedStatements++;
                return;
            }

            GameItem from = pour.From.Ref == null ? null : FirstLiquidItem(pour.From.Ref, context);
            GameItem to = pour.To.Ref == null ? null : FirstLiquidItem(pour.To.Ref, context);
            if (from == null || to == null)
            {
                result.Stats.SkippedStatements++;
                ShLog.Info("[exec] pour 源或目标不存在");
                return;
            }
            if (from == to)
            {
                result.Stats.SkippedStatements++;
                ShLog.Info("[exec] pour 源和目标相同，跳过");
                return;
            }
            context.Ops++;
            long amount = LiquidOps.Pour(from, to);
            if (amount > 0) result.Stats.Moved++; else result.Stats.SkippedStatements++;
            if (pour.From.Ref.FromMemory) RemoveFromMemoryIfGone(context, from);
        }

        private GameItem FirstLiquidItem(ItemRef itemRef, Context context)
        {
            List<GameItem> items = ResolveItems(itemRef, context);
            for (int i = 0; i < items.Count; i++)
            {
                GameItem item = items[i];
                if (item != null && LiquidOps.Total(item) > 0) return item;
            }
            return items.Count > 0 ? items[0] : null;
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
            if (Selector.InventoryOf(item) == null) RemoveFromMemory(context, item);
        }

        private List<GameItem> ResolveItems(ItemRef itemRef, Context context)
        {
            if (itemRef == null) return new List<GameItem>();
            Addr[] sources = itemRef.FromMemory ? new[] { new Addr { Memory = true } } :
                itemRef.From.Length > 0 ? itemRef.From : context.Scopes.Count > 0 ?
                context.Scopes[context.Scopes.Count - 1] : new[] { DefaultAddr };
            List<GameItem> found = Collect(sources, itemRef.What, itemRef.Where, context);
            if (!itemRef.FromMemory && context.Scopes.Count == 0 && found.Count == 0 && itemRef.From.Length == 0 && itemRef.What != null && itemRef.What.Items.Length == 1
                && itemRef.What.Items[0].Kind == NameKind.Backtick)
            {
                // Restrict nested UID lookup to the current reachable graph.
                var all = new List<GameItem>();
                List<GameItem> pool = _selector.AllLiveItemsGraph();
                for (int i = 0; i < pool.Count; i++)
                {
                    GameItem item = pool[i];
                    if (item == null) continue;
                    if (!_selector.MatchesAny(item, itemRef.What.Items)) continue;
                    if (itemRef.Where != null && !_conds.EvalItem(itemRef.Where, item, context.Event)) continue;
                    AddUnique(all, item);
                }
                if (all.Count > 0) ShLog.Info("[exec] 按 uid/id 兜底解析: " + itemRef.What.Items[0].Text);
                found = all;
            }
            return found;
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
