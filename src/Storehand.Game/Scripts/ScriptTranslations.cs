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
        internal ScriptTranslations(FieldRegistry registry) { this.registry = registry; }

        // Test the real Unity tables without mutating the game-wide Addressables state.
#if STOREHAND_DEV_BUILD
        internal static Locale TestLocale;
        private static Locale CurrentLocale => TestLocale ?? ModHelper.GetCurrentLocale();
#else
        private static Locale CurrentLocale => ModHelper.GetCurrentLocale();
#endif
        internal static string Code(Locale locale)
        {
            string code = locale?.Identifier.Code ?? "en";
            return Resources.Locale(code);
        }

        internal ScriptLanguage For(ScriptFile file)
        {
            var ordered = new List<LocaleNames>();
            var current = CurrentLocale;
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

        private static CatalogResources resources;
        internal static Dictionary<string, string> EnglishItems()
        {
            var locale = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => Code(l) == "en");
            return Resources.Load("en", Tables(locale), Builtins(), path => path == "items/name")["items/name"].Display;
        }
        internal static CatalogResources Resources => resources ??= new CatalogResources(
            file => Read("config/i18n/" + file), message => ShLog.Warn(message));
        private static Dictionary<string, string> water;
        internal static Dictionary<string, string> WaterIds => water ??= TranslationIndex.Properties(
            "waterId", Read("config/data/waterId.properties"), s => throw new ArgumentException(s));

        private static Dictionary<string, IEnumerable<string>> Builtins() =>
            new Dictionary<string, IEnumerable<string>> {
                { "script/root", RootNames.CatalogIds }, { "script/event", EventTable.CatalogIds }
            };

        private static Func<string, IDictionary<string, string>> Tables(Locale locale)
        {
            var cache = new Dictionary<string, IDictionary<string, string>>();
            return name =>
            {
                if (cache.TryGetValue(name, out var found)) return found;
                var values = new Dictionary<string, string>();
                var table = locale == null ? null : LocalizationSettings.StringDatabase.GetTable(name, locale);
                if (table != null && table.LocaleIdentifier.Equals(locale.Identifier))
                    foreach (var entry in table.Values)
                        if (entry.Key != null) values[entry.Key] = entry.LocalizedValue;
                return cache[name] = values;
            };
        }

        private static readonly Dictionary<string, Dictionary<string, CatalogResources.Labels>> globals =
            new Dictionary<string, Dictionary<string, CatalogResources.Labels>>();

        private static bool Global(string path) => path.StartsWith("ui/", StringComparison.Ordinal) ||
            path.StartsWith("messages/", StringComparison.Ordinal) || path == "script/root" || path == "script/event";

        private static Dictionary<string, CatalogResources.Labels> GlobalLabels(string code)
        {
            if (!globals.TryGetValue(code, out var result))
            {
                var locale = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => Code(l) == code);
                globals[code] = result = Resources.Load(code, Tables(locale), Builtins(), Global);
            }
            return result;
        }

        internal static string Text(string domain, string id)
        {
            var code = Code(CurrentLocale);
            foreach (var lang in new[] { code }.Concat(Resources.Fallback))
                if (GlobalLabels(lang).TryGetValue(domain, out var labels) &&
                    labels.Display.TryGetValue(id, out var text) && text != null) return text;
            return id;
        }

        internal static void ReloadGlobals()
        {
            resources = null;
            globals.Clear();
            Storehand.Select.AliasIndex.Invalidate();
            water = null;
            AliasConfig.Apply(Array.Empty<AliasEntry>(), null);
            var primary = Code(CurrentLocale);
            var entries = new List<AliasEntry>();
            foreach (var code in new[] { primary, "zh" }.Distinct())
                foreach (var domain in new[] { "script/root", "script/event" })
                {
                    var labels = GlobalLabels(code)[domain];
                    var ns = domain.Substring("script/".Length);
                    if (code == primary)
                        foreach (var p in labels.Display)
                            if (p.Value != null) entries.Add(new AliasEntry(ns, p.Key, p.Value));
                    foreach (var p in labels.Aliases) entries.Add(new AliasEntry(ns, p.Key, p.Value));
                }
            AliasConfig.Apply(entries, message => throw new ArgumentException(message));
            foreach (var code in Resources.Languages)
            {
                var map = new Dictionary<string, string>();
                foreach (var pair in GlobalLabels(code).Where(x => x.Key.StartsWith("messages/", StringComparison.Ordinal)))
                    foreach (var p in pair.Value.Display)
                        if (p.Value != null) map.Add(p.Key, p.Value);
                MessageCatalog.RegisterLocale(code, map);
            }
            MessageCatalog.Locale = primary;
        }

        private LocaleNames Load(string code, Locale locale)
        {
            var names = new LocaleNames(code, s => ShLog.Warn(s));
            var ids = Builtins();
            foreach (var pair in registry.Catalogs) ids.Add(pair.Key, pair.Value);
            foreach (var group in registry.Providers.GroupBy(p => p.FieldCatalog))
            {
                ids[group.Key] = group.SelectMany(p => p.Fields).Select(x => x.Key).Distinct();
                foreach (var provider in group)
                {
                    if (group.Key != "providers/" + provider.ProviderId + "/fields") Resources.Require(group.Key);
                    foreach (var field in provider.Fields)
                        if (field.ValueCatalog != null) Resources.Require(field.ValueCatalog);
                }
            }
            foreach (var type in registry.Kinds)
            {
                if (type.KeyCatalog != null && type.KeyCatalog != "types/" + type.Kind + "/members")
                    Resources.Require(type.KeyCatalog);
                if (type is Storehand.Core.Fields.CompositeProvider composite)
                    foreach (var member in composite.Members)
                        if (type.Get(member).ValueCatalog is string valueCatalog) Resources.Require(valueCatalog);
            }
            var resolved = Resources.Load(code, Tables(locale), ids, path => !Global(path));
            foreach (var domain in new[] { "script/root", "script/event" }) resolved.Add(domain, GlobalLabels(code)[domain]);
            foreach (var pair in resolved)
            {
                var index = names.Index(pair.Key);
                foreach (var entry in pair.Value.Display) index.Add(entry.Key, entry.Value);
                foreach (var alias in pair.Value.Aliases) index.AddAlias(alias.Key, alias.Value);
            }
            foreach (var provider in registry.Providers)
            {
                resolved.TryGetValue(provider.FieldCatalog, out var labels);
                foreach (var d in provider.Fields)
                {
                    string label = null;
                    labels?.Display.TryGetValue(d.Key, out label);
                    names.AddFieldLabel(provider.Kind, provider.ProviderId, d.Key, label);
                    names.Index("field/" + provider.Kind).Add(d.Key, label);
                    names.Index("field/" + provider.Kind + "/" + provider.ProviderId).Add(d.Key, label);
                    if (labels != null)
                        foreach (var alias in labels.Aliases)
                            if (alias.Key == d.Key)
                                names.AddFieldLabel(provider.Kind, provider.ProviderId, d.Key, alias.Value, true);
                }
            }
            return names;
        }
    }
}
