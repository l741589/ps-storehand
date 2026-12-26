using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Storehand.Core.Lang;
using Storehand.Scripts;

internal static class Program
{
    private static int passed;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    private static void Reject(Action action, string reason)
    {
        try { action(); }
        catch (ArgumentException e) when (e.Message.Contains(reason)) { Check(true, reason); return; }
        throw new Exception("Expected rejection: " + reason);
    }

    private static void Main(string[] args)
    {
        if (args.Length != 0)
        {
            if (args.Length != 3 || args[0] != "--migrate-aliases") throw new ArgumentException("Expected --migrate-aliases INPUT OUTPUT");
            AliasMigration.Export(args[1], args[2]);
            return;
        }
        var inputs = new Dictionary<string, string> {
            ["aliases.properties"] = "root.inv=行囊", ["aliases.en.extra.properties"] = "root.inv=bagTest"
        };
        var migrated = AliasMigration.Convert(inputs);
        Check(migrated.SequenceEqual(AliasMigration.Convert(inputs)) &&
            migrated["script/root.zh.alias.properties"].Contains("行囊") &&
            migrated["script/root.en.alias.properties"].Contains("bagTest"), "deterministic user alias migration");
        inputs["aliases.en.properties"] = "root.back=bagTest";
        Reject(() => AliasMigration.Convert(inputs), "alias");
        const string root = "mod/config/i18n/";
        string Read(string file) => File.ReadAllText(root + file);
        var listed = JObject.Parse(Read("index.json"))["files"].Values<string>().ToArray();
        var disk = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(root, x).Replace('\\', '/')).Where(x => x != "index.json");
        Check(disk.OrderBy(x => x).SequenceEqual(listed.OrderBy(x => x)), "complete manifest: " + listed.Length);
        var resources = new CatalogResources(Read, null);
        var registered = new Dictionary<string, IEnumerable<string>>();
        resources.RegisterEnums(registered.Add, source =>
            source == "plantTraits" ? new[] { "edible", "runtime_only" } : null);
        Check(registered["enums/plant/trait"].SequenceEqual(
            new[] { "edible", "runtime_only" }), "runtime IDs own plant traits independently of translations");
        foreach (var (domain, count) in new[] {
            ("enums/animal/species", 1), ("enums/fish/species", 6), ("items/manufacturer", 25),
            ("enums/animal/status", 3), ("enums/animal/sex", 2), ("enums/fish/stage", 6),
            ("enums/gunmod/slot", 6), ("enums/module/effect", 10) })
        {
            var ids = registered[domain].ToArray();
            Check(ids.Length == count && ids.SequenceEqual(ids.OrderBy(x => x, StringComparer.Ordinal))
                && !resources.Require(domain).Paths.ContainsKey("keys.json"), "key map owns " + domain);
        }
        var custom = new Dictionary<string, string> {
            ["index.json"] = "{version:1,languages:['zh'],files:['enums/demo.health.keys.properties','providers/demo.fields.zh.properties']}",
            ["enums/demo.health.keys.properties"] = "healthy=Mechanic:healthy\nsick=-",
            ["providers/demo.fields.zh.properties"] = "health=健康"
        };
        var added = new Dictionary<string, IEnumerable<string>>();
        new CatalogResources(p => custom[p], null).RegisterEnums(added.Add, null);
        Check(added.Count == 1 && added["enums/demo/health"].SequenceEqual(new[] { "healthy", "sick" }),
            "new enum registers from manifest without registering field labels");
        custom["index.json"] = "{version:1,languages:['zh'],files:['enums/demo.health.keys.properties'],enumDomains:['enums/demo/health']}";
        Reject(() => new CatalogResources(p => custom[p], null), "duplicate enum domain");
        custom["index.json"] = custom["index.json"].Replace("enums/demo/health", "missing");
        Reject(() => new CatalogResources(p => custom[p], null), "Missing catalog");
        void Dynamic(string rule, params string[] ids) => new CatalogResources(p => p == "index.json"
            ? "{version:1,languages:['zh'],files:['enums/demo.keys.json']}" : rule, null)
            .RegisterEnums((_, values) => { }, name => name == "runtime" ? ids : null);
        Reject(() => Dynamic("{idsFrom:'missing'}"), "unknown or unavailable");
        Reject(() => Dynamic("{idsFrom:'runtime',ids:['x']}"), "invalid idsFrom");
        Reject(() => Dynamic("{idsFrom:'runtime'}", "x", "x"), "duplicate enum IDs");
        Reject(() => Dynamic("{idsFrom:'runtime'}", " "), "invalid or duplicate");
        Reject(() => Dynamic("{ids:[1]}"), "Invalid IDs");
        CatalogResources EnumMap(string keys, string labels) => new CatalogResources(p =>
            p == "index.json" ? "{version:1,languages:['zh'],files:['a.keys.properties','a.zh.properties']}" :
            p == "a.keys.properties" ? keys : labels, null);
        Check(EnumMap("B=-\nA=Item:name", "A=名称").KeyIds("a").SequenceEqual(new[] { "A", "B" }),
            "untranslated enum ID survives without a label");
        Reject(() => EnumMap("A=-", "B=误写").KeyIds("a"), "undeclared ID B");
        Reject(() => EnumMap("", "A=名称").KeyIds("a"), "missing or empty keys.properties");
        Check(new[] { "pt-BR", "PT_br", "ptBR" }.All(code => resources.Locale(code) == "ptBR")
            && resources.Locale("zh-CN") == "zh", "regional and canonical locales");
        CatalogResources Parse(string extra) => new CatalogResources(_ =>
            "{version:1,languages:['zh'],files:[]," + extra + "}", null);
        Reject(() => Parse("localeMap:{cn:'xx'}"), "localeMap");
        Reject(() => Parse("localeMap:[]"), "localeMap");
        Reject(() => Parse("displayFallback:['xx']"), "displayFallback");
        Reject(() => Parse("displayFallback:['zh','zh']"), "displayFallback");
        Reject(() => new CatalogResources(_ => "{version:1,languages:['zh']}", null), "files");
        var business = new Dictionary<string, IEnumerable<string>>
        {
            ["script/root"] = RootNames.CatalogIds, ["script/event"] = EventTable.CatalogIds
        };
        var table = new Dictionary<string, string> { ["type_TOOL"] = "工具", ["type_CONTRABAND"] = "违禁",
            ["item_rat_name"] = "老鼠", ["husbandry_sex_male"] = "雄性", ["alt"] = "公" };
        foreach (var catalog in registered) business.Add(catalog.Key, catalog.Value);
        var zh = resources.Load("zh", _ => table, business);
        Check(zh["enums/gunmod/slot"].Display["special"] == "特殊槽位" &&
            resources.Load("en", _ => table, business)["enums/gunmod/slot"].Display["special"] == null,
            "special slot keeps Chinese override and untranslated ID");
        var legacy = JObject.Parse(File.ReadAllText("tests/Storehand.Game.Tests/Legacy/catalog-750e1b0.json"));
        var inventory = File.ReadLines("docs/I18N_INVENTORY.md").Where(l =>
            l.StartsWith("| `i18n/") || l.StartsWith("| `aliases/")).Select(l => l.Split('`'))
            .ToDictionary(p => p[1], p => p[3]);
        Check(inventory.Count == 60 && legacy.Properties().All(p => inventory.ContainsKey(p.Name))
            && legacy.Count == inventory.Count, "all baseline inputs inventoried");
        foreach (var entry in legacy.Properties())
        {
            string file = entry.Name;
            string target = inventory[file];
            var old = TranslationIndex.Properties(file, (string)entry.Value, null);
            if (file == "aliases/aliases.properties")
            {
                var aliases = AliasConfig.ParseEntries(new[] { (string)entry.Value });
                Check(aliases.All(a => zh["script/" + a.Namespace].Aliases.Any(p =>
                    p.Key == a.Canonical && p.Value == a.Alias)), "legacy root and event aliases");
                continue;
            }
            if (file == "i18n/item.tag.exclude.properties")
            {
                var excluded = JObject.Parse(Read("items/tag.keys.json"))["sources"][0]["exclude"].Values<string>();
                Check(old.Keys.All(excluded.Contains), "tag exclusions migrated");
                continue;
            }
            if (file == "i18n/item.waterId.properties") target = "../data/waterId.properties";
            foreach (var pair in old)
            {
                var id = pair.Key;
                if (file == "i18n/item.condition.keys.properties")
                {
                    var parts = id.Split('.');
                    target = "items/condition/" + parts[0] + ".keys.properties";
                    id = parts[1];
                }
                var current = TranslationIndex.Properties(target, Read(target), null);
                // The gene update deliberately renamed these three labels after the migration snapshot.
                string expected = pair.Value;
                if (file == "i18n/animal.fields.zh.properties")
                {
                    if (id == "pregnancy_progress") expected = "怀孕期";
                    if (id == "gestation_period") expected = "怀孕期长度";
                    if (id == "fertility") expected = "繁殖力";
                }
                if (!current.TryGetValue(id, out string value) ||
                    (value != expected && value != "Mechanic:" + expected))
                    throw new Exception(file + " / " + id + " -> " + target + " / " + value);
            }
        }
        Check(true, "baseline IDs and values preserved");
        Check(zh["items/name"].Display["rat"] == "老鼠", "game table");
        Check(zh["items/tag"].Display["TOOL"] == "工具" && !zh["items/tag"].Display.ContainsKey("CONTRABAND"), "import exclusions");
        Check(zh["script/root"].Aliases.Any(a => a.Key == "inv" && a.Value == "仓库"), "root alias");
        Check(zh["items/condition/CATEGORY_FREE"].Display.ContainsKey("freeFree"), "condition split");
        Check(zh["enums/animal/sex"].Display["MALE"] == "雄性", "explicit key");
        foreach (var code in resources.Languages)
        {
            var map = resources.Load(code, _ => table, business);
            foreach (var d in map.Values.Where(d => d.DisplayOnly))
                foreach (var template in d.Display.Values.Where(x => x != null))
                    string.Format(template, new object[16]);
        }
        Check(true, "all declared locales and templates");
        foreach (var code in new[] { "en", "zh" })
            Check(resources.Load(code, _ => table, business)["messages/compile"].Display.All(p =>
                MessageCatalog.Format(p.Key, null, code, null) == p.Value), "embedded template parity " + code);
        foreach (var path in Directory.GetFiles("mod/config/providers", "*.json"))
            foreach (var field in JArray.Parse(File.ReadAllText(path)).SelectTokens("$..valueCatalog"))
                resources.Require((string)field);
        Check(true, "all provider value references");
        var animalFields = JArray.Parse(File.ReadAllText("mod/config/providers/animal.json"))
            .SelectMany(group => ((JObject)group["fields"]).Properties()).ToArray();
        var geneFields = animalFields.Where(field => (string)field.Value["kind"] == "gene").ToArray();
        Check(geneFields.Length == 7 && geneFields.All(field =>
                field.Value["args"]?["gene"] != null && field.Value["args"]["tag"] == null),
            "animal gene fields use the gene argument");
        var geneMembers = (JObject)JArray.Parse(File.ReadAllText("mod/config/types/animal.json"))[0]["members"];
        Check(geneMembers.Count == 5 && geneMembers.Properties().All(member =>
                (string)member.Value["kind"] == "gene_number" &&
                (string)member.Value["args"]?["gene"] == "{gene}"),
            "gene_number members receive the gene argument");
        Check(new CatalogRef("storehand", "/other/items/name").Id == "other/items/name", "absolute reference");
        var manifest = new ResourceManifest(new[] { "zh" });
        manifest.Register("storehand", "mixed.ZH.alias.properties", out var suffix);
        Check(suffix == "zh.alias.properties", "canonical locale suffix");
        Reject(() => manifest.Register("storehand", "mixed.zh.alias.properties", out _), "Duplicate");
        foreach (var file in new[] { "a/b.zh.properties", "a.b.keys.properties", "a/b/zh.alias.properties",
            "a.b.keys.alias.properties", "a.b.keys.json" })
            Check(manifest.Register("storehand", file, out _).Id == "storehand/a/b", file);
        Reject(() => manifest.Register("storehand", "a.b.zh.properties", out _), "Duplicate");
        Reject(() => manifest.Register("storehand", "a/b/zh.properties", out _), "Duplicate");
        Reject(() => manifest.Register("storehand", "a.b.zh.keys.properties", out _), "Ambiguous");
        Reject(() => manifest.Register("storehand", "a.b.zh.alias.extra.properties", out _), "Unknown source");
        Reject(() => manifest.Register("storehand", "../b.zh.properties", out _), "Invalid directory");
        var paths = new[] { "a.b.zh.properties", "a/b.zh.properties", "a/b/zh.properties" };
        foreach (var first in paths)
        {
            foreach (var second in paths.Where(p => p != first))
            {
                var unique = new ResourceManifest(new[] { "zh" });
                Check(unique.Register("storehand", first, out _).Id == "storehand/a/b" &&
                    unique.Register("other", first, out _).Id == "other/a/b", "owner isolation " + first);
                Reject(() => unique.Register("storehand", second, out _), first + " / " + second);
            }
        }
        var fixture = new Dictionary<string, string> {
            ["index.json"] = "{version:1,languages:['zh'],files:['a.keys.properties','a.zh.properties','a.keys.alias.properties','a.zh.alias.properties','a.keys.json']}",
            ["a.keys.properties"] = "M=Mechanic:husbandry_sex_male",
            ["a.zh.properties"] = "M=男\nF=女",
            ["a.keys.alias.properties"] = "M=Mechanic:alt",
            ["a.zh.alias.properties"] = @"M=雄,男\,性",
            ["a.keys.json"] = "{}"
        };
        CatalogResources.Labels Load() => new CatalogResources(p => fixture[p], null).Load("zh", _ => table, business)["a"];
        var labels = Load();
        Check(labels.Display["M"] == "男" && labels.Aliases.Select(p => p.Value).OrderBy(x => x)
            .SequenceEqual(new[] { "雄", "男,性", "公" }.OrderBy(x => x)), "direct override and both aliases");
        fixture["a.zh.alias.properties"] = "F=公";
        Reject(() => Load(), "conflicting alias");
        fixture["a.zh.alias.properties"] = "M=雄";
        fixture["a.zh.properties"] = "F=女";
        Check(Load().Display["M"] == "雄性", "removing direct override restores game key");
        fixture["a.keys.properties"] = "M=Mechanic:absent";
        Check(Load().Display["M"] == null, "missing key never becomes a label");
        fixture["a.keys.properties"] = "M=-";
        Check(Load().Display["M"] == null, "explicit stop");
        fixture["a.zh.properties"] = "F=女\nF=女";
        Reject(() => Load(), "a.zh.properties:2");
        fixture["a.zh.properties"] = "F=女";
        fixture["a.keys.json"] = "{sources:[{type:'catalog',domain:'a'}]}";
        Reject(() => Load(), "cycle");
        var a = new LocaleNames("zh", null);
        var b = new LocaleNames("en", null);
        a.Index("x").Add("k", "同名");
        a.Index("x").Add("j", "同名");
        a.Index("x").AddAlias("k", "alt");
        b.Index("x").Add("m", "alt");
        var view = new ScriptLanguage(new[] { a, b }).Bind("x");
        Check(view.Resolve("alt") == "m" && view.TryResolve("j", out var resolvedId) && resolvedId == "j", "official before alias and ID hit");
        Check(view.ResolveAll("同名").Count == 2 && view.DisplayForScript("k") == "k", "ambiguity and round trip");
        b.Index("x").Add("同名", "other");
        Check(view.Resolve("同名") == "同名" && view.ResolveAll("同名").Count == 1, "ID before any locale's labels");
        Console.WriteLine(passed + " checks passed.");
    }
}
