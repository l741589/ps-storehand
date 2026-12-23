using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Events;
using Storehand.Scripts;
using Storehand.Select;

namespace Storehand.Game
{
    internal static partial class SelfTest
    {
        // Keep the compiled delegates alive, but leave all compile-time references on
        // a separate stack frame. A fresh registry avoids the shared test fixture.
        private static BlockExecutor.CompiledBlock[] CompileDetached(List<(string, WeakReference)> watched)
        {
            var registry = FieldRegistryFactory.Build();
            var binder = new ScriptBinder(registry);
            var compiler = new BlockExecutor.Compiler(registry);
            void Watch(string id, object value) => watched.Add((id, new WeakReference(value)));
            Watch("registry", registry);
            Watch("compiler", compiler);
            Watch("binder", binder);
            foreach (var provider in registry.Kinds.Concat(registry.Providers).Distinct())
            {
                Watch(provider.ProviderId, provider);
                foreach (var field in provider.Fields) Watch(provider.ProviderId + ":" + field.Key, field);
            }

            const string source = @"-- lang: zh
on test when world:day >= 0 do
    take 1 max by value * where size >= 0
    take 1 min by name * where id like '%' and uid in (0, 1)
    take 1 max by part:水 * where part:水 >= 0% and part:水.amount >= 0
    take 1 * where type has 医疗品 or stolen or tag.STOLEN_TAG.valueEnabled
    take 1 * where feature.CATEGORY_WATER_PURITY != 0 or tag.TEST != 0
    take 1 max by gun:accuracy * where gun:accuracy has base and gun:accuracy >= 0
    take 1 max by age * where age >= 0
    take 1 max by health * where animal:statuses has pregnant or module:effects has 优质
    take 1 * where plant:traits.高产 >= 1 or recipe:ingredients.metal_ingot.count >= 1
    forget
end";
            var result = binder.Compile(source, "detached.pssh");
            if (!result.Success) throw new Exception(string.Join(" / ", result.Diagnostics));
            Watch("file", result.File);
            var entries = new List<BlockExecutor.CompiledBlock>();
            foreach (var block in result.ValidBlocks())
            {
                Watch("block", block);
                foreach (var statement in block.Statements) Watch(statement.Keyword, statement);
                entries.Add(compiler.Compile(block));
            }
            return entries.ToArray();
        }

        private static BlockExecutor.RunResult RunOnce(BlockExecutor.CompiledBlock entry,
            List<(string, WeakReference)> watched, List<(int, int)> trace)
        {
            var selector = new Selector(false);
            var mover = new Mover();
            var runtime = new BlockExecutor(selector, mover);
            watched.Add(("selector", new WeakReference(selector)));
            watched.Add(("mover", new WeakReference(mover)));
            watched.Add(("executor", new WeakReference(runtime)));
            runtime.Observe = (item, depth) => trace.Add((item.uniqueId, depth));
            return runtime.Run(entry, GameEvent.Test);
        }

        private static SuiteResult RunDetached()
        {
            var suite = new SuiteResult { Name = "detached" };
            try
            {
                var watched = new List<(string, WeakReference)>();
                var entries = CompileDetached(watched);
                // An intervening call also exercises the real query before the collection.
                if (entries.Length != 1) throw new Exception("expected one compiled block");
                var trace = new List<(int, int)>();
                var warmup = RunOnce(entries[0], watched, trace);
                if (warmup.Error != null) throw new Exception(warmup.Error);
                GC.Collect();
                GC.Collect();
                var alive = watched.Where(x => x.Item2.IsAlive).Select(x => x.Item1).ToArray();
                Add(suite, alive.Length == 0
                    ? Ok("Detach01", watched.Count + " compile and execution objects released")
                    : No("Detach01", "retained: " + string.Join(", ", alive)));
                var first = warmup;
                var other = new List<(int, int)>();
                var second = RunOnce(entries[0], watched, other);
                Add(suite, first.Error == null && second.Error == null && first.Stats.Taken > 0 &&
                    trace.Count > 0 && trace.SequenceEqual(other) && first.Stats.Summary == second.Stats.Summary
                    ? Ok("Detach02", first.Stats.Summary)
                    : No("Detach02", first.Error + second.Error + first.Stats.Summary + "/" + second.Stats.Summary));
            }
            catch (Exception e) { Add(suite, No("Detach", e.ToString())); }
            return suite;
        }
    }
}
