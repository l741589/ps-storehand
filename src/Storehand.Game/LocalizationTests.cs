#if STOREHAND_DEV_BUILD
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
    internal static partial class SelfTest
    {
        private sealed class SortProbe : IFieldProviderV2
        {
            public int Calls;
            public string ProviderId => "probe";
            public FieldScope Scope => FieldScope.Item;
            public IReadOnlyList<FieldDefinition> Fields { get; } = new[]
                {
                    new FieldDefinition("rank", FieldKind.Int, true, labelTable: "Mechanic", labelKey: "type_water"),
                    new FieldDefinition("second", FieldKind.Int, true, labelTable: "Mechanic", labelKey: "type_water")
                };
            IEnumerable<string> IFieldProvider.Fields => new[] { "rank", "second" };
            public bool Supports(in FieldContext ctx) => true;
            public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
            {
                Calls++;
                value = FieldValue.Int(-ctx.Item.uniqueId);
                return field == "rank";
            }
        }

        private static SuiteResult RunLocalization()
        {
            var suite = new SuiteResult { Name = "localization" };
            try
            {
                var fields = new FieldRegistry();
                foreach (var provider in ProviderRuntime.Registry.Providers) fields.Register(provider);
                var probe = new SortProbe();
                fields.Register("testmod", probe);
                var binder = new ScriptBinder(fields);
                var selector = new Selector();
                var executor = new BlockExecutor(selector, new Mover(), fields);
                var evaluator = new CondEvaluator(fields);
                var items = selector.AllLiveItemsGraph(int.MaxValue, int.MaxValue);
                CompileResult Compile(string lang, string body) => binder.Compile(
                    (lang == null ? "" : "-- lang: " + lang + "\n") + "on test do take " + body + " end", "loc.pssh");
                Take TakeFrom(CompileResult r)
                {
                    if (!r.Success) throw new Exception(string.Join(" / ", r.Diagnostics));
                    return (Take)r.Blocks[0].Statements[0];
                }
                void Verify(string id, bool ok, string detail) => Add(suite, ok ? Ok(id, detail) : No(id, detail));

                var zh = Compile("zh", "max by 物品价值 @医疗品#赃物 where 类型 = '医疗品' and 赃物 from 后台");
                var localized = TakeFrom(zh);
                var en = Compile("en", "max by value @Medical#stolen where type = 'Medical' and stolen from back");
                var english = TakeFrom(en);
                Verify("L01", localized.Sort.Path == "value" && localized.Source.From[0].Name.Text == "back" &&
                    !Compile("en", "* where 是机器").Success && !Compile("zh", "max by tag *").Success &&
                    !Compile("zh", "max by missing *").Success, "localized roots, fields and rejected sort keys");
                int count = 0;
                bool equal = true;
                foreach (var item in items)
                {
                    selector.Language = zh.Blocks[0].Language;
                    bool expected = item.IsGameItemType("MEDICAL") && item.IsTag("STOLEN_TAG");
                    if (expected) count++;
                    equal &= selector.Matches(item, localized.Source.What.Items[0]) == expected;
                    equal &= evaluator.EvalItem(localized.Source.Where, item) == expected;
                    selector.Language = en.Blocks[0].Language;
                    equal &= selector.Matches(item, english.Source.What.Items[0]) == expected;
                    equal &= evaluator.EvalItem(english.Source.Where, item) == expected;
                    equal &= !selector.Matches(item, localized.Source.What.Items[0]);
                }
                Verify("L02", equal, "zh/en selectors and conditions vs IDs, matches=" + count);
                var levels = TakeFrom(Compile("zh", "* where 违禁品等级 in ('高级违禁品', '高危级违禁品')"));
                var raw = TakeFrom(Compile("en", "* where contraband_level in (3, 4)"));
                Verify("L03", items.All(i => evaluator.EvalItem(levels.Source.Where, i) == evaluator.EvalItem(raw.Source.Where, i))
                    && ((CondIn)levels.Source.Where).Values[0].IntValue == 3, "integer catalog matches=" +
                    items.Count(i => evaluator.EvalItem(levels.Source.Where, i)));
                var mixed = Compile("en, zh", "min by 名称 * where 是机器 or 是容器");
                var sort = TakeFrom(mixed).Sort;
                var names = mixed.Blocks[0].Language;
                Verify("L04", names.Primary == "en" && sort.Path == "name" &&
                    names.Resolve("storehand/itemFeature", "冰镇") == "chilled" &&
                    names.Resolve("location", "配给站") == "commissary" &&
                    names.Resolve("storehand/itemTag", "违禁品") == "CONTRABAND_ITEM_TAG" &&
                    names.Resolve("storehand/itemTag", "已报废") == "BROKEN_MACHINE_TAG" &&
                    names.Display("item", "pink_injector") != "奥克西莫注射器" &&
                    zh.Blocks[0].Language.Display("item", "pink_injector") == "奥克西莫注射器", "ordered language and catalogs");
                var list = items.Take(80).ToList();
                selector.Language = names;
                var ordered = list.OrderBy(i => GeneralHelper.HasCustomName(i) ? Selector.DisplayName(i) :
                    names.Display("item", i.identifier), StringComparer.Ordinal).ToList();
                executor.Sort(list, sort, null);
                Verify("L05", list.Count > 0 && list.SequenceEqual(ordered), "primary language ordering");
                var custom = TakeFrom(Compile("zh", "max by testmod:rank * where testmod:rank < 0"));
                executor.Sort(list, custom.Sort, null);
                Verify("L06", probe.Calls == list.Count && list.SequenceEqual(list.OrderBy(i => i.uniqueId)) &&
                    evaluator.EvalItem(custom.Source.Where, list[0]), "provider sorting and qualification");
                var automatic = Compile(null, "*");
                Verify("L07", automatic.Success && automatic.Blocks[0].Language.Primary ==
                    ScriptTranslations.Code(ModHelper.GetCurrentLocale()) && automatic.Diagnostics.Any(x =>
                    x.Severity == DiagnosticSeverity.Warning), "missing header uses player locale");
                Verify("L08", binder.Compile("-- lang: zh\nafter 关店 do forget end", "zh").Success &&
                    !binder.Compile("-- lang: en\nafter 关店 do forget end", "en").Success, "event language isolation");
                var first = TakeFrom(Compile("zh", "max by testmod:水 * where testmod:水 < 0"));
                Verify("L09", first.Sort.Path == "testmod:rank" &&
                    ((CondCompare)first.Source.Where).Path.Name == "rank" &&
                    TakeFrom(Compile("zh", "max by testmod:second *")).Sort.Path == "testmod:second",
                    "same mod, first declared translation wins and raw key remains available");
                var actual = binder.Compile("-- lang: zh\non 测试 when 天数 >= 0 do take 1 max by 占用格数 * where 物品价值 >= 0 from 随身 end", "bound");
                TakeFrom(actual);
                var run = executor.Run(actual.Blocks[0]);
                Verify("L10", !run.Skipped && run.Error == null && run.Stats.Taken == 1 && selector.Language == actual.Blocks[0].Language,
                    "localized block execution: " + run.Error);
                var eventCheck = binder.Compile("-- lang: zh\nafter 出发 when event.地点 = '配给站' do forget end", "event");
                Verify("L11", eventCheck.Success && ((CondCompare)eventCheck.Blocks[0].When).Value.Text == "commissary",
                    "event.location => commissary");
                var cn = zh.Blocks[0].Language;
                Verify("L12", cn.Resolve("field/Item", "是机器") == "is_machine" &&
                    cn.Resolve("field/Item", "是容器") == "is_container" &&
                    cn.Resolve("field/Liquid", "容量") == "capacity" &&
                    cn.Resolve("field/Container", "空余格数") == "free" &&
                    cn.Resolve("field/Item", "标签") == "标签", "field resources and scope");
                var pane = TakeFrom(Compile("zh", "* from fridge::冷藏区"));
                Verify("L13", pane.Source.From[0].Pane == "chill" && pane.Source.From[0].Name.Pane == "chill" &&
                    en.Blocks[0].Language.Resolve("pane", "冷藏区") == "冷藏区", "localized fridge pane");
                var localName = TakeFrom(Compile("zh", "'奥克西莫注射器'")).Source.What.Items[0];
                selector.Language = cn;
                int named = items.Count(i => selector.Matches(i, localName));
                Verify("L14", named == items.Count(i => i.identifier == "pink_injector" && !GeneralHelper.HasCustomName(i)) &&
                    cn.Resolve("item", "奥克西莫注射器") == "pink_injector", "localized item names=" + named);
            }
            catch (Exception ex) { Add(suite, No("L-ERR", ex.ToString())); }
            return suite;
        }
    }
}
#endif
