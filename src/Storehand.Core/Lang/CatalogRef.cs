using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Storehand.Core.Lang
{
    public readonly struct CatalogRef
    {
        public string Id { get; }
        private static readonly Regex Segment = new Regex(@"^[a-zA-Z0-9_-]+\z");

        public CatalogRef(string owner, string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Empty catalog path");
            Id = path[0] == '/' ? path.Substring(1) : owner + "/" + path;
            if (!Id.Contains("/")) throw new ArgumentException("Missing catalog path: " + Id);
            foreach (var part in Id.Split('/'))
                if (!Segment.IsMatch(part)) throw new ArgumentException("Invalid catalog: " + Id);
        }

        public override string ToString() => Id;
    }

    // Normalize before reading any content so duplicate paths cannot override each other.
    public sealed class ResourceManifest
    {
        private readonly Dictionary<string, string> languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> domains = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public ResourceManifest(IEnumerable<string> codes)
        {
            foreach (var code in codes)
            {
                if (string.IsNullOrEmpty(code) || !Regex.IsMatch(code, @"^[a-zA-Z0-9_-]+\z") ||
                    languages.ContainsKey(code) || code.Equals("keys", StringComparison.OrdinalIgnoreCase) ||
                    code.Equals("alias", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Invalid locale: " + code);
                languages.Add(code, code);
            }
        }

        public CatalogRef Register(string owner, string file, out string suffix)
        {
            var parts = file.Split('/');
            for (int i = 0; i < parts.Length - 1; i++)
                if (parts[i].Contains(".")) throw new ArgumentException("Invalid directory: " + file);
            var leaf = parts[parts.Length - 1].Split('.');
            int n = leaf.Length;
            if (n >= 2 && leaf[n - 1] == "json" && leaf[n - 2] == "keys") n -= 2;
            else
            {
                if (n < 2 || leaf[--n] != "properties") throw new ArgumentException("Invalid suffix: " + file);
                if (leaf[n - 1] == "alias") n--;
                if (n == 0 || !Source(leaf[--n]) || leaf[n] == "alias") throw new ArgumentException("Unknown source: " + file);
            }
            if (n > 0 && (Source(leaf[n - 1]) || leaf[n - 1] == "alias"))
                throw new ArgumentException("Ambiguous resource: " + file);
            suffix = string.Join(".", leaf, n, leaf.Length - n);
            if (languages.TryGetValue(leaf[n], out var canonical))
                suffix = canonical + suffix.Substring(leaf[n].Length);
            var segments = new List<string>(parts);
            segments.RemoveAt(parts.Length - 1);
            for (int i = 0; i < n; i++) segments.Add(leaf[i]);
            if (segments.Contains("")) throw new ArgumentException("Empty segment: " + file);
            var domain = new CatalogRef(owner, string.Join("/", segments));
            if (domains.TryGetValue(domain.Id, out var prior) && prior != domain.Id)
                throw new ArgumentException("Case conflict: " + prior + " / " + domain.Id);
            domains[domain.Id] = domain.Id;
            string key = domain.Id + ":" + suffix;
            if (paths.TryGetValue(key, out var other))
                throw new ArgumentException("Duplicate " + key + ": " + other + " / " + file);
            paths.Add(key, file);
            return domain;
        }

        private bool Source(string name) => name == "keys" || languages.ContainsKey(name);
    }
}
