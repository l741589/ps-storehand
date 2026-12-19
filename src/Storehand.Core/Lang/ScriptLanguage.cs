using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    public sealed class LocaleNames
    {
        private readonly Dictionary<string, TranslationIndex> indexes = new Dictionary<string, TranslationIndex>();
        private readonly Action<string> warn;
        public string Code { get; }

        public LocaleNames(string code, Action<string> warn)
        {
            Code = code;
            this.warn = warn;
        }

        public TranslationIndex Index(string domain)
        {
            if (!indexes.TryGetValue(domain, out var index))
                indexes.Add(domain, index = new TranslationIndex(Code + "/" + domain, warn));
            return index;
        }
    }

    public sealed class ScriptLanguage
    {
        private readonly LocaleNames[] locales;
        public ScriptLanguage(IEnumerable<LocaleNames> ordered)
        {
            locales = new List<LocaleNames>(ordered).ToArray();
            if (locales.Length == 0) throw new ArgumentException(nameof(ordered));
        }

        public IEnumerable<ScriptLanguage> Pages()
        {
            foreach (var locale in locales) yield return new ScriptLanguage(new[] { locale });
        }

        public string Primary => locales[0].Code;

        public string Resolve(string domain, string text)
        {
            if (text == null) return null;
            foreach (var locale in locales)
                if (locale.Index(domain).HasId(text)) return text;
            foreach (var locale in locales)
            {
                var found = locale.Index(domain).Resolve(text);
                if (found != null) return found;
            }
            return text;
        }

        public string Display(string domain, string id) => locales[0].Index(domain).Display(id);
        public IEnumerable<string> Labels(string domain, string id)
        {
            foreach (var locale in locales)
            {
                string label = locale.Index(domain).Display(id);
                if (label != id) yield return label;
            }
        }

        public bool Uses(string code) => Array.Exists(locales, l => l.Code == code);
    }
}
