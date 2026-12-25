using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    // One domain and locale per index. Registration order, never file line order, breaks ties.
    public sealed class TranslationIndex
    {
        private readonly Dictionary<string, string> forward = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> aliases = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private static readonly string[] Empty = Array.Empty<string>();
        public IEnumerable<string> Ids => forward.Keys;
        private readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
        private readonly Action<string> warn;
        private readonly string domain;

        public TranslationIndex(string domain, Action<string> warn)
        {
            this.domain = domain;
            this.warn = warn;
        }

        public void Add(string id, string label)
        {
            if (string.IsNullOrEmpty(id) || forward.ContainsKey(id)) return;
            forward.Add(id, label);
            if (string.IsNullOrWhiteSpace(label)) return;
            if (!reverse.TryGetValue(label, out var ids)) reverse.Add(label, ids = new List<string>());
            if (ids.Count != 0 && warned.Add(label)) warn?.Invoke(domain + ": " + label + " => " + ids[0] + " / " + id);
            ids.Add(id);
        }

        public void AddAlias(string id, string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return;
            if ((HasId(label) && id != label) ||
                (reverse.TryGetValue(label, out var ids) && (ids.Count != 1 || ids[0] != id)) ||
                (aliases.TryGetValue(label, out var prior) && prior[0] != id))
                throw new ArgumentException(domain + ": conflicting alias " + label + " => " + id + " / " + Resolve(label));
            aliases[label] = new[] { id };
        }

        public IReadOnlyList<string> Candidates(string text, bool alias)
        {
            if (alias) return aliases.TryGetValue(text, out var value) ? value : Empty;
            if (reverse.TryGetValue(text, out var ids)) return ids;
            return Empty;
        }

        public bool HasId(string id) => id != null && forward.ContainsKey(id);
        public string Display(string id) => id != null && forward.TryGetValue(id, out string label) &&
            !string.IsNullOrEmpty(label) ? label : id;
        public string Resolve(string text)
        {
            if (text == null || HasId(text)) return text;
            if (reverse.TryGetValue(text, out var ids)) return ids[0];
            return aliases.TryGetValue(text, out var alias) ? alias[0] : null;
        }

        public static Dictionary<string, string> MergeLabels(Dictionary<string, string> labels,
            Dictionary<string, string> keys, Func<string, string, string> lookup)
        {
            foreach (var pair in keys)
            {
                if (labels.ContainsKey(pair.Key)) continue;
                string reference = pair.Value;
                int split = reference.IndexOf(':');
                string table = split < 0 ? "Mechanic" : reference.Substring(0, split);
                labels.Add(pair.Key, reference == "-" ? null : lookup(table, reference.Substring(split + 1)));
            }
            return labels;
        }

        public static Dictionary<string, string> Properties(string file, string contents, Action<string> warn)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(contents)) return values;
            int number = 0;
            foreach (var raw in contents.TrimStart('\uFEFF').Split('\n'))
            {
                number++;
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == '!') continue;
                int split = line.IndexOf('=');
                string key = split > 0 ? line.Substring(0, split).Trim() : "";
                string label = line.Substring(split + 1).Trim();
                if (key.Length == 0 || label.Length == 0 || values.ContainsKey(key))
                {
                    warn?.Invoke(file + ":" + number + " invalid or duplicate entry: " + key);
                    continue;
                }
                values.Add(key, label);
            }
            return values;
        }

        public static IEnumerable<string> SplitProperty(string text, bool list)
        {
            var buffer = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\\')
                {
                    if (++i == text.Length || !"n\\,".Contains(text[i])) throw new ArgumentException("Invalid escape: " + text);
                    buffer.Append(text[i] == 'n' ? '\n' : text[i]);
                }
                else if (list && text[i] == ',')
                {
                    yield return buffer.ToString().Trim();
                    buffer.Clear();
                }
                else buffer.Append(text[i]);
            }
            yield return list ? buffer.ToString().Trim() : buffer.ToString();
        }
    }
}
