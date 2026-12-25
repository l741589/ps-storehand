using System;
using System.Collections.Generic;
using System.Linq;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// Stable message keys with built-in English (default) and Chinese tables. Other locales can
    /// be registered by third parties; unknown keys or locales fall back to English, then to the
    /// diagnostic's own fallback text.
    /// </summary>
    public static class MessageCatalog
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Extra =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, string> Defaults(string data) =>
            TranslationIndex.Properties("messages", data, null)
                .ToDictionary(p => p.Key, p => TranslationIndex.SplitProperty(p.Value, false).Single());
        private static readonly Dictionary<string, string> English = Defaults(MessageDefaults.En);
        private static readonly Dictionary<string, string> Chinese = Defaults(MessageDefaults.Zh);

        /// <summary>Current locale for diagnostics; default English.</summary>
        public static string Locale = "en";

        public static void RegisterLocale(string locale, IDictionary<string, string> table)
        {
            if (string.IsNullOrEmpty(locale) || table == null) return;
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in table) map[pair.Key] = pair.Value;
            Extra[locale] = map;
        }

        public static string Format(string code, object[] args, string locale, string fallback)
        {
            string text = Lookup(code, locale) ?? Lookup(code, "en") ?? fallback;
            if (text == null) return "";
            if (args == null || args.Length == 0) return text;
            try { return string.Format(text, args); }
            catch (FormatException) { return text; }
        }

        public static string Format(string code, object[] args)
        {
            return Format(code, args, Locale, null);
        }

        private static string Lookup(string code, string locale)
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(locale)) return null;
            Dictionary<string, string> table;
            if (Extra.TryGetValue(locale, out table))
            {
                string custom;
                if (table.TryGetValue(code, out custom)) return custom;
            }
            if (locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return Chinese.TryGetValue(code, out var zh) ? zh : null;
            return locale == "en" && English.TryGetValue(code, out var en) ? en : null;
        }
    }
}
