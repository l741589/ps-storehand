using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Lang;
using Storehand.Events;
using Storehand.Providers;
using Storehand.Scripts;
using Storehand.Select;

namespace Storehand.Game
{
    internal static partial class SelfTest
    {
        private static string Signature(CompileResult result) =>
            result.Success + "|" + string.Join(",", result.Diagnostics.Select(x =>
                $"{x.Severity}:{x.Code}:{x.Line}:{x.Column}")) + "|" +
            string.Join(";", result.ValidBlocks().Select(b => string.Join(",", b.Hooks.Hooks)));

        private static SuiteResult RunDifferential()
        {
            var suite = new SuiteResult { Name = "differential" };
            const int seed = 13217;
            var random = new System.Random(seed);
            var selector = new Selector();
            selector.RebuildRoots();
            var items = selector.AllLiveItemsGraph(int.MaxValue, int.MaxValue);
            var oldFields = LegacyFieldRegistryFactory.Registry;
            var newFields = FieldRegistryFactory.Registry;
            var oldBinder = new LegacyScriptBinder(oldFields);
            var newBinder = new ScriptBinder(newFields);
            var oldEval = new LegacyCondEvaluator(oldFields);
            var newEval = new CondEvaluator(newFields);
            var oldExec = new LegacyBlockExecutor(new LegacySelector(), new Mover(), oldFields);
            var newExec = new BlockExecutor.TestRunner(selector, new Mover(), newFields);
            var checks = 0;
            string source = "";
            try
            {
                if (items.Count == 0) throw new Exception("empty inventory");
                var atoms = new[] { "value > 100", "stolen", "not broken", "size >= 1", "world:day >= 0",
                    "part:水 >= 20%", "part:WATER.amount >= 0", "part:水.percentage != 0",
                    "inventory:free != 0", "type has 医疗品", "tag.STOLEN_TAG.valueEnabled",
                    "tag.TEST != 0", "feature.CATEGORY_WATER_PURITY != 0", "id like '%a%'",
                    "uid in (1, 2)", "name regexp '.*'", "depth = 0" };
                var cases = atoms.Select(x => "take * where " + x).ToList();
                for (int i = 0; i < 48; i++)
                    cases.Add("take * where (" + atoms[random.Next(atoms.Length)] +
                        (random.Next(2) == 0 ? " and " : " or ") + atoms[random.Next(atoms.Length)] + ")");
                cases.AddRange(new[] { "take 4 max by value *", "take 5 min by part:水 *",
                    "take * from inv >", "take *:has(*)", "take * where invalid_field = 1",
                    "take max by tag *", "within back > do take 3 * end forget" });
                int valid = 0, hits = 0;
                long oldTicks = 0, newTicks = 0;
                var watch = new System.Diagnostics.Stopwatch();
                foreach (var body in cases)
                {
                    source = "-- lang: zh\non test do " + body + " end";
                    var a = oldBinder.Compile(source, "diff.pssh");
                    var b = newBinder.Compile(source, "diff.pssh");
                    if (Signature(a) != Signature(b)) throw new Exception(Signature(a) + " vs " + Signature(b));
                    if (!a.Success)
                    {
                        if (!body.Contains("invalid_field") && !body.Contains("by tag"))
                            throw new Exception("unexpected compile error " + string.Join(" ", a.Diagnostics));
                        continue;
                    }
                    valid++;
                    var left = a.Blocks[0];
                    var right = b.Blocks[0];
                    if (left.Statements[0] is Take take && take.Source.Where != null)
                    {
                        var before = take.Source.Where;
                        var after = newEval.Compile(((Take)right.Statements[0]).Source.Where);
                        var expected = new bool[items.Count];
                        watch.Restart();
                        for (int i = 0; i < items.Count; i++) expected[i] = oldEval.EvalItem(before, items[i]);
                        watch.Stop();
                        oldTicks += watch.ElapsedTicks;
                        watch.Restart();
                        for (int i = 0; i < items.Count; i++)
                        {
                            var item = items[i];
                            var actual = after(QueryTarget.ForItem(item, 0));
                            if (expected[i] != actual)
                                throw new Exception($"{item.identifier}#{item.uniqueId} {expected[i]} vs {actual}");
                            checks++;
                        }
                        watch.Stop();
                        newTicks += watch.ElapsedTicks;
                    }
                    var previous = new List<string>();
                    var current = new List<string>();
                    oldExec.Observe = (item, depth) => previous.Add(item.uniqueId + "/" + depth);
                    newExec.Observe = (item, depth) => current.Add(item.uniqueId + "/" + depth);
                    var one = oldExec.Run(left, GameEvent.Test);
                    var two = newExec.Run(right, GameEvent.Test);
                    if (one.Error != null || two.Error != null || one.Skipped != two.Skipped ||
                        one.Stats.Summary != two.Stats.Summary)
                        throw new Exception(one.Error + one.Stats.Summary + " vs " + two.Error + two.Stats.Summary);
                    for (int i = 0; i < Math.Max(previous.Count, current.Count); i++)
                        if (previous.ElementAtOrDefault(i) != current.ElementAtOrDefault(i))
                            throw new Exception($"hit {i}: {previous.ElementAtOrDefault(i)} vs {current.ElementAtOrDefault(i)}");
                    hits += current.Count;
                }
                if (hits == 0 || valid != cases.Count - 2) throw new Exception("missing coverage");
                Add(suite, Ok("Diff01", $"seed={seed} scripts={cases.Count} checks={checks} ordered hits={hits} predicate ticks old={oldTicks} new={newTicks}"));
            }
            catch (Exception ex) { Add(suite, No("Diff01", $"seed={seed} {source} {ex}")); }
            return suite;
        }

        // Run each side in a fresh process on the same save, never sequentially.
        private static SuiteResult RunWriteComparison(bool legacy)
        {
            var suite = new SuiteResult { Name = "write-diff" };
            const string source = "on test do take 1 * where size <= 4 from inv put to back end";
            var entry = EmporiumEntry.Instance;
            string Snapshot(GameInventory inv) => string.Join(",", inv.childItems.Where(i => i != null)
                .Select(i => i.identifier + "@" + i.modifiedShape?.minX + "/" + i.modifiedShape?.minY)
                .OrderBy(x => x, StringComparer.Ordinal));
            string State() => Snapshot(entry.invElement) + "|" + Snapshot(entry.backInvinvElement);
            var trace = new List<string> { State() };
            Action<GameItem, int> observe = (item, depth) => trace.Add(item.identifier + "/" + depth);
            string stats;
            bool success;
            if (legacy)
            {
                var fields = LegacyFieldRegistryFactory.Registry;
                var block = new LegacyScriptBinder(fields).Compile(source, "write.pssh").Blocks[0];
                var run = new LegacyBlockExecutor(new LegacySelector(), new Mover(), fields) { Observe = observe };
                var result = run.Run(block, GameEvent.Test);
                stats = result.Stats.Summary;
                success = result.Error == null && result.Stats.Moved == 1;
            }
            else
            {
                var fields = FieldRegistryFactory.Registry;
                var block = new ScriptBinder(fields).Compile(source, "write.pssh").Blocks[0];
                var run = new BlockExecutor.TestRunner(new Selector(), new Mover(), fields) { Observe = observe };
                var result = run.Run(block, GameEvent.Test);
                stats = result.Stats.Summary;
                success = result.Error == null && result.Stats.Moved == 1;
            }
            trace.Add(stats);
            trace.Add(State());
            var detail = string.Join("\n", trace);
            Add(suite, success ? Ok("MoveDiff", detail) : No("MoveDiff", detail));
            return suite;
        }
    }
}
