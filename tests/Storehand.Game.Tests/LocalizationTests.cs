#if STOREHAND_DEV_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Providers;
using Storehand.Menu;
using Storehand.Scripts;
using Storehand.Select;
using UnityEngine.Localization.Settings;

namespace Storehand.Game
{
    internal static partial class SelfTest
    {
        // Only invoked explicitly on a backed-up test installation.
        private static SuiteResult RunCatalogProbe(string stage)
        {
            var suite = new SuiteResult { Name = stage };

            try
            {
                foreach (string code in new[] { "en", "zh" })
                {
                    ScriptTranslations.TestLocale = LocalizationSettings.AvailableLocales.Locales
                        .First(l => ScriptTranslations.Code(l) == code);
                    try
                    {
                        ScriptTranslations.ReloadGlobals();
                        var binder = new ScriptBinder(FieldRegistryFactory.Registry);
                        CompileResult Sort(string label) => binder.Compile(
                            "-- lang: zh\non test do take 1 max by item:" + label + " * end", "reload.pssh");
                        var language = Sort("value").Blocks[0].Language;
                        var view = language.Bind("providers/item/fields");
                        string label = view.DisplayForScript("value");
                        string expected = stage == "catalog-direct" ? "测试价格" :
                            stage == "catalog-original" ? "物品价值" : "水";
                        var result = Sort(label);
                        var diagnostic = MessageCatalog.Format("compile.unknown_event", new object[] { "X", "Y" });
                        bool ok = MenuText.Title.Contains(code == "zh" ? "店伙计" : "Storehand") &&
                            diagnostic.Contains(code == "zh" ? "未知事件" : "Unknown event") &&
                            diagnostic.Contains("X") && diagnostic.Contains("Y") &&
                            language.Primary == "zh" && label == expected && view.Resolve(label) == "value" &&
                            result.Success && ((Take)result.Blocks[0].Statements[0]).Source.Options.Sort.Path == "item:value" &&
                            Sort("报价").Success == (stage == "catalog-alias");
                        string detail = MenuText.Title + " / " + diagnostic + " / " + label;
                        Add(suite, ok ? Ok(code, detail) : No(code, detail));
                    }
                    catch (Exception e) { Add(suite, No(code, e.ToString())); }
                }
            }
            finally
            {
                ScriptTranslations.TestLocale = null;
                ScriptTranslations.ReloadGlobals();
            }
            return suite;
        }

        private sealed class NestedProbeProvider : Provider<string>
        {
            public override string Kind => "test_receiver";
            public override IReadOnlyList<FieldDefinition> Fields { get; } = new[]
            {
                Field("level", FieldKind.Int, (_, ctx) => FieldValue.Int(ctx.Depth), translate: false)
            };

            protected override Func<string, FieldContext, bool> SupportsReceiver => (receiver, context) =>
                receiver.Length > 0 && context.Depth > 0;

        }

        private sealed class SortProbeProvider : Provider<GameItem>
        {
            private sealed class Counter { public int Value; }
            private readonly Counter counter = new Counter();
            public int Calls => counter.Value;
            public override string ProviderId => "probe";
            public override string Kind => FieldKind.Item;
            public override IReadOnlyList<FieldDefinition> Fields { get; }

            public SortProbeProvider()
            {
                var calls = counter;
                Fields = new[]
                {
                    Field("nested", "test_receiver", (item, _) => FieldValue.Reference("test_receiver", item.identifier), translate: false),
                    Field("cash", FieldKind.Int, (item, _) => null, translate: false),
                    Field("rank", FieldKind.Int, (item, _) =>
                    {
                        calls.Value++;
                        return FieldValue.Int(-item.uniqueId);
                    }, true, labelTable: "Mechanic", labelKey: "mech_module_stat_performance"),
                    Field("second", FieldKind.Int, (item, _) => null, true,
                        labelTable: "Mechanic", labelKey: "mech_module_stat_performance")
                };
            }
        }

