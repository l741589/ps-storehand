using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Providers;
using Storehand.Scripts;
using Storehand.Select;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        internal sealed partial class Compiler
        {
            internal bool Evaluate(Cond condition, QueryTarget subject, GameItem item = null)
            {
                var executor = new BlockExecutor(new Selector(false), null);
                var context = new Context(executor, null);
                if (item != null) context.Memory.Add(item);
                return Filter(condition)(subject, context, null);
            }

            internal int RunBranches(Block block)
            {
                var runtime = new BlockExecutor(new Selector(false), null);
                var result = new RunResult();
                CompileSequence(block.Statements, "test")(new Context(runtime, null), result);
                return result.Stats.SkippedStatements;
            }
        }
    }

    internal static class Program
    {
        private sealed class Groups : Provider, ISequenceProvider
        {
            public override string Kind => "groups";
            public string ElementKind => "group";
            public Func<FieldValue, IEnumerable<FieldValue>> Enumerate =>
                value => ((int[][])value.Receiver).Select(items => FieldValue.Reference("group", items));
        }

        private sealed class Group : Provider
        {
            public override string Kind => "group";
            public override BoundMember Get(string key) => key == "items" ?
                new BoundMember("numbers", (value, ctx) => FieldValue.Reference("numbers", value.Receiver)) : null;
        }

        private sealed class Numbers : Provider, ISequenceProvider
        {
            public override string Kind => "numbers";
            public string ElementKind => FieldKind.Int;
            public Func<FieldValue, IEnumerable<FieldValue>> Enumerate =>
                value => ((int[])value.Receiver).Select(n => FieldValue.Int(n));
        }

        private sealed class Fixture : Provider<object>
        {
            public override string Kind => FieldKind.World;
            public override string ProviderId => "fixture";
            internal static int[] Second = { 4, 5 };
            public override IReadOnlyList<FieldDefinition> Fields { get; } = new[]
            {
                Field("groups", "groups", (_, ctx) => FieldValue.Reference("groups", new[] { new[] {1,2,3}, Second })),
                Field("words", FieldKind.Set, (_, ctx) => SetProvider.Create(new[] { "Z", "A", "Z" })),
                Field("threshold", FieldKind.Int, (_, ctx) => FieldValue.Int(3)),
                Field("never", FieldKind.Int, (_, ctx) => throw new Exception("short circuit failed")),
                Field("label", FieldKind.String, (_, ctx) => FieldValue.String("threshold"))
            };
        }

        private sealed class ScoreProvider : Provider<GameItem>
        {
            public override string Kind => FieldKind.Item;
            public override string ProviderId { get; }
            public override IReadOnlyList<FieldDefinition> Fields { get; }
            public bool Applies = true;
            public bool Missing;
            protected override Func<GameItem, FieldContext, bool> SupportsReceiver => (item, ctx) => Applies;

            public ScoreProvider(string id, int score)
            {
                ProviderId = id;
                Fields = new[]
                {
                    Field("score", FieldKind.Int, (item, ctx) => Missing ? (FieldValue?)null : FieldValue.Int(score)),
                    Field("gene_test", FieldKind.GeneNumber, (item, ctx) => FieldValue.GeneNumber(130, new GeneRule(100, true))),
                    Field("ratio", FieldKind.Percent, (item, ctx) => PercentProvider.Create(4, 10))
                };
            }
        }

        static void Main()
        {
            var registry = new FieldRegistry();
            registry.RegisterKind(new WorldFieldProvider());
            registry.RegisterKind(new ItemFieldProvider());
            registry.RegisterKind(new InventoryFieldProvider());
            registry.RegisterKind(new Groups());
            registry.RegisterKind(new Group());
            registry.RegisterKind(new Numbers());
            registry.Register(new Fixture());
            registry.RegisterKind(RecipeProvider.CreateMapProvider());
            registry.RegisterKind(new IngredientEntryProvider());
            registry.Register(new RecipeProvider());
            registry.Aggregates.Register("anyRow", registry.Aggregates.Find("exists"));
            var binder = new ScriptBinder(registry);
            var compiler = new BlockExecutor.Compiler(registry);
            var locale = new ScriptLanguage(new[] { new LocaleNames("en", null) });
            int passed = 0;
            Block Bind(string source)
            {
                var result = binder.Compile(source, "test", locale);
                if (!result.Success) throw new Exception(source + " " + string.Join(", ", result.Diagnostics));
                var block = result.File.Blocks.Single();
                compiler.Compile(block);
                return block;
            }
            void Check(string expression, GameItem item = null)
            {
                var block = Bind("on test do if " + expression + " then forget end end");
                var choice = (IfStatement)block.Statements[0];
                if (!compiler.Evaluate(choice.Branches[0].Test, QueryTarget.World(), item)) throw new Exception(expression);
                passed++;
            }
            void Reject(string expression)
            {
                var result = binder.Compile("on test when " + expression + " do forget end", "test", locale);
                if (result.Success) throw new Exception("unexpected success: " + expression);
                passed++;
            }
            Check("count(* from memory) = 0");
            Check("count(groups) = 2 and count(groups[]) = 2");
            Check("count(groups[].items) = 2 and count(groups[].items[]) = 5");
            Check("count(groups[].items[it > 2]) = 3");
            Check("sum(groups[].items[]) = 15 and avg(groups[].items[]) = threshold");
            Check("max(groups[].items[]) > min(groups[].items[])");
            Check("sum(groups[count(items) = 2].items[]) = 9");
            Check("min(words) = 'A' and max(words) = 'Z'");
            Check("count(words[it = 'Z']) = 2");
            Check("exists(groups) or never = 0");
            Check("not (threshold < 1 and never = 0)");
            Check("threshold = .fixture:threshold and threshold = threshold");
            Check("label = 'threshold' and label != threshold and label != other");
            Check("anyRow(words)");
            Check("min(words) like 'A%' and max(words) regexp 'Z'");
            Check("count(groups) in (2, 3)");
            Check("count(groups[].items[.it >= .threshold]) = 3");
            Check("sum(groups[].items[]) > avg(groups[].items[])");
            Check("not exists(groups[].items[it > 8])");
            Fixture.Second = Array.Empty<int>();
            Check("count(groups[].items) = 2 and count(groups[].items[]) = 3");
            Check("count(groups[].items[it > 2]) = 1");
            Check("sum(groups[].items[it > 9]) = 0");
            Check("not (avg(groups[].items[it > 9]) != 0)");
            Check("not exists(* from back)");
            Reject("count(* from memory) = 0");
            Reject("exists(*[exists(* from memory)] from back)");
            Reject("count(>> *) = 0");
            Reject("max(*.depth from back) > 1");
            Reject("sum(words) = 0");
            Reject("count(threshold) > 0");
            Reject("bogus(groups)");
            Reject("threshold = .missing");
            Reject("count(groups.items) = 0");
            Reject("exists(* from faucet)");
            Reject("exists(* from back:cell(auto))");
            Reject("exists(* from 1 back)");
            Reject("count(groups[][]) = 0");
            Reject("threshold > unknown:field");
            Bind("on test when exists(*[count(>> *) > 0] from back) do take *[count(feature) = count(feature[])] " +
                "where sum(recipe:ingredients[in_uses].count) >= 0 and value >= .base_value end");
            var flow = Bind("on test do if threshold < 2 then forget elseif threshold = 3 then " +
                "if count(* from memory) = 0 then take * from memory end elseif never = 1 then forget else forget end end");
            if (compiler.RunBranches(flow) != 1) throw new Exception("branch execution");
            Console.WriteLine(passed + " expression checks and branch execution passed");
            // Avoid Unity factory initialization. Only the UID and empty content fields are read.
            var item = (GameItem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GameItemElement));
            item.uniqueId = 42;
            Check("count(*, * from memory) = 1", item);
            Check("sum(*.uid, *.uid from memory) = 84", item);
            Check("max(*.uid from memory) = 42", item);
            Check("count(*[uid = .item:uid] from memory) = 1", item);
            Check("count(*[count(>> *) = 0] from memory) = 0", item);
            Check("count(*.uid, *.uid from memory) = 2", item);
            var first = new ScoreProvider("first", 10);
            registry.Register(first);
            registry.Register(new ScoreProvider("second", 20));
            Check("sum(*.score from memory) = 10", item);
            Check("sum(*.second:score from memory) = 20", item);
            Check("count(*[score < second:score] from memory) = 1", item);
            Check("max(*.gene_test from memory) >= 120% and min(*.gene_test from memory) = S", item);
            Check("max(*.ratio from memory) = 40%", item);
            first.Missing = true;
            Check("sum(*.score from memory) = 0", item);
            Check("not (min(*.score from memory) != 0)", item);
            first.Applies = false;
            Check("sum(*.score from memory) = 20", item);
            Check("count(*[score = second:score] from memory) = 1", item);
            Console.WriteLine(passed + " checks passed");
        }
    }
}
