#if STOREHAND_DEV_BUILD
using System;
using System.Linq;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Providers;
using Storehand.Scripts;
using UnityEngine.Localization.Settings;

namespace Storehand.Game
{
    internal static partial class SelfTest
    {
        private static void CheckItemGroups(FieldRegistry registry, List<GameItem> items, SuiteResult suite)
        {
            void Check(string name, bool result, string detail) =>
                Add(suite, result ? Ok(name, detail) : No(name, detail));

            var binder = new ScriptBinder(registry);
            var evaluator = new CondEvaluator(registry);
            Take Bind(string body)
            {
                var script = binder.Compile("-- lang: zh\non test do take " + body + " end", "providers.pssh");
                if (!script.Success) throw new Exception(body + ": " + string.Join(",", script.Diagnostics));
                return (Take)script.Blocks[0].Statements[0];
            }
            Func<GameItem, bool> Match(string text)
            {
                var test = evaluator.Compile(Bind("* where " + text).Source.Where);
                return item => test(QueryTarget.ForItem(item, 0));
            }
            var samples = new Dictionary<string, int>();
            foreach (var group in registry.Providers.OfType<ItemGroupProvider>())
            {
                var supports = group.Supports;
                foreach (var item in items)
                {
                    var v = FieldValue.Reference(FieldKind.Item, item);
                    if (!supports(v, default)) continue;
                    foreach (var field in group.Fields)
                    {
                        var result = field.Reader.Read(v, default);
                        if (!result.HasValue) continue;
                        if (result.Value.Kind != field.Kind) throw new Exception(group.ProviderId + ":" + field.Key);
                        samples.TryGetValue(group.ProviderId, out int n);
                        samples[group.ProviderId] = n + 1;
                    }
                }
            }
            Check("Items01", samples.ContainsKey("module") && samples.ContainsKey("fish"),
                string.Join(", ", samples.Select(x => x.Key + "=" + x.Value)));
            var injectors = items.Where(i => i.IsTag("INS_INJECTOR_TAG") && i.itemFeatures != null).ToList();
            var label = Match("chem:标签 != 2147483647");
            bool Known(GameItem i) => i.itemFeatures.Any(f => f != null && f.identifier == "CATEGORY_GENUINE_INJECTOR"
                && ItemQuery.Visible(i, f) && f.IsExposed()) && i.IsTag("INJECTOR_LABEL");
            Check("InjectorFeatures", injectors.Any(Known) && injectors.Any(i => !Known(i)) &&
                injectors.All(i => label(i) == Known(i)), "hidden label stays missing even for !=");
            var age = Match("age >= 0");
            var animal = Match("animal:年龄 >= 0");
            var fish = Match("fish:age >= 0");
            var wine = Match("wine:age >= 0");
            Check("Items02", items.Any(animal) && items.Any(fish) &&
                items.All(i => age(i) == (animal(i) || fish(i) || wine(i))), "bare age dispatch");
            var eggs = Match("fish:fertilized = false");
            Check("Items03", items.Any(eggs) && items.All(i => eggs(i) ==
                (i.IsTag("FISH_ROE_TAG") && !i.IsTag("FISH_FERTILIZED_TAG"))), "disabled and missing vs inapplicable");
            var healthy = Match("animal:statuses has none (死亡, 患病)");
            Check("Items04", items.Any(healthy) && items.All(i => healthy(i) ==
                (i.IsTag("ANIMAL_ITEM_TAG") && !i.IsTag("ANIMAL_IS_DEAD_TAG") && !i.IsTag("ANIMAL_DISEASED_TAG"))), "state set");
            var premium = Match("module:effects has 优质");
            Check("Items05", items.Any(premium) && items.All(i => premium(i) ==
                (i.IsTag("MODULE_TAG") && new[] { "MODULE_EFFECT1_TAG", "MODULE_EFFECT2_TAG" }.Any(k =>
                    i.IsTag(k) && i.ReadTagString(k) == "MODULE_EFFECT_PREMIUM"))), "string slots");
            var metal = Match("recipe:ingredients.metal_ingot >= 1");
            var explicitCount = Match("recipe:ingredients.metal_ingot.count >= 1");
            var has = Match("recipe:ingredients has metal_ingot");
            Check("Items06", items.Any(metal) && items.All(i => metal(i) == explicitCount(i) && metal(i) == has(i)), "recipe map");
            var trait = Match("plant:traits.高产 >= 1");
            var rank = Match("plant:traits.bountiful.rank >= 1");
            Check("Items07", items.Any(rank) && items.All(i => trait(i) == rank(i)), "plant map");
            var sorted = items.Where(age).ToList();
            var order = Bind("max by age *").Source.Options.Sort;
            long Age(GameItem i) => i.ReadTagInt(i.IsTag("ANIMAL_ITEM_TAG") ? "ANIMAL_AGE_TAG" :
                i.IsTag("WINE_CONTAINER_TAG") ? "AGE_INT" : "FISH_AGE_TAG");
            var expected = sorted.OrderByDescending(Age).ToArray();
            new BlockExecutor.Compiler(registry).Sort(null, sorted, order, null);
            Check("Items08", sorted.Count > 1 && order.Alternatives?.Length == 3 && sorted.SequenceEqual(expected), "bare sort");
            var lang = binder.Compile("-- lang: zh\non test do forget end", "menu").Blocks[0].Language;
            var sample = items.First(premium);
            var options = Menu.ScriptMenuWindow.DomainOptions(sample, registry, lang, false).ToList();
            Check("Items09", options.Count > 0 && options.All(o => Match(o)(sample)), "menu round trip");
            bool Localized(string catalog, string id, string label) =>
                lang.Display(catalog, id) == label && lang.Resolve(catalog, label) == id;
            Check("Enum01", registry.Catalogs.TryGetValue("enums/plant/trait", out var traits) &&
                traits.SequenceEqual(PlantTraitRegistry.All.Select(t => t.id)) &&
                registry.Catalogs.TryGetValue("enums/gunmod/slot", out var slots) &&
                slots.Contains("special") && Localized("enums/gunmod/slot", "special", "特殊槽位"),
                "runtime trait IDs and static slot registration");
            Check("Items20", Localized("enums/plant/trait", "unappetizing", "难以下咽")
                && Localized("enums/fish/species", "FISH_GUTTER_TILAPIA", "阴沟罗非鱼")
                && Localized("items/name", "fillerweed_seed", "填料草种子")
                && Localized("items/name", "fillerweed", "填料草")
                && Localized("enums/animal/species", "ANIMAL_RAT", "老鼠")
                && Localized("items/manufacturer", "republic_navy", "共和国海军"), "localized values");
            bool MenuMatches(GameItem source, string prefix, int count, bool raw)
            {
                var choices = Menu.ScriptMenuWindow.DomainOptions(source, registry, lang, raw)
                    .Where(o => o.StartsWith(prefix) && (o.Contains(" has ") || o.Contains("."))).ToArray();
                return choices.Length >= count && choices.All(o => Match(o)(source));
            }
            Check("Items21", new[] { true, false }.All(raw =>
                MenuMatches(items.First(rank), raw ? "plant:traits" : "plant:植物特性", 2, raw)
                && MenuMatches(items.First(metal), raw ? "recipe:ingredients" : "recipe:配方材料", 3, raw)), "map menu round trip");
            var zh = LocalizationSettings.AvailableLocales.Locales.First(l => ScriptTranslations.Code(l) == "zh");
            var duplicates = new List<string>();
            foreach (string resource in registry.Providers.Select(p => p.FieldCatalog).Where(ScriptTranslations.Resources.Contains)
                .Concat(registry.Catalogs.Keys).Distinct())
            {
                var domain = ScriptTranslations.Resources.Require(resource);
                var direct = domain.Read("zh.properties");
                if (direct.Count == 0) continue;
                var native = TranslationIndex.MergeLabels(new Dictionary<string, string>(), domain.Read("keys.properties"),
                    (table, key) => LocalizationSettings.StringDatabase.GetTable(table, zh)?.GetEntry(key)?.LocalizedValue);
                foreach (var pair in direct)
                    if (native.TryGetValue(pair.Key, out var nativeLabel) && nativeLabel == pair.Value)
                        duplicates.Add(resource + "." + pair.Key);
            }
            Check("Items23", duplicates.Count == 0, "redundant zh overrides: " + string.Join(", ", duplicates));
            var qualifiedFish = items.First(fish);
            var dict = (qualifiedFish.modifiedState ?? qualifiedFish.state).dict;
            var snapshot = new Dictionary<string, TagState>(dict);
            try
            {
                // Replace references only, never mutate existing tag records.
                void Put(string key, TagState tag) => dict[key] = tag;
                void Flag(string key) => Put(key, new TagState(key).Enable());
                void Int(string key, int n) => Put(key, new TagState(key).Enable().SetInt(n));
                void Float(string key, float n) => Put(key, new TagState(key).Enable().SetFloat(n));
                void Str(string key, string s) => Put(key, new TagState(key).Enable().SetString(s));
                Flag("ANIMAL_ITEM_TAG");
                Flag("MODULE_TAG");
                Int("TEMP_PERCENTAGE_EFFICIENCY_INT", 0);
                dict.Remove("BONUS_PERCENTAGE_EFFICIENCY_INT");
                dict.Remove("LEARNING_ALGO_MAX_EFFICIENCY_INT");
                Check("CompositeMissing", Match("module:效率 has 临时加成 and module:efficiency not has value")(qualifiedFish)
                    && Match("module:效率.临时加成 = 0")(qualifiedFish) && !Match("module:efficiency != 10")(qualifiedFish),
                    "zero present without default");
                Int("BONUS_PERCENTAGE_EFFICIENCY_INT", 23);
                Check("CompositeDefault", Match("module:efficiency = 23 and module:efficiency.value in (23, 42)")(qualifiedFish)
                    && !binder.Compile("on test do take * where module:efficiency has unknown end", "bad").Success
                    && !registry.Has(FieldKind.Item, "module:efficiency_pct"), "shorthand and invalid member");
                foreach (bool raw in new[] { true, false })
                {
                    var prefix = raw ? "module:efficiency" : "module:效率";
                    var opts = Menu.ScriptMenuWindow.DomainOptions(qualifiedFish, registry, lang, raw)
                        .Where(o => o.StartsWith(prefix)).ToArray();
                    Check("CompositeMenu" + raw, opts.SequenceEqual(new[] { prefix + "=23",
                        prefix + (raw ? ".temp" : ".临时加成") + "=0" }) && opts.All(o => Match(o)(qualifiedFish)),
                        string.Join(", ", opts));
                }
                FieldRegistry Pair(string args)
                {
                    var probe = new FieldRegistry();
                    probe.RegisterKind(new ItemFieldProvider());
                    JsonProviderFactory.Load(probe, name => name == "index" ? "{'providers':['example'],'types':['example','more']}" :
                        name == "types/example" ? "[{'id':'other','members':{'n':{'kind':'int'}}}]" :
                        name == "types/more" ? @"[{'id':'pair','members':{
                            'x':{'kind':'int','tag':'{a}_{b}_{a}'},'y':{'kind':'string'}}}]" :
                        "[{'id':'example','fields':{'size_pair':{'kind':'pair','args':" + args +
                        ",'tags':{'y':'PAIR_TEXT'}}}}]");
                    return probe;
                }
                Int("PAIR_SIZE_PAIR", -12);
                Str("PAIR_TEXT", "test");
                var pair = Pair("{'a':'PAIR','b':'SIZE'}");
                var pairBinder = new ScriptBinder(pair);
                bool Compiles(string body) => pairBinder.Compile("on test do take " + body + " end", "pair").Success;
                var paths = Menu.ScriptMenuWindow.DomainOptions(qualifiedFish, pair, lang, true).ToList();
                Check("CompositePair", paths.SequenceEqual(new[] { "example:size_pair.x=-12", "example:size_pair.y=\"test\"" })
                    && Compiles("* where example:size_pair has x and " + string.Join(" and ", paths))
                    && !Compiles("* where example:size_pair = 0") && !Compiles("max by example:size_pair *"),
                    string.Join(", ", paths));
                int rejectedArgs = 0;
                foreach (var args in new[] { "{'a':'A'}", "{'a':'A','b':'B','extra':'C'}", "{'a':'{b}','b':'B'}" })
                {
                    try { Pair(args); }
                    catch (ArgumentException) { rejectedArgs++; }
                }
                Check("CompositeArgs", rejectedArgs == 3, "missing, unused, recursive");
                Flag("ANIMAL_FERTILITY_TAG_PARTNER_ALLELE_A");
                Check("CompositeGene", Match("animal:fertility has partner_a and animal:fertility.partner_a = 0")(qualifiedFish),
                    "gene tag expansion");
                Str("ANIMAL_SPECIES_TAG", "ANIMAL_RAT");
                Float("ANIMAL_FERTILITY_TAG", 56);
                Float("ANIMAL_FERTILITY_TAG_ALLELE_A", 70);
                var genePath = (CondCompare)Bind("* where animal:fertility = 56").Source.Where;
                var allelePath = (CondCompare)Bind("* where animal:fertility.a = 56").Source.Where;
                Check("GeneConfig",
                    genePath.Path.Steps.Last().Kind == FieldKind.GeneNumber &&
                    allelePath.Path.Steps.Last().Kind == FieldKind.GeneNumber,
                    "configured default and allele gene_number fields");
                Check("GeneCompare",
                    Match("animal:fertility = 56")(qualifiedFish) &&
                    Match("animal:fertility = \"A\"")(qualifiedFish) &&
                    Match("animal:fertility = \"a\"")(qualifiedFish) &&
                    Match("animal:fertility >= \"A\"")(qualifiedFish) &&
                    !Match("animal:fertility > \"A\"")(qualifiedFish) &&
                    !Match("animal:fertility != \"D\"")(qualifiedFish) &&
                    !Match("animal:fertility != \"56\"")(qualifiedFish) &&
                    Match("animal:fertility.a > \"A\"")(qualifiedFish) &&
                    !Match("animal:fertility >= 120%")(qualifiedFish) &&
                    Match("animal:fertility <= 120%")(qualifiedFish),
                    "numeric, rank and percentage comparison");
                Float("ANIMAL_FERTILITY_TAG", 60);
                Check("GenePercent", Match("animal:fertility >= 120%")(qualifiedFish) &&
                    Match("animal:fertility = 60%")(qualifiedFish) == false,
                    "base percentage threshold");
                Float("ANIMAL_HUNGER_RATE_TAG", 45);
                Check("GeneDirection", Match("animal:hunger_rate >= \"A\"")(qualifiedFish) &&
                    !Match("animal:hunger_rate <= \"A\"")(qualifiedFish),
                    "lower raw value is a better rank");
                Float("ANIMAL_HUNGER_RATE_TAG", 60);
                Check("GenePercentDirection", !Match("animal:hunger_rate <= 90%")(qualifiedFish) &&
                    Match("animal:hunger_rate <= 100%")(qualifiedFish),
                    "percentage never reverses for lower-is-better");
                dict.Remove("ANIMAL_SPECIES_TAG");
                Check("GeneMissingRule", Match("animal:fertility = 60")(qualifiedFish) &&
                    !Match("animal:fertility = \"A\"")(qualifiedFish) &&
                    !Match("animal:fertility >= 120%")(qualifiedFish),
                    "raw number survives missing game rule");
                Str("ANIMAL_SPECIES_TAG", "ANIMAL_RAT");
                Int("ANIMAL_AGE_TAG", 31);
                Int("FISH_AGE_TAG", 17);
                Check("Items10", Match("age = 31")(qualifiedFish) && !Match("age = 17")(qualifiedFish)
                    && Match("fish:age = 17")(qualifiedFish), "first applicable group");
                dict.Remove("ANIMAL_AGE_TAG");
                Check("Items11", !Match("age != 0")(qualifiedFish), "missing first value never falls through");
                Flag("PRINTER_CHIP_TAG");
                Flag("PROGRESS_ITEM_USE_ADDITIONAL_ITEMS");
                Int("REQUIRED_ITEM_TYPE_COUNT_TAG", 2);
                Str("REQUIRED_ITEM_ID_0", "metal_ingot");
                Str("REQUIRED_ITEM_ID_1", "metal_ingot");
                Int("REQUIRED_ITEM_COUNT_0", 2);
                Int("REQUIRED_ITEM_COUNT_1", 3);
                dict.Remove("REQUIRED_ITEM_IN_USES_0");
                dict.Remove("REQUIRED_ITEM_IN_USES_1");
                var units = Match("recipe:ingredients.metal_ingot.in_uses = false");
                Check("Items12", Match("recipe:ingredients.metal_ingot = 5")(qualifiedFish)
                    && units(qualifiedFish), "sum same unit");
                Int("REQUIRED_ITEM_COUNT_0", int.MaxValue);
                Check("Items13", has(qualifiedFish) && !metal(qualifiedFish) && units(qualifiedFish), "count overflow");
                Flag("REQUIRED_ITEM_IN_USES_1");
                Check("Items14", has(qualifiedFish) && !metal(qualifiedFish) && !units(qualifiedFish), "mixed units");
                var mixed = Menu.ScriptMenuWindow.DomainOptions(qualifiedFish, registry, lang, true)
                    .Where(o => o.StartsWith("recipe:ingredients")).ToArray();
                Check("Items22", mixed.Length == 1 && mixed[0].Contains(" has ") && Match(mixed[0])(qualifiedFish), "mixed menu");
                Flag("power_source_item");
                Int("power_source_item_energy", 40);
                Int("power_source_item_max_energy", 0);
                Check("Items15", Match("power:energy = 40")(qualifiedFish)
                    && !Match("power:energy != 50%")(qualifiedFish), "zero total");
                Flag("WEAPON_MOD_TAG");
                Flag("MOD_RAIL_TAG");
                Flag("MOD_MAGAZINE_TAG");
                Flag("MOD_SUPPRESSOR_TAG");
                Check("Items16", Match("gunmod:slot has all (导轨, 弹匣)")(qualifiedFish)
                    && !Match("gunmod:slot has MOD_SUPPRESSOR_TAG")(qualifiedFish), "allowlisted slots");
                Flag("MODULE_TAG");
                Str("MODULE_EFFECT1_TAG", "MODULE_EFFECT_PREMIUM");
                Str("MODULE_EFFECT2_TAG", "MODULE_EFFECT_PREMIUM");
                var target = QueryTarget.ForItem(qualifiedFish, 0);
                Check("Items17", registry.TryGet(target, "module:effects", out var effects)
                    && ((IReadOnlyCollection<string>)effects.Receiver).Count == 1, "deduplicate slots");
                Str("ANIMAL_SPECIES_TAG", "ANIMAL_RAT");
                Str("FISH_SPECIES_TAG", "FISH_GUTTER_TILAPIA");
                Str("PLANT_ID_STRING", "fillerweed_seed");
                Str("HARVEST_ITEM_ID", "fillerweed");
                Str("PLANT_TASTE_DISPLAY_STRING", "unappetizing");
                Str("manufacturer", "republic_navy");
                var translated = Menu.ScriptMenuWindow.DomainOptions(qualifiedFish, registry, lang, false).ToList();
                var wanted = new[] { "plant:口味=\"难以下咽\"", "plant:作物编号=\"填料草种子\"",
                    "plant:收获物编号=\"填料草\"", "fish:鱼种=\"阴沟罗非鱼\"", "animal:物种=\"老鼠\"",
                    "item:制造商=\"共和国海军\"" };
                var missing = wanted.Where(o => !translated.Contains(o) || !Match(o)(qualifiedFish)).ToArray();
                Check("Items24", missing.Length == 0, "missing or unmatched: " + string.Join(", ", missing));
            }
            finally
            {
                dict.Clear();
                foreach (var pair in snapshot) dict.Add(pair.Key, pair.Value);
            }

            var guns = items.Where(i => i.IsTag("ADV_GUN_TAG")).ToList();
            Check("GunValues", guns.Count > 0 && guns.All(i =>
                Match("gun:accuracy = " + i.ReadTagInt("GUN_CURRENT_ACCURACY_TAG"))(i) &&
                Match("gun:accuracy.base = " + i.ReadTagInt("GUN_ACCURACY_TAG"))(i)), "base and current gun slots");
            var sortedGuns = guns.ToList();
            new BlockExecutor.Compiler(registry).Sort(null, sortedGuns, Bind("max by gun:accuracy *").Source.Options.Sort, null);
            Check("CompositeSort", guns.Count > 1 && sortedGuns.SequenceEqual(guns.OrderByDescending(i =>
                i.ReadTagInt("GUN_CURRENT_ACCURACY_TAG"))), "default gun sort");
            var berries = items.Where(i => i.IsTag("BERRY_TAG")).ToList();
            var berry = Match("berry:condition >= 0");
            Check("BerryValues", berries.Any(berry) && items.Where(i => i.IsTag("SEED_ITEM_TAG")).All(i => !berry(i)),
                "berry excludes seeds");
            var dead = Match("animal:dead = true");
            var pregnant = Match("animal:statuses has pregnant");
            Check("AnimalValues", items.All(i => dead(i) == (i.IsTag("ANIMAL_ITEM_TAG") && i.IsTag("ANIMAL_IS_DEAD_TAG"))
                && pregnant(i) == (i.IsTag("ANIMAL_ITEM_TAG") && i.IsTag("ANIMAL_PREGNANT_TAG"))), "independent flags");
            var english = binder.Compile("-- lang: en\non test do take max by fish:weight * where " +
                "fish:stage = Adult or animal:statuses has pregnant end", "english");
            Check("Items18", english.Success, "English provider and catalog binding");

            var isolated = new FieldRegistryFactory.Snapshot();
            isolated.Files.Add("index", "{'providers':['one','two']}");
            isolated.Files.Add("providers/one", "[{'id':'sample','fields':{'ok':{'kind':'int','tag':'A'}}}]");
            isolated.Files.Add("providers/two", "[{'id':'fish','fields':{'weight':{'kind':'int','tag':'B'}}}]");
            string failure = null;
            var fallback = FieldRegistryFactory.Build(isolated, error => failure = error.Message);
            Check("Items19", isolated.Rejected && failure != null && failure.Contains("two[0]") &&
                !fallback.Has(FieldKind.Item, "sample:ok") && fallback.Has(FieldKind.Item, "item:value"),
                "reject entire conflicting pack");

            bool duplicateType = false;
            try
            {
                JsonProviderFactory.Load(new FieldRegistry(), name => name == "index"
                    ? "{'types':['first','second'],'providers':['one']}"
                    : "[{'id':'shared','members':{'n':{'kind':'int'}}}]");
            }
            catch (ArgumentException e) { duplicateType = e.Message.Contains("types/second[0]"); }
            Check("DuplicateType", duplicateType, "duplicate id across type files");

            int invalid = 0;
            foreach (var field in new[] {
                "{'kind':'set','source':'values','tags':{}}",
                "{'kind':'set','source':'enabled','tags':['a']}",
                "{'kind':'int','tag':'a','tag':'b'}",
                "{'kind':'bool','tag':'a','unexpected':true}",
                "{'kind':'int','tag':'a','valueCatalog':'x/y'}",
                "{'kind':'percent','amount':{'kind':'string','tag':'a'}}",
                "{'kind':'gene_number','tag':'a'}",
                "{'kind':'gene_number','tag':'a','args':{'gene':'G','extra':'X'}}",
                "{'kind':'gene_number','tag':'a','args':{'gene':'{G}'}}",
                "{'kind':'unknown','tag':'a'}" })
            {
                var probe = new FieldRegistry();
                probe.RegisterKind(new ItemFieldProvider());
                try
                {
                    JsonProviderFactory.Load(probe, name => name == "index" ? "{'providers':['example']}" :
                        "[{'id':'example','fields':{'bad':" + field + "}}]");
                }
                catch (ArgumentException) { invalid++; }
            }
            Check("InvalidFields", invalid == 10, "rejected " + invalid + " invalid fields");
            foreach (string bad in new[] { "[]", "{'providers':['../file']}", "{'providers':['fish','Fish']}",
                "{'types':['../bad'],'providers':['fish']}", "{'types':['a','A'],'providers':['fish']}" })
            {
                bool rejected = false;
                try { JsonProviderFactory.Load(new FieldRegistry(), name => name == "index" ? bad : throw new Exception("unsafe read: " + name)); }
                catch (ArgumentException) { rejected = true; }
                Check("Invalid" + bad, rejected, "invalid index");
            }
        }
    }
}
#endif