        private static SuiteResult RunLocalization()
        {
            var suite = new SuiteResult { Name = "localization" };
            try
            {
                var fields = FieldRegistryFactory.Build();
                fields.RegisterKind(new NestedProbeProvider());
                var probe = new SortProbeProvider();
                fields.Register(probe);
                var binder = new ScriptBinder(fields);
                var selector = new Selector();
                var executor = new BlockExecutor.Compiler(fields);
                var runtime = new BlockExecutor(selector, new Mover());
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

                var liquidSort = TakeFrom(Compile("zh", "max by 液体量 * where 容量 > 0"));
                Verify("L15", liquidSort.Source.Options.Sort.Path == "liquid" &&
                    ((CondCompare)liquidSort.Source.Where).Path.Name == "capacity", "item liquid field translations");
                var dry = items.First(i => !i.IsTag("LIQUID_CONTAINER_TAG"));
                CheckItemGroups(fields, items.ToList(), suite);
                var shortCircuit = evaluator.Compile(Query("size < 0 and probe:rank > 0"));
                var shortOr = evaluator.Compile(Query("size >= 0 or probe:rank > 0"));
                var dryTarget = QueryTarget.ForItem(dry, 0);
                Verify("Delegate01", !shortCircuit(dryTarget) && shortOr(dryTarget) && probe.Calls == 0,
                    "short-circuit skips the right getter");

                var ranked = binder.Compile("-- lang: zh\non test do " +
                    "within 1 max by inventory:free inv > do take 2 min by value * end " +
                    "take 1 * from 1 max by inventory:free inv > to 0 back " +
                    "use 1 max by value * from inv > on 0 min by value * " +
                    "pour 0 * into 1 max by value * end", "ranked.pssh");
                if (!ranked.Success) throw new Exception(string.Join(" / ", ranked.Diagnostics));
                var rankedRun = runtime.Run(executor.Compile(ranked.Blocks[0]));
                Verify("Rank01", rankedRun.Error == null && rankedRun.Stats.Taken == 2 &&
                    rankedRun.Stats.Failed == 1 && rankedRun.Stats.Moved == 0 && rankedRun.Stats.SkippedStatements == 2,
                    rankedRun.Error ?? rankedRun.Stats.Summary);
                Verify("Rank02", !Compile("zh", "* from 1 max by unknownRank inv").Success &&
                    !Compile("zh", "* to 1 max by unknownRank back").Success &&
                    !binder.Compile("on test do use A on 1 max by unknownRank B end", "bad.pssh").Success,
                    "unknown sort fields rejected on scopes and targets");
                selector.RebuildRoots();

                var mutable = Compile("zh", "1 max by value * where size >= 0").Blocks[0];
                var entry = executor.Compile(mutable);
                var statement = (Take)mutable.Statements[0];
                ((CondCompare)statement.Source.Where).Path.Steps.Clear();
                ((CondCompare)statement.Source.Where).Value.IntValue = long.MaxValue;
                statement.Source.What.Items[0].Filter = new CondCompare();
                statement.Source.Options.Count = 0;
                mutable.Statements.Clear();
                var firstRun = runtime.Run(entry);
                var nextRun = runtime.Run(entry);
                Verify("Delegate02", firstRun.Error == null && nextRun.Error == null &&
                    firstRun.Stats.Taken == 1 && nextRun.Stats.Taken == 1 && !selector.Active,
                    "detached syntax, fresh memory and released roots");
                selector.RebuildRoots();

                var nested = Query("probe:nested.level >= 0");
                Verify("Kind02", evaluator.Eval(nested, QueryTarget.ForItem(dry, 2)) &&
                    !evaluator.Eval(nested, QueryTarget.ForItem(dry, 0)) &&
                    !Compile("zh", "* where probe:nested.day >= 0").Success,
                    "custom receiver, context propagation and Supports");
                Verify("World01", evaluator.EvalItem(Query("day >= 0 and world:天数 >= 0"), dry) &&
                    !Compile("zh", "* where value.day >= 0").Success, "world available only at root");
                Verify("World04", Compile("zh", "* where cash >= 0").Success &&
                    Compile("zh", "max by cash *").Success &&
                    Compile("zh", "* where world:cash >= 0 and probe:cash >= 0").Success,
                    "cross-kind dispatch in registration order");
                var worldSort = TakeFrom(Compile("zh", "max by world:day *")).Source.Options.Sort;
                var sorted = items.Take(3).ToList();
                var initial = sorted.ToArray();
                executor.Sort(selector.Language, sorted, worldSort, null);
                Verify("World02", sorted.SequenceEqual(initial) && worldSort.BoundKind == FieldKind.World,
                    "stable world sort");
                Verify("L16", !evaluator.EvalItem(Query("liquid = 0"), dry) &&
                    !evaluator.EvalItem(Query("capacity != 0"), dry), "dry items have no liquid fields");

                var zh = Compile("zh", "max by 物品价值 @医疗品#赃物 where 类型 has '医疗品' and 赃物 from 后台");
                var localized = TakeFrom(zh);
                var en = Compile("en", "max by value @Medical#stolen where type has 'Medical' and stolen from back");
                var english = TakeFrom(en);
                Verify("L01", localized.Source.Options.Sort.Path == "value" && localized.Source.From[0].Name.Text == "back" &&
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
                Cond Query(string expr) => TakeFrom(Compile("zh", "* where " + expr)).Source.Where;
                var waterSort = TakeFrom(Compile("zh", "max by part:水 * where 水 >= 50%"));
                var overrides = TranslationIndex.MergeLabels(
                    new Dictionary<string, string> { ["WATER"] = "自定义水" },
                    new Dictionary<string, string> { ["WATER"] = "liquid_water", ["FAT"] = "liquid_fat_oil" },
                    (table, key) => key == "liquid_fat_oil" ? "脂肪" : "水");
                Verify("NS01", overrides["WATER"] == "自定义水" && overrides["FAT"] == "脂肪",
                    "locale overrides before Mechanic keys");
                Verify("NS02", !Compile("zh", "* where storehand:value > 0").Success &&
                    !Compile("zh", "max by storehand:物品价值 *").Success &&
                    !Compile("zh", "* where item:WATER > 0").Success &&
                    TakeFrom(Compile("zh", "max by item:物品价值 * where item:value >= 0")).Source.Options.Sort.Path == "item:value",
                    "provider namespaces and rejected legacy qualifiers");
                Verify("Part01", waterSort.Source.Options.Sort.Path == "part:WATER" &&
                    ((CondCompare)waterSort.Source.Where).Path.Name == "WATER" &&
                    !Compile("zh", "* where part:UNKNOWN_PART = 0").Success, "part binding");
                var ordinary = items.First(i => !i.IsTag("CHEM_ITEM_TAG") && !i.IsTag("LIQUID_CONTAINER_TAG"));
                Verify("Part02", !evaluator.EvalItem(Query("part:WATER = 0"), ordinary) &&
                    !evaluator.EvalItem(Query("水 != 0%"), ordinary), "unsupported items");
                bool PartMatches(string expr, long amount, long total) =>
                    evaluator.MatchValues(Query(expr), new[] { PercentProvider.Create(amount, total) });
                Verify("Part03", PartMatches("水 = 0", 0, 0) && !PartMatches("水 = 0%", 0, 0) &&
                    PartMatches("水 = 0%", 0, 1) && PartMatches("part:水 in (1mL, 50%)", 2, 4) &&
                    PartMatches("WATER = 0.5L", 500000, 600000) &&
                    PartMatches("DREAM_CAP_EXTRACT = 99.05%", 1981, 2000), "units and percentages");
                var bottle = items.First(i => i.IsTag("LIQUID_CONTAINER_TAG"));
                Verify("Kind01", evaluator.EvalItem(Query("part:WATER.amount >= 0 and part:WATER.total >= 0"), bottle)
                    && !Compile("zh", "* where part:WATER.amount.unknown = 1").Success
                    && !Compile("zh", "max by depth *").Success, "bound getters and sorting opt-out");
                var partItems = new List<GameItem> { ordinary, bottle };
                executor.Sort(selector.Language, partItems, waterSort.Source.Options.Sort, null);
                Verify("Part04", partItems[0] == bottle && evaluator.EvalItem(Query("水 >= 0uL"), bottle),
                    "unavailable parts sort last");
                var chemicals = items.Where(i => i.IsTag("CHEM_ITEM_TAG") && !i.IsTag("LIQUID_CONTAINER_TAG")).ToList();
                var liquidAmount = Query("liquid >= 0");
                var partAmount = Query("part:CAFFEINE >= 0");
                var caffeine = Query("part:咖啡因 > 0%");
                var zero = Query("WATER = 0%");
                var nonzero = Query("WATER != 0%");
                Verify("Part05", chemicals.Count > 0 && chemicals.All(i =>
                    evaluator.EvalItem(caffeine, i) == (i.ReadTagInt("CURRENT_PART_CAFFEINE") > 0) &&
                    evaluator.EvalItem(partAmount, i) && !evaluator.EvalItem(liquidAmount, i)) &&
                    items.Where(i => i.IsTag("LIQUID_CONTAINER_TAG")).All(i =>
                        (evaluator.EvalItem(zero, i) || evaluator.EvalItem(nonzero, i)) ==
                        (WaterHelper.GetTotalVolume(i) > 0)), "chemical items=" + chemicals.Count);
                var tag = new TagState("TEST");
                bool TestTag(string expr)
                {
                    Cond test = Query("tag.TEST" + expr);
                    return evaluator.MatchValues(test, ItemQuery.TagValues(tag, (test as CondCompare)?.Path.Member));
                }
                tag.Enable();
                Verify("Q01", TestTag(" = 0") && TestTag(" = false") && TestTag(" = ''") &&
                    !TestTag(" = true"), "all defaults");
                tag.SetString("EMPTY");
                Verify("Q02", !TestTag(" = 0") && !TestTag(" < 1") && !TestTag(" = false") &&
                    TestTag(".valueInt = 0") && TestTag(" like 'EM%'") && TestTag(" regexp 'EM.*'"), "cross-type defaults");
                tag.SetInt(5).SetBool(true);
                Verify("Q03", TestTag(" = 5") && TestTag(" = true") && TestTag(" = EMPTY") &&
                    TestTag(" = '5'") && TestTag(" = 1") && !TestTag(" != 5") && TestTag(" != 4") &&
                    TestTag(" in (4,5)") && TestTag(" < 3"), "multi-value comparisons");
                tag.Disable();
                Verify("Q04", !TestTag(" != 4") && TestTag(".valueEnabled = false"), "disabled");
                var sample = items.First();
                var bad = new[] { "tag = A", "type in (A,B)", "type.X = 1", "tag.X.bad = 1",
                    "feature.X.realCondition = X", "value has X" };
                Verify("Q05", bad.All(x => !Compile("zh", "* where " + x).Success), "invalid query rejection");
                var fixture = new ItemFeature("CATEGORY_GENUINE_INJECTOR");
                fixture.SetConditions(ItemConditionList.CreateGenuineInjector(), ItemConditionList.CreateExpiredInjector());
                bool Feature(string expr)
                {
                    var c = (CondCompare)Query("feature" + expr);
                    return evaluator.MatchValues(c, ItemQuery.FeatureValues(sample, new ProjectionKey(c.Path), new[] { fixture }));
                }
                Verify("Q06", Feature(".免疫宁真伪 = 正品") && !Feature(" = 已过期") &&
                    Feature(".CATEGORY_GENUINE_INJECTOR = genuineInjector"), "public condition only");
                Verify("Q19", ScriptMenuWindow.FeatureOptions(sample, new[] { fixture }, zh.Blocks[0].Language)
                    .SequenceEqual(new[] { "feature.免疫宁真伪=正品" }), "do not insert the hidden state");
                // Prevent the native exposure callback from transforming an actual item.
                fixture.realCondition.onActivateActionId = null;
                fixture.SetExposed(true);
                Verify("Q07", Feature(" = 已过期") && !Feature(" = 正品") &&
                    !Feature(".免疫宁真伪.modValueDisplay = -75") &&
                    Feature(".免疫宁真伪.modValueDisplay = -50"), "exposed condition");
                fixture = ItemFeatureList.ShabbyFeature();
                Verify("Q08", Feature(".破旧.modValue = -75") && Feature(".CATEGORY_SHABBY = 破旧") &&
                    !Feature(" = 破旧") && !LabelerHelper.IsEditableLabelFeature(fixture), "shabby: explicit category only");
                fixture = new ItemFeature("CATEGORY_WATER_PURITY");
                fixture.SetConditions(ItemConditionList.CreatePureWater(), ItemConditionList.CreatePureWater());
                var water = (CondCompare)TakeFrom(Compile("en", "* where feature.CATEGORY_WATER_PURITY = 'Pure Water'")).Source.Where;
                Verify("Q10", Feature(".水质纯度 = 纯水") &&
                    evaluator.MatchValues(water, ItemQuery.FeatureValues(sample, new ProjectionKey(water.Path), new[] { fixture })),
                    "water in zh/en");
                var oldWater = fixture.GetCurrentItemCondition();
                oldWater.identifier = "旧标识";
                oldWater.display = "旧显示";
                bool WaterMatches(string suffix)
                {
                    var query = (CondCompare)TakeFrom(Compile("en", "* where feature.CATEGORY_WATER_PURITY" + suffix)).Source.Where;
                    return evaluator.MatchValues(query, ItemQuery.FeatureValues(sample, new ProjectionKey(query.Path), new[] { fixture }));
                }
                Verify("WaterLocale", WaterMatches(" = 'Pure Water'") && WaterMatches(" = '旧标识'") &&
                    WaterMatches(" = '旧显示'") && WaterMatches(".identifier = '旧标识'") &&
                    !WaterMatches(".identifier = 'Pure Water'"), "stored water labels after locale change");
                var menuFeatures = new[] { fixture, ItemFeatureList.ShabbyFeature(), fixture };
                var ids = ScriptMenuWindow.FeatureOptions(sample, menuFeatures, zh.Blocks[0].Language, true).ToList();
                Verify("Q20", ids.SequenceEqual(new[] { "feature.CATEGORY_WATER_PURITY=mech_condition_pure_water",
                    "feature.CATEGORY_SHABBY=shabby" }) && Compile("zh", ScriptMenuWindow.InsertToken("", new List<string>(), ids)).Success,
                    string.Join(",", ids));
                var options = ScriptMenuWindow.FeatureOptions(sample, menuFeatures, zh.Blocks[0].Language).ToList();
                var combined = ScriptMenuWindow.InsertToken("", new List<string>(), options);
                Verify("Q15", combined == "[feature.水质纯度=纯水,feature.破旧=破旧]" &&
                    TakeFrom(Compile("zh", combined)).Source.What.Items[0].Filter is CondAnd, "combined: " + combined);
                var englishOptions = ScriptMenuWindow.FeatureOptions(sample, new[] { fixture }, water.Path.Language).ToList();
                var single = ScriptMenuWindow.InsertToken("`123`", new List<string> { "@WATER", "#CONTAINER_TAG" }, englishOptions);
                Verify("Q16", single.StartsWith("`123`@WATER#CONTAINER_TAG[feature.") &&
                    single.EndsWith("=\"Pure Water\"]") && Compile("en", single).Success, "single: " + single);
                var keys = new Dictionary<string, TagState> { { "off", tag }, { "on", new TagState("on").Enable() } };
                Verify("Q17", ScriptMenuWindow.EnabledTagKeys(keys).SequenceEqual(new[] { "on" }) &&
                    ScriptMenuWindow.InsertToken("", new List<string>(), new List<string> { "" }) == "", "enabled only, empty selection");
                fixture.isDisabled = true;
                Verify("Q18", !ScriptMenuWindow.FeatureOptions(sample, new[] { fixture }, water.Path.Language).Any(),
                    "no disabled feature");
                Verify("Q11", !Feature(".水质纯度 = 纯水"), "disabled feature");
                var missing = Query("tag.MISSING_TEST_TAG != 0");
                var category = Query("feature has 破旧");
                Verify("Q12", items.All(i => !evaluator.EvalItem(missing, i) &&
                    evaluator.EvalItem(category, i) == (i.itemFeatures?.Any(f => f != null &&
                        f.category == "CATEGORY_SHABBY" && !f.isDisabled && (f.IsExposed() || !f.GetPublicHidden())) ?? false)),
                    "live category and missing tag");
                var sets = Query("tag has all (CONTAINER_TAG) and tag has any (CONTAINER_TAG,TEST) " +
                    "and tag not has TEST and type has none (TEST,UNKNOWN) and tag.CONTAINER_TAG.valueEnabled = true");
                Verify("Q09", items.Any(i => i.IsTag("CONTAINER_TAG")) &&
                    items.All(i => evaluator.EvalItem(sets, i) == i.IsTag("CONTAINER_TAG")), "live tags and sets");
                var numeric = new TagState("TEST");
                numeric.Enable().SetLong(9007199254740993L).SetDouble(0.125).SetFloat(-1.5f);
                bool Numeric(string comparison) => evaluator.MatchValues(Query("tag.TEST " + comparison),
                    ItemQuery.TagValues(numeric, null));
                Verify("Q13", Numeric("= 9007199254740993") && !Numeric("= 9007199254740992") &&
                    Numeric("= 0.125") && Numeric("= -1.5"), "integer precision and signed decimals");
                var compound = Query("tag.CONTAINER_TAG.valueEnabled and tag has none (NO_TAG) and type not has NO_TYPE");
                Verify("Q14", items.All(i => evaluator.EvalItem(compound, i) == i.IsTag("CONTAINER_TAG")),
                    "bare bool member and negative membership");
                bool Match(FieldValue value, string expr) =>
                    evaluator.MatchValues(Query("tag.TEST" + expr), new[] { value });
                Verify("CMP1", !Match(FieldValue.Int(9), " > '50'") && Match(FieldValue.Int(1), " = true")
                    && Match(FieldValue.Bool(true), " > 0") && !Match(FieldValue.Bool(true), " > 1")
                    && !Match(FieldValue.Bool(false), " = 'false'"), "boolean and numeric ordering");
                Verify("CMP2", Match(FieldValue.String("09"), " = 9") && !Match(FieldValue.String("09"), " = '9'")
                    && Match(FieldValue.String("10"), " < '2'") && !Match(FieldValue.String("10"), " < 2")
                    && Match(FieldValue.Float(0.5), "") && Match(FieldValue.Bool(true), " in ('x','1')"),
                    "ordinal, numeric, truthiness and membership");
                Verify("CMP3", new[] { "", " ", " 0", "0x0", "Infinity", "0ml", "1e2", "NaN" }.All(s =>
                    Match(FieldValue.String(s), " != 0") && !Match(FieldValue.String(s), " >= 0"))
                    && Match(FieldValue.Long(9007199254740993L), " > '9007199254740992'"), "strict decimal");
                Verify("CMP4", !Match(FieldValue.Int(1), " like '%'") && !Match(FieldValue.Bool(true), " regexp '.*'")
                    && Match(FieldValue.String("%_"), @" like '\%\_'") && !Match(FieldValue.String("ab"), @" like '\%\_'")
                    && !Match(FieldValue.String("ab"), " regexp '['"), "text only and escapes");
                Verify("CMP5", ((CondCompare)Query("contraband_level > '高级违禁品'")).Value.IntValue == 3, "catalog order");
                Verify("CMP6", !evaluator.EvalItem(Query("value like '%'"), sample)
                    && !evaluator.EvalItem(Query("broken regexp '.*'"), sample)
                    && evaluator.EvalItem(Query("broken > 0"), sample) == evaluator.EvalItem(Query("broken"), sample)
                    && evaluator.EvalItem(Query("value >= '0'"), sample) == evaluator.EvalItem(Query("value >= 0"), sample),
                    "ordinary field evaluation");
                var levels = TakeFrom(Compile("zh", "* where 违禁品等级 in ('高级违禁品', '高危级违禁品')"));
                var raw = TakeFrom(Compile("en", "* where contraband_level in (3, 4)"));
                Verify("L03", items.All(i => evaluator.EvalItem(levels.Source.Where, i) == evaluator.EvalItem(raw.Source.Where, i))
                    && ((CondIn)levels.Source.Where).Values[0].IntValue == 3, "integer catalog matches=" +
                    items.Count(i => evaluator.EvalItem(levels.Source.Where, i)));
                var mixed = Compile("en, zh", "min by 名称 * where 是机器 or 是容器");
                var sort = TakeFrom(mixed).Source.Options.Sort;
                var names = mixed.Blocks[0].Language;
                Verify("L04", names.Primary == "en" && sort.Path == "name" &&
                    names.Resolve("items/feature", "冰镇") == "chilled" &&
                    names.Resolve("script/location", "配给站") == "commissary" &&
                    names.Resolve("items/tag", "违禁品") == "CONTRABAND_ITEM_TAG" &&
                    names.Resolve("items/tag", "已报废") == "BROKEN_MACHINE_TAG" &&
                    names.Display("items/name", "pink_injector") != "奥克西莫注射器" &&
                    zh.Blocks[0].Language.Display("items/name", "pink_injector") == "奥克西莫注射器", "ordered language and catalogs");
                var list = items.Take(80).ToList();
                selector.Language = names;
                var ordered = list.OrderBy(i => GeneralHelper.HasCustomName(i) ? Selector.DisplayName(i) :
                    names.Display("items/name", i.identifier), StringComparer.Ordinal).ToList();
                executor.Sort(selector.Language, list, sort, null);
                Verify("L05", list.Count > 0 && list.SequenceEqual(ordered), "primary language ordering");
                var custom = TakeFrom(Compile("zh", "max by probe:rank * where probe:rank < 0"));
                executor.Sort(selector.Language, list, custom.Source.Options.Sort, null);
                Verify("L06", probe.Calls == list.Count && list.SequenceEqual(list.OrderBy(i => i.uniqueId)) &&
                    evaluator.EvalItem(custom.Source.Where, list[0]), "provider sorting and qualification");
                var automatic = Compile(null, "*");
                Verify("L07", automatic.Success && automatic.Blocks[0].Language.Primary ==
                    ScriptTranslations.Code(ModHelper.GetCurrentLocale()) && automatic.Diagnostics.Any(x =>
                    x.Severity == DiagnosticSeverity.Warning), "missing header uses player locale");
                Verify("L08", binder.Compile("-- lang: zh\nafter 关店 do forget end", "zh").Success &&
                    !binder.Compile("-- lang: en\nafter 关店 do forget end", "en").Success, "event language isolation");
                Verify("L09", !Compile("zh", "max by probe:性能 *").Success &&
                    !Compile("zh", "* where probe:性能 < 0").Success &&
                    TakeFrom(Compile("zh", "max by probe:second *")).Source.Options.Sort.Path == "probe:second",
                    "ambiguous translated fields require raw keys");
                var actual = binder.Compile("-- lang: zh\non 测试 when world:天数 >= 0 do take 1 max by item:占用格数 * where item:物品价值 >= 0 from 随身 end", "bound");
                TakeFrom(actual);
                var run = runtime.Run(executor.Compile(actual.Blocks[0]));
                Verify("L10", !run.Skipped && run.Error == null && run.Stats.Taken == 1 && selector.Language == names,
                    "localized block execution: " + run.Error);
                selector.RebuildRoots();
                var eventCheck = binder.Compile("-- lang: zh\nafter 出发 when event.地点 = '配给站' do forget end", "event");
                Verify("L11", eventCheck.Success && ((CondCompare)eventCheck.Blocks[0].When).Value.Text == "commissary",
                    "event.location => commissary");
                var cn = zh.Blocks[0].Language;
                Verify("L12", cn.Resolve("field/Item", "是机器") == "is_machine" &&
                    cn.Resolve("field/Item", "是容器") == "is_container" &&
                    cn.Resolve("field/Item", "容量") == "capacity" &&
                    cn.Resolve("field/Item/item", "液体量") == "liquid" &&
                    cn.Resolve("field/Inventory", "空余格数") == "free" &&
                    cn.Resolve("field/Item", "标签") == "injector_label" &&
                    cn.Resolve("field/Item/chem", "标签") == "injector_label" &&
                    cn.Resolve("field/Item/module", "模组卡住") == "stuck", "field resources and scope");
                var pane = TakeFrom(Compile("zh", "* from fridge::冷藏区"));
                Verify("L13", pane.Source.From[0].Pane == "chill" && pane.Source.From[0].Name.Pane == "chill" &&
                    en.Blocks[0].Language.Resolve("script/pane", "冷藏区") == "冷藏区", "localized fridge pane");
                var fridge = items.First(i => i.identifier == "fridge" && Selector.PanesOf(i, null).Count > 1);
                bool Matches(string suffix) => executor.ProbePanel(runtime, fridge, null,
                    TakeFrom(Compile("zh", "*" + suffix)).Source.What.Items[0]);
                Verify("NS03", Matches("::冷藏区[inventory:空余格数 >= 0]") &&
                    Matches("::chill[inventory:free >= 0]"), "qualified inventory fields");
                Verify("PAN1", !Matches("[free >= 0]") && !Matches("[locked != true]") &&
                    Matches("[id = fridge]") && Matches("::冷藏区[空余格数 >= 0]"), "unique inventory and owner");
                Verify("PAN2", Matches(":has(::chill)") && Matches(":has(::0)") &&
                    Matches(":has(::* >= 2)") && Matches(":not(:has(::missing))") &&
                    !Matches(":not(:has(::chill))"), "panel membership and negation");
                var chill = Selector.PanesOf(fridge, "chill").Single();
                Verify("World03", evaluator.Eval(Query("world:day >= 0 and inventory:free >= 0"),
                    QueryTarget.ForSelection(null, chill, 0)), "world and inventory without item");
                Verify("PAN3", Matches(":has(::chill[locked=true])") == chill.IsInsertLocked() &&
                    Matches(":has(::chill[not locked])") != chill.IsInsertLocked() &&
                    evaluator.Eval(Query("free >= 0"), QueryTarget.ForSelection(null, chill, 0)),
                    "actual lock and inventory without item");
                var group = new Selector.Panel();
                var inner = new Selector.Panel { Index = 0 };
                for (int i = 0; i < 2; i++)
                {
                    var leaf = new Selector.Panel { Index = i };
                    leaf.Spaces.Add(chill);
                    inner.Add(leaf);
                }
                group.Add(inner);
                bool Nested(string suffix) => executor.ProbePanel(runtime, fridge, group,
                    TakeFrom(Compile("zh", "*" + suffix)).Source.What.Items[0]);
                Verify("PAN4", Nested("::0[free >= 0]") && Nested(":has(::0::*[free >= 0] = 2)") &&
                    Nested("::0::1[free >= 0]") && !Nested("::0::2"), "nested panels sharing storage");
                var more = new Selector.Panel { Index = 2 };
                more.Spaces.Add(Selector.PanesOf(fridge, null).First(i => i != chill));
                inner.Add(more);
                Verify("PAN5", !Nested("::0[free >= 0]") && Nested(":has(::0:has(::2[free >= 0]))"),
                    "group with distinct inventories");
                int Spaces(string address) => executor.ProbeScope(runtime, TakeFrom(Compile("zh", "* from " + address)).Source.From[0]);
                int counter = Spaces("counter");
                Verify("PAN6", Spaces("back[free >= 0]") == 1 && Spaces("default[free >= 0]") == 0 &&
                    Spaces("default") > 1 && Spaces("counter[free >= 0]") == (counter == 1 ? 1 : 0),
                    "single and aggregate roots, accessible counter inventories=" + counter);
                string uid = "`" + fridge.uniqueId + "`";
                var panes = Selector.PanesOf(fridge, null);
                var rankedPanes = executor.RankedSpaces(runtime, TakeFrom(Compile("zh",
                    "* from 2 max by inventory:free " + uid + "::*," + uid + "::*")).Source);
                Verify("Rank03", rankedPanes.Count == 2 && rankedPanes.Distinct().Count() == 2 &&
                    rankedPanes.Select(i => InventoryMetrics.FreeSpace(i)).SequenceEqual(
                        panes.Select(i => InventoryMetrics.FreeSpace(i)).OrderByDescending(x => x).Take(2)),
                    "rank distinct panels of a single owner across paths");
                Verify("PAN7", Spaces(uid + "::chill[free >= 0]") == 1 &&
                    Spaces(uid + ":has(::chill)") == Selector.PanesOf(fridge, null).Count &&
                    Spaces(uid + "[free >= 0]") == 0, "panel selection vs owner filtering");
                bool InMemory(string expression) => executor.ProbeMemory(runtime, fridge, TakeFrom(Compile("zh", expression)).Source);
                Verify("PAN8", InMemory("*::chill from memory where free >= 0") &&
                    !InMemory("* from memory where free >= 0") && InMemory("*:has(::chill) from memory"),
                    "memory selection preserves inventory boundaries");
                var localName = TakeFrom(Compile("zh", "'奥克西莫注射器'")).Source.What.Items[0];
                selector.Language = cn;
                int named = items.Count(i => selector.Matches(i, localName));
                Verify("L14", named == items.Count(i => i.identifier == "pink_injector" && !GeneralHelper.HasCustomName(i)) &&
                    cn.Resolve("items/name", "奥克西莫注射器") == "pink_injector", "localized item names=" + named);
                var multi = Compile("zh, en, ja", "*").Blocks[0].Language;
                var menuSample = items.First(i => i.itemTypes?.Count > 0 && !GeneralHelper.HasCustomName(i) &&
                    multi.Pages().All(p => p.Display("items/name", i.identifier) != i.identifier));
                Verify("Q21", new ScriptMenuWindow().ProbeOptions(menuSample, multi),
                    "zh/en/ja core names, independent modifier counts and preview removal");
            }
            catch (Exception ex) { Add(suite, No("L-ERR", ex.ToString())); }
            return suite;
        }
    }
}
#endif
