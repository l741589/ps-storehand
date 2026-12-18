using System;
using System.Collections.Generic;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Storehand.Game;

namespace Storehand.Select
{
    internal static class ModifierNames
    {
        private static Locale _locale;
        private static Dictionary<string, string> _types;

        public static string Tag(string name)
        {
            switch (name)
            {
                case "赃物": case "stolen": return "STOLEN_TAG";
                case "违禁品": case "contraband": return "CONTRABAND_ITEM_TAG";
                case "损坏": case "broken": return "BROKEN_MACHINE_TAG";
                case "自有": case "owned": return "IS_OWNED_TAG";
                default: return Type(name); // Some tags share IDs with item types.
            }
        }

        private static bool IsId(string name)
        {
            foreach (char c in name)
                if (!(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_') return false;
            return true;
        }

        public static string Type(string name)
        {
            // Preserve canonical IDs even if a translation happens to equal one.
            if (string.IsNullOrEmpty(name) || IsId(name)) return name;
            var locale = LocalizationSettings.SelectedLocale;
            if (_types == null || _locale != locale)
            {
                var names = new Dictionary<string, string>(StringComparer.Ordinal);
                try
                {
                    foreach (var language in LocalizationSettings.AvailableLocales.Locales)
                    {
                        var code = language.Identifier.Code;
                        if (language != locale && code != "en" && code != "zh" && !code.StartsWith("zh-")) continue;
                        var table = LocalizationSettings.StringDatabase.GetTable("Mechanic", language);
                        if (table == null) continue;
                        foreach (var entry in table.Values)
                        {
                            var key = entry.Key;
                            if (key == null || !key.StartsWith("type_", StringComparison.Ordinal)) continue;
                            var label = entry.LocalizedValue;
                            if (string.IsNullOrEmpty(label)) continue;
                            var id = key.Substring(5).ToUpperInvariant();
                            // Ambiguous translations require the raw ID.
                            if (names.TryGetValue(label, out var previous) && previous != id)
                                names[label] = null;
                            else names[label] = id;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ShLog.Warn("selector localization: " + ex.Message);
                }
                _locale = locale;
                _types = names;
            }
            return _types.TryGetValue(name, out var value) ? value ?? name : name;
        }
    }
}
