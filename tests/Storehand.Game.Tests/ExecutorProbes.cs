using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Providers;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Events;
using Storehand.Select;
using Storehand.Exec;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        internal sealed class TestRunner
        {
            private readonly BlockExecutor runtime;
            private readonly Compiler compiler;

            internal TestRunner(Selector selector, Mover mover, FieldRegistry registry)
            {
                runtime = new BlockExecutor(selector, mover);
                compiler = new Compiler(registry);
            }

            internal Action<GameItem, int> Observe { set => runtime.Observe = value; }
            public RunResult Run(Block block, GameEvent evt = null) => runtime.Run(compiler.Compile(block), evt);
        }

        internal Action<GameItem, int> Observe;

        internal sealed partial class Compiler
        {
            internal void Sort(ScriptLanguage language, List<GameItem> items, SortKeySpec sort, Dictionary<GameItem, int> depths, PartTotals totals = null)
                {
                var ranking = new Ranking { Sort = CompileSort(sort, language) };
                ranking.Apply(items, item =>
                {
                    int depth = 0;
                    depths?.TryGetValue(item, out depth);
                    return ranking.Sort.Read(item, QueryTarget.ForItem(item, depth, null, totals));
                });
            }

            internal bool ProbeMemory(BlockExecutor runtime, GameItem item, ItemRef reference)
            {
                var ctx = new Context(runtime, null);
                ctx.Memory.Add(item);
                return runtime.Collect(MemorySource, Selection(reference.What), Filter(reference.Where), ctx).Contains(item);
            }

            internal int ProbeScope(BlockExecutor runtime, Addr address)
            {
                var ctx = new Context(runtime, null);
                return runtime.Expand(Addresses(new[] { address }, new SelectionOptions()), runtime.Scope(ctx), ctx).SelectMany(h => h.Spaces).Distinct().Count();
            }

            internal List<GameInventory> RankedSpaces(BlockExecutor runtime, ItemRef source)
            {
                var ctx = new Context(runtime, null);
                return runtime.Expand(Addresses(source.From, source.FromOptions), runtime.Scope(ctx), ctx)
                    .SelectMany(h => h.Spaces).ToList();
            }

            internal bool ProbePanel(BlockExecutor runtime, GameItem item, Selector.Panel panel, NameSpec path)
            {
                var hit = new Hit { Item = item, Panel = panel, Spaces = panel?.Spaces ?? Selector.PanesOf(item, null) };
                return runtime.SelectPanels(hit, Path(path), new Context(runtime, null)).Any();
            }
        }
    }
}
