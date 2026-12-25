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

        private readonly Dictionary<string, List<string>> fieldNames = new Dictionary<string, List<string>>();

        public void AddFieldLabel(string scope, string provider, string field, string label, bool alias = false)
        {
            if (string.IsNullOrEmpty(label)) return;
            foreach (string prefix in new[] { "", provider })
            {
                string key = (alias ? "alias/" : "") + scope + "/" + prefix + "/" + label;
                if (!fieldNames.TryGetValue(key, out var names)) fieldNames.Add(key, names = new List<string>());
                if (!names.Contains(provider + ":" + field)) names.Add(provider + ":" + field);
            }
        }

        internal List<string> FieldNames(string scope, string provider, string label, bool alias) =>
            fieldNames.TryGetValue((alias ? "alias/" : "") + scope + "/" + provider + "/" + label, out var names) ? names : null;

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

        public IReadOnlyList<string> FieldNames(string scope, string provider, string label)
        {
            for (int pass = 0; pass < 2; pass++)
            foreach (var locale in locales)
            {
                var names = locale.FieldNames(scope, provider, label, pass == 1);
                if (names != null) return names;
            }
            return Array.Empty<string>();
        }

        public string Primary => locales[0].Code;

        public IReadOnlyList<string> ResolveAll(string domain, string text)
        {
            if (text == null) return Array.Empty<string>();
            foreach (var locale in locales)
                if (locale.Index(domain).HasId(text)) return new[] { text };
            for (int pass = 0; pass < 2; pass++)
                foreach (var locale in locales)
                {
                    var ids = locale.Index(domain).Candidates(text, pass == 1);
                    if (ids.Count != 0) return ids;
                }
            return Array.Empty<string>();
        }

        public bool TryResolve(string domain, string text, out string id)
        {
            var matches = ResolveAll(domain, text);
            id = matches.Count == 0 ? null : matches[0];
            return matches.Count != 0;
        }

        public string Resolve(string domain, string text) => TryResolve(domain, text, out var id) ? id : text;
        public string DisplayForScript(string domain, string id)
        {
            string label = Display(domain, id);
            var ids = ResolveAll(domain, label);
            return ids.Count == 1 && ids[0] == id ? label : id;
        }

        public CatalogView Bind(string domain) => new CatalogView(this, domain);
        public readonly struct CatalogView
        {
            private readonly ScriptLanguage language;
            private readonly string domain;
            internal CatalogView(ScriptLanguage context, string name) { language = context; domain = name; }
            public string Display(string id) => language.Display(domain, id);
            public string Format(string id, params object[] args) => string.Format(Display(id), args);
            public string Resolve(string text) => language.Resolve(domain, text);
            public bool TryResolve(string text, out string id) => language.TryResolve(domain, text, out id);
            public IReadOnlyList<string> ResolveAll(string text) => language.ResolveAll(domain, text);
            public IEnumerable<string> Labels(string id) => language.Labels(domain, id);
            public string DisplayForScript(string id) => language.DisplayForScript(domain, id);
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
