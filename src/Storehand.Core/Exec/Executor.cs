using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Exec
{
    /// <summary>A live item, addressable only through <see cref="IExecutorWorld"/>.</summary>
    public interface IItemHandle
    {
        int Uid { get; }
        bool IsAlive { get; }
    }

    /// <summary>A container that can receive items (root inventory or a machine pane).</summary>
    public interface IContainerHandle
    {
        string Key { get; }
        IReadOnlyList<IItemHandle> Items { get; }
    }

    /// <summary>
    /// Everything the executor needs from the game. Keeping this narrow lets the whole
    /// queue/budget/overflow state machine run under L0 tests with fake handles.
    /// </summary>
    public interface IExecutorWorld
    {
        /// <summary>Items reachable through one `take` address, already limited to that inventory.</summary>
        List<IItemHandle> ResolveSourceItems(AddressSpec address, Cond with);

        /// <summary>Targets for one `put` statement; order is the order items are tried in.</summary>
        List<IContainerHandle> ResolveTargets(AddressSpec[] addresses, Cond with);

        /// <summary>Liquid containers for `pour`.</summary>
        List<IItemHandle> ResolveLiquidItems(AddressSpec[] addresses, Cond cond);

        /// <summary>Selector matching (names only; `where` is evaluated by the executor).</summary>
        List<IItemHandle> Pick(List<IItemHandle> candidates, NameSpec[] names, SortSpec sort);

        bool EvalItem(Cond cond, IItemHandle item);
        bool EvalContainer(Cond cond, IContainerHandle container);
        bool EvalWorld(Cond cond);

        bool TryMove(IItemHandle item, IContainerHandle target, out string reason);

        /// <summary>Moves liquid from one container item to another; returns units moved.</summary>
        long Pour(IItemHandle source, IItemHandle target);

        /// <summary>Fills a liquid container from the faucet; returns units added.</summary>
        long FillFromFaucet(IItemHandle target);

        /// <summary>Empties a container into the drain; returns units removed.</summary>
        long Drain(IItemHandle source);

        void Log(string message);
    }

    public sealed class ExecStats
    {
        public int Taken;
        public int Moved;
        public int Skipped;
        public int Failed;
        public int Remaining;

        public string Summary
        {
            get { return "taken=" + Taken + " moved=" + Moved + " skipped=" + Skipped + " failed=" + Failed; }
        }
    }

    /// <summary>
    /// Frame-budgeted executor: `take` only fills an internal queue, `put` drains it FIFO.
    /// One instance is single-use (Run/Step a single block).
    /// </summary>
    public sealed class Executor
    {
        /// <summary>Hard cap on queued items so a runaway selector cannot exhaust memory.</summary>
        public const int MaxQueue = 1000;

        private readonly IExecutorWorld _world;
        private readonly ExecStats _stats = new ExecStats();
        private readonly List<IItemHandle> _queue = new List<IItemHandle>();

        private Block _block;
        private int _index;
        private bool _started;
        private bool _finished;
        private bool _aborted;

        // Per-`put` state that survives frame boundaries.
        private List<IContainerHandle> _targets;
        private List<IItemHandle> _pending;

        public Executor(IExecutorWorld world)
        {
            if (world == null) throw new ArgumentNullException("world");
            _world = world;
        }

        public ExecStats Stats
        {
            get { return _stats; }
        }

        public int QueueCount
        {
            get { return _queue.Count; }
        }

        public bool Finished
        {
            get { return _finished; }
        }

        /// <summary>True when the block was skipped because its `when` condition failed.</summary>
        public bool ConditionFailed { get; private set; }

        /// <summary>Runs the block to completion in one call.</summary>
        public ExecStats Run(Block block)
        {
            Begin(block);
            while (Step(int.MaxValue) == StepStatus.Running)
            {
                // no budget: loops until done
            }
            return _stats;
        }

        public void Begin(Block block)
        {
            _block = block;
            _index = 0;
            _started = true;
            _finished = false;
            _aborted = false;
            _targets = null;
            _pending = null;
            _queue.Clear();
            _stats.Taken = 0;
            _stats.Moved = 0;
            _stats.Skipped = 0;
            _stats.Failed = 0;
            _stats.Remaining = 0;
        }

        public enum StepStatus
        {
            Running = 0,
            Done = 1
        }

        /// <summary>
        /// Executes at most <paramref name="budget"/> world mutations (moves/pours).
        /// Selection and queueing are free; they never half-apply across frames.
        /// </summary>
        public StepStatus Step(int budget)
        {
            if (!_started) throw new InvalidOperationException("Begin(block) first");
            if (_finished) return StepStatus.Done;
            if (budget <= 0) budget = 1;

            if (_index == 0 && !_aborted)
            {
                Cond when = _block != null ? _block.When : null;
                if (when != null && !_world.EvalWorld(when))
                {
                    ConditionFailed = true;
                    Finish();
                    return StepStatus.Done;
                }
            }

            while (_index < _block.Statements.Count && !_aborted)
            {
                Statement statement = _block.Statements[_index];
                bool complete;
                bool aborted = false;
                try
                {
                    complete = ExecuteStatement(statement, ref budget, out aborted);
                }
                catch (Exception e)
                {
                    _stats.Failed++;
                    _world.Log("语句异常（跳过）: " + statement.Verb + ": " + e.Message);
                    _targets = null;
                    _pending = null;
                    complete = true;
                }

                if (aborted)
                {
                    _aborted = true;
                    break;
                }
                if (!complete) return StepStatus.Running;
                _index++;
                _targets = null;
                _pending = null;
            }

            Finish();
            return StepStatus.Done;
        }

        private void Finish()
        {
            _stats.Remaining = _queue.Count;
            if (_queue.Count > 0)
            {
                _world.Log("块结束，队列剩余 " + _queue.Count + " 件");
                _queue.Clear();
            }
            _finished = true;
        }

        private bool ExecuteStatement(Statement statement, ref int budget, out bool aborted)
        {
            aborted = false;

            var take = statement as TakeStatement;
            if (take != null) return ExecuteTake(take);

            var put = statement as PutStatement;
            if (put != null) return ExecutePut(put, ref budget, out aborted);

            if (statement is ForgetStatement)
            {
                _queue.Clear();
                return true;
            }

            var pour = statement as PourStatement;
            if (pour != null) return ExecutePour(pour, ref budget);

            return true;
        }

        // -------------------------------------------------------------- take

        private bool ExecuteTake(TakeStatement take)
        {
            int limit = take.Count.HasValue ? take.Count.Value : int.MaxValue;
            AddressSpec[] addresses = take.From ?? new AddressSpec[0];
            int totalLimit = take.Per ? limit * Math.Max(1, addresses.Length) : limit;
            int taken = 0;

            for (int a = 0; a < addresses.Length; a++)
            {
                AddressSpec address = addresses[a];
                List<IItemHandle> items = _world.ResolveSourceItems(address, take.With);
                if (items == null || items.Count == 0) continue;

                List<IItemHandle> picked = _world.Pick(items, take.What != null ? take.What.Items : null,
                                                         take.SortSpecified ? take.Sort : SortSpec.Default);
                int takenFromAddress = 0;
                for (int i = 0; i < picked.Count && taken < totalLimit; i++)
                {
                    IItemHandle item = picked[i];
                    if (item == null || !item.IsAlive) continue;
                    if (Contains(item.Uid)) continue;
                    if (take.Where != null && !_world.EvalItem(take.Where, item)) continue;
                    if (_queue.Count >= MaxQueue)
                    {
                        _world.Log("队列达到上限 " + MaxQueue);
                        break;
                    }

                    _queue.Add(item);
                    _stats.Taken++;
                    taken++;
                    takenFromAddress++;
                    if (take.Per && takenFromAddress >= limit) break;
                }
            }

            if (taken == 0)
            {
                _world.Log("take 没有命中任何物品");
                _stats.Skipped++;
            }
            return true;
        }

        // --------------------------------------------------------------- put

        private bool ExecutePut(PutStatement put, ref int budget, out bool aborted)
        {
            aborted = false;
            if (put.SlotSpecified && put.Slot.Kind != SlotKind.Auto)
            {
                _world.Log("slot 未实现，按 auto 处理");
            }
            if (_pending == null)
            {
                _targets = _world.ResolveTargets(put.To, put.With);
                _pending = new List<IItemHandle>(_queue);
                _queue.Clear();
                if (_targets == null || _targets.Count == 0)
                {
                    _queue.AddRange(_pending);
                    _pending = null;
                    _stats.Skipped++;
                    return true;
                }
            }

            int limit = put.Count.HasValue ? put.Count.Value : int.MaxValue;
            int movedHere = 0;

            while (_pending.Count > 0 && movedHere < limit && budget > 0)
            {
                IItemHandle item = _pending[0];

                if (!item.IsAlive)
                {
                    _pending.RemoveAt(0);
                    _stats.Skipped++;
                    budget--;
                    continue;
                }
                if (put.What != null && !MatchesAny(item, put.What.Items))
                {
                    _pending.RemoveAt(0);
                    _queue.Add(item);
                    continue;
                }
                if (put.Where != null && !_world.EvalItem(put.Where, item))
                {
                    _pending.RemoveAt(0);
                    _queue.Add(item);
                    continue;
                }

                bool placed = false;
                for (int t = 0; t < _targets.Count; t++)
                {
                    string reason;
                    if (!_world.TryMove(item, _targets[t], out reason)) continue;
                    placed = true;
                    break;
                }

                budget--;
                if (placed)
                {
                    _pending.RemoveAt(0);
                    _stats.Moved++;
                    movedHere++;
                    continue;
                }

                _stats.Failed++;
                if (put.Overflow == Overflow.Stop)
                {
                    _world.Log("overflow stop：中止本块");
                    for (int i = 0; i < _pending.Count; i++) _queue.Add(_pending[i]);
                    _pending = null;
                    _targets = null;
                    aborted = true;
                    return true;
                }

                _pending.RemoveAt(0);
                _queue.Add(item);
            }

            if (_pending.Count == 0 || movedHere >= limit)
            {
                _pending = null;
                _targets = null;
                return true;
            }

            return budget > 0; // budget exhausted -> resume next frame
        }

        // -------------------------------------------------------------- pour

        private bool ExecutePour(PourStatement pour, ref int budget)
        {
            bool toDrain = IsNamed(pour.To, "drain");

            if (IsNamed(pour.From, "faucet"))
            {
                List<IItemHandle> fillTargets = _world.ResolveLiquidItems(pour.To, pour.ToCond);
                if (fillTargets == null || fillTargets.Count == 0)
                {
                    _world.Log("pour: 水龙头目标解析为空");
                    _stats.Skipped++;
                    return true;
                }
                int filled = 0;
                for (int i = 0; i < fillTargets.Count && budget > 0; i++)
                {
                    if (_world.FillFromFaucet(fillTargets[i]) > 0)
                    {
                        _stats.Moved++;
                        filled++;
                        budget--;
                    }
                }
                if (filled == 0) _stats.Skipped++;
                return true;
            }

            List<IItemHandle> sources = _world.ResolveLiquidItems(pour.From, pour.FromCond);
            if (sources == null || sources.Count == 0)
            {
                _world.Log("pour: 源解析为空");
                _stats.Skipped++;
                return true;
            }

            if (toDrain)
            {
                for (int i = 0; i < sources.Count && budget > 0; i++)
                {
                    if (_world.Drain(sources[i]) > 0)
                    {
                        _stats.Moved++;
                        budget--;
                    }
                }
                return true;
            }

            List<IItemHandle> targets = _world.ResolveLiquidItems(pour.To, pour.ToCond);
            if (targets == null || targets.Count == 0)
            {
                _world.Log("pour: 目标解析为空");
                _stats.Skipped++;
                return true;
            }

            for (int s = 0; s < sources.Count && budget > 0; s++)
            {
                for (int t = 0; t < targets.Count && budget > 0; t++)
                {
                    if (ReferenceEquals(sources[s], targets[t])) continue;
                    if (_world.Pour(sources[s], targets[t]) > 0)
                    {
                        _stats.Moved++;
                        budget--;
                    }
                }
            }
            return true;
        }

        // ------------------------------------------------------------ helpers

        private bool Contains(int uid)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Uid == uid) return true;
            }
            return false;
        }

        private bool MatchesAny(IItemHandle item, NameSpec[] names)
        {
            if (names == null || names.Length == 0) return true;
            return _world.Pick(new List<IItemHandle> { item }, names, SortSpec.Default).Count > 0;
        }

        private static bool IsNamed(AddressSpec[] addresses, string name)
        {
            if (addresses == null || addresses.Length != 1 || addresses[0] == null || addresses[0].Name == null) return false;
            NameSpec spec = addresses[0].Name;
            return spec.Kind == NameKind.Bare && string.Equals(spec.Text, name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
