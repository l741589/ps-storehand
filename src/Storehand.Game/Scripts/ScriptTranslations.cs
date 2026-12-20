using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Game;
using Storehand.Providers;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Storehand.Scripts
{
    // One cache per load/check. Compiled blocks retain only their ordered locale indexes.
    internal sealed class ScriptTranslations
    {
        private readonly FieldRegistry registry;
        private readonly Dictionary<string, LocaleNames> cache = new Dictionary<string, LocaleNames>();
        private static readonly string[] TagIds = { "STOLEN_TAG", "CONTRABAND_ITEM_TAG", "IS_OWNED_TAG",
            "BROKEN_MACHINE_TAG", "CONTAINER_TAG", "LIQUID_CONTAINER_TAG" };
        private static readonly HashSet<string> SharedTags = new HashSet<string>((
            "ACCESS_CARD ALCOHOL AMMUNITION BASIC_MATERIAL BREVAGE CHEMICAL_SUPPLIES DOCUMENT ENERGY_CELL " +
            "EVAPORATOR_MODULE FARMING_SUPPLIES FILTER FIREARM FOOD GUN_MOD HOUSEHOLD_GOOD HYDROPONIC_MODULE " +
            "JUNK LOWTECH LUXURY_ITEM MACHINE MAKESHIFT MATERIAL MEDICAL MEDICAL_TOOL MELEE_WEAPON MIDLINE " +
            "MODDABLE MODIFIED_SEED MODULE MUNITION NARCOTIC NODE POISON PRINTER_MODULE PROCESSED_FOOD " +
            "RESTRICTED_1 RESTRICTED_2 SEED STORAGE SUBSTANCE TOOL TREAT WATER WATER_PURIFICATION_SUPPLY WEAPON").Split(' '));

        internal ScriptTranslations(FieldRegistry registry) { this.registry = registry; }

        internal static string Code(Locale locale)
        {
            string code = locale?.Identifier.Code ?? "en";
            if (code.Equals("pt-BR", StringComparison.OrdinalIgnoreCase)) return "ptBR";
            return code.Split('-', '_')[0].ToLowerInvariant();
        }

        internal ScriptLanguage For(ScriptFile file)
        {
            var ordered = new List<LocaleNames>();
            var current = ModHelper.GetCurrentLocale();
            if (!file.LanguageDeclared)
                file.Diagnostics.Add(Diagnostic.Warning(file.Path, 1, 1, "compile.default_language", Code(current)));
            foreach (var code in file.LanguageDeclared ? file.Languages : new List<string> { Code(current) })
            {
                if (!cache.TryGetValue(code, out var names))
                {
                    Locale locale = Code(current) == code ? current : LocalizationSettings.AvailableLocales.Locales
                        .FirstOrDefault(l => Code(l) == code);
                    cache.Add(code, names = Load(code, locale));
                }
                ordered.Add(names);
            }
            return new ScriptLanguage(ordered);
        }

        private static string Read(string path) =>
            ModHelper.ModFileExists("storehand", path) ? ModHelper.ReadModFileText("storehand", path) : null;

        private static Dictionary<string, string> Properties(string name)
        {
            string path = "config/i18n/" + name + ".properties";
            return TranslationIndex.Properties("storehand/" + path, Read(path), s => ShLog.Warn(s));
        }

        internal static Dictionary<string, string> MergeLabels(Dictionary<string, string> labels,
            Dictionary<string, string> keys, Func<string, string> lookup)
        {
            foreach (var pair in keys)
                if (!labels.ContainsKey(pair.Key)) labels.Add(pair.Key, lookup(pair.Value));
            return labels;
        }

        private LocaleNames Load(string code, Locale locale)
        {
            var names = new LocaleNames(code, s => ShLog.Warn(s));
            var tables = new Dictionary<string, StringTable>();
            StringTable Table(string name)
            {
                if (locale == null) return null;
                if (!tables.TryGetValue(name, out var table))
                {
                    table = LocalizationSettings.StringDatabase.GetTable(name, locale);
                    if (table != null && !table.LocaleIdentifier.Equals(locale.Identifier)) table = null;
                    tables.Add(name, table);
                }
                return table;
            }
            string Text(string table, string key) => Table(table)?.GetEntry(key)?.LocalizedValue;
            // Direct translations override the game's Mechanic keys for this locale.
            Dictionary<string, string> Labels(string resource, Dictionary<string, string> keys = null) =>
                MergeLabels(Properties(resource + "." + code), keys ?? Properties(resource + ".keys"),
                    key => Text("Mechanic", key));

            foreach (var provider in registry.Providers)
            {
                var labels = Labels(provider.ProviderId + ".fields");
                foreach (var d in provider.Fields)
                {
                    if (!labels.TryGetValue(d.Key, out var label) && d.LabelKey != null)
                        label = Text(d.LabelTable, d.LabelKey);
                    if (!d.Translate) label = null;
                    names.Index("field/" + provider.Scope).Add(d.Key, label);
                    names.Index("field/" + provider.Scope + "/" + provider.ProviderId).Add(d.Key, label);
                }
            }
            foreach (var pair in registry.Catalogs)
            {
                var labels = Labels(pair.Key.Replace('/', '.'));
                foreach (var id in pair.Value)
                {
                    labels.TryGetValue(id, out var label);
                    names.Index(pair.Key).Add(id, label);
                }
            }
            var tags = names.Index("item/tag");
            var tagLabels = Labels("item.tag");
            foreach (var id in TagIds)
            {
                tagLabels.TryGetValue(id, out var label);
                tags.Add(id, label);
            }
            var typeLabels = Labels("item.type");
            var mechanic = Table("Mechanic");
            if (mechanic != null)
                foreach (var entry in mechanic.Values.OrderBy(e => e.Key, StringComparer.Ordinal))
                {
                    if (entry.Key == null || !entry.Key.StartsWith("type_", StringComparison.Ordinal)) continue;
                    string id = entry.Key.Substring(5).ToUpperInvariant();
                    if (id == "ALL_TYPE" || id == "ALL_TYPE_EXCEPT_CONTRABAND") continue;
                    names.Index("item/type").Add(id, typeLabels.TryGetValue(id, out var type) ? type : entry.LocalizedValue);
                    if (SharedTags.Contains(id)) tags.Add(id, tagLabels.TryGetValue(id, out var tag) ? tag : entry.LocalizedValue);
                }
            names.Index("pane").Add("chill", Text("Mechanic", "mech_fridge_label_chill"));
            names.Index("pane").Add("freeze", Text("Mechanic", "mech_fridge_label_freeze"));
            names.Index("pane").Add("power", Text("Mechanic", "mech_vending_label_power"));
            var items = Table("Item");
            if (items != null)
                foreach (var entry in items.Values.OrderBy(e => e.Key, StringComparer.Ordinal))
                {
                    string key = entry.Key;
                    if (key != null && key.Length > 10 && key.StartsWith("item_", StringComparison.Ordinal)
                        && key.EndsWith("_name", StringComparison.Ordinal))
                        names.Index("item").Add(key.Substring(5, key.Length - 10), entry.LocalizedValue);
                }
            foreach (var pair in Labels("item.featureCategory"))
                names.Index("featureCategory").Add(pair.Key, pair.Value);
            var conditionKeys = Properties("item.condition.keys");
            foreach (var pair in Labels("item.condition", conditionKeys))
            {
                int split = pair.Key.IndexOf('.');
                if (split < 1) continue;
                string category = pair.Key.Substring(0, split);
                string id = pair.Key.Substring(split + 1);
                names.Index("condition/" + category).Add(id, pair.Value);
                // Water grades use the current locale's display string as their native ID.
                if (category == "CATEGORY_WATER_PURITY" && conditionKeys.TryGetValue(pair.Key, out var nativeKey))
                    names.Index("waterId").Add(id, LocHelper.GetLocalizedMechanic(nativeKey));
            }
            var featureKeys = Labels("item.feature");
            foreach (var pair in featureKeys.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                // Several locales give buying and selling the same bargaining display name.
                // Keep both IDs available, exposing the localized input only once.
                string label = pair.Value;
                if ((pair.Key == "bargainBuyingDiscount" && label == Text("Mechanic", "item_feature_bargain_discount")) ||
                    (pair.Key == "bargainBuyingMarkup" && label == Text("Mechanic", "item_feature_bargain_markup")))
                    label = null;
                names.Index("item/feature").Add(pair.Key, label);
            }
            var levels = Labels("item.contrabandLevel");
            for (int i = 1; i <= 4; i++)
            {
                var id = i.ToString();
                levels.TryGetValue(id, out var label);
                names.Index("item/contrabandLevel").Add(id, label);
            }
            var locations = names.Index("location");
            locations.Add("dr_jackson", Text("ClientName", "name_dr._jackson"));
            locations.Add("commissary", Text("UI", "commissary_title"));
            locations.Add("dumping_ground", Text("UI", "ui_transit_dumping_ground"));
            Labels("event.fields").TryGetValue("location", out var location);
            names.Index("eventField").Add("location", location);
            LoadAliases(names, code);
            return names;
        }

        private static void LoadAliases(LocaleNames names, string code)
        {
            const string path = "config/aliases/aliases";
            var files = new List<string>();
            // The bundled base file predates locale-specific files and contains Chinese names.
            if (code == "zh") files.Add(Read(path + ".properties"));
            files.Add(Read(path + "." + code + ".properties"));
            files.Add(Read(path + "." + code + ".extra.properties"));
            foreach (var entry in AliasConfig.ParseEntries(files))
                names.Index("alias/" + entry.Namespace).AddAlias(entry.Canonical, entry.Alias);
        }
    }
}
