using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Storehand.Core.Lang;

namespace Storehand.Scripts
{
    // No Unity dependencies. Both the offline verifier and the game supply data through delegates.
    internal sealed class CatalogResources
    {
        internal const string Owner = "storehand";
        internal sealed class Domain
        {
            internal JObject Rule = new JObject();
            internal readonly Dictionary<string, Dictionary<string, string>> Files =
                new Dictionary<string, Dictionary<string, string>>();
            internal readonly Dictionary<string, string> Paths = new Dictionary<string, string>();
            internal readonly HashSet<string> Ids = new HashSet<string>();
            internal Dictionary<string, string> Read(string suffix) =>
                Files.TryGetValue(suffix, out var result) ? result : new Dictionary<string, string>();
        }

        private readonly Dictionary<string, Domain> domains = new Dictionary<string, Domain>();
        private readonly Action<string> warn;
        private readonly Dictionary<string, string> locales = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal readonly string[] Fallback;
        internal readonly string[] Languages;
        private readonly SortedSet<string> enumDomains = new SortedSet<string>(StringComparer.Ordinal);
        private static readonly JsonLoadSettings Strict = new JsonLoadSettings
            { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error };

        internal static string Full(string path) => new CatalogRef(Owner, path).Id;
        internal static string Local(string id) => id.StartsWith(Owner + "/", StringComparison.Ordinal)
            ? id.Substring(Owner.Length + 1) : "/" + id;

        internal CatalogResources(Func<string, string> read, Action<string> warn)
        {
            this.warn = warn;
            var index = JObject.Parse(read("index.json"), Strict);
            if (index["version"]?.Type != JTokenType.Integer || (int)index["version"] != 1)
                throw new ArgumentException("Unsupported i18n version in index.json");
            string[] Strings(string name)
            {
                if (!(index[name] is JArray values) || values.Any(v => v.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)v)))
                    throw new ArgumentException("index.json: invalid " + name);
                return values.Values<string>().ToArray();
            }
            Languages = Strings("languages");
            if (Languages.Length == 0) throw new ArgumentException("index.json: empty languages");
            var manifest = new ResourceManifest(Languages);
            foreach (var code in Languages) locales.Add(code.Replace('_', '-'), code);
            if (index["localeMap"] != null)
            {
                if (!(index["localeMap"] is JObject map)) throw new ArgumentException("index.json: invalid localeMap");
                foreach (var entry in map.Properties())
                {
                    string key = entry.Name.Replace('_', '-');
                    if (string.IsNullOrWhiteSpace(key) || entry.Value.Type != JTokenType.String ||
                        !Languages.Contains((string)entry.Value) ||
                        (locales.TryGetValue(key, out var prior) && prior != (string)entry.Value))
                        throw new ArgumentException("index.json: invalid localeMap entry " + entry.Name);
                    locales[key] = (string)entry.Value;
                }
            }
            Fallback = index["displayFallback"] == null ? Array.Empty<string>() : Strings("displayFallback");
            if (Fallback.Except(Languages).Any() || Fallback.Distinct().Count() != Fallback.Length)
                throw new ArgumentException("index.json: invalid displayFallback");
            foreach (string file in Strings("files"))
            {
                var id = manifest.Register(Owner, file, out var suffix).Id;
                if (!domains.TryGetValue(id, out var d)) domains.Add(id, d = new Domain());
                d.Paths.Add(suffix, file);
            }
            foreach (var path in domains.Keys.Select(Local))
                if (path.StartsWith("enums/", StringComparison.Ordinal)) enumDomains.Add(path);
            if (index["enumDomains"] != null)
                foreach (var path in Strings("enumDomains"))
                {
                    Require(path);
                    if (!enumDomains.Add(Local(Full(path))))
                        throw new ArgumentException("index.json: duplicate enum domain " + path);
                }
            foreach (var d in domains.Values)
            {
                foreach (var p in d.Paths)
                {
                    var value = read(p.Value) ?? throw new ArgumentException("Missing resource " + p.Value);
                    if (p.Key == "keys.json")
                    {
                        d.Rule = JObject.Parse(value, Strict);
                        continue;
                    }
                    var entries = TranslationIndex.Properties(p.Value, value, s => throw new ArgumentException(s));
                    if (!p.Key.EndsWith(".alias.properties", StringComparison.Ordinal) && p.Key != "keys.properties")
                        foreach (var id in entries.Keys.ToArray()) entries[id] = TranslationIndex.SplitProperty(entries[id], false).Single();
                    d.Files.Add(p.Key, entries);
                    if (!p.Key.EndsWith(".alias.properties", StringComparison.Ordinal)) d.Ids.UnionWith(entries.Keys);
                }
                if (d.Rule["ids"] != null)
                {
                    if (!(d.Rule["ids"] is JArray fixedIds) || fixedIds.Any(v =>
                        v.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)v)))
                        throw new ArgumentException("Invalid IDs in " + d.Paths["keys.json"]);
                    var ids = fixedIds.Values<string>().ToArray();
                    if (ids.Distinct().Count() != ids.Length || d.Ids.Except(ids).Any())
                        throw new ArgumentException("Invalid IDs in " + d.Paths["keys.json"]);
                    d.Ids.UnionWith(ids);
                }
            }
        }

        internal string Locale(string code)
        {
            if (locales.TryGetValue(code.Replace('_', '-'), out var exact)) return exact;
            var language = code.Split('-', '_')[0];
            return locales.TryGetValue(language, out var basic) ? basic : language.ToLowerInvariant();
        }
        internal bool Contains(string path) => domains.ContainsKey(Full(path));

        internal void RegisterEnums(Action<string, IEnumerable<string>> register,
            Func<string, IEnumerable<string>> runtimeIds)
        {
            foreach (var path in enumDomains)
            {
                var domain = Require(path);
                var source = domain.Rule["idsFrom"];
                IEnumerable<string> ids;
                if (source == null)
                    ids = domain.Rule["ids"] == null ? KeyIds(path) : domain.Ids.OrderBy(k => k, StringComparer.Ordinal);
                else
                {
                    if (source.Type != JTokenType.String || domain.Rule["ids"] != null)
                        throw new ArgumentException(path + ": invalid idsFrom");
                    ids = runtimeIds?.Invoke((string)source)
                        ?? throw new ArgumentException(path + ": unknown or unavailable idsFrom " + source);
                }

                var members = ids.ToArray();
                if (members.Length == 0 || members.Any(id => string.IsNullOrWhiteSpace(id) || id != id.Trim()) ||
                    members.Distinct(StringComparer.Ordinal).Count() != members.Length)
                    throw new ArgumentException(path + ": invalid or duplicate enum IDs");
                register(path, members);
            }
        }

        // For enums owned by a key map, a translated label cannot introduce a new ID.
        internal IEnumerable<string> KeyIds(string path)
        {
            var domain = Require(path);
            if (!domain.Files.TryGetValue("keys.properties", out var keys) || keys.Count == 0)
                throw new ArgumentException(path + ": missing or empty keys.properties");
            foreach (var id in domain.Ids)
                if (!keys.ContainsKey(id))
                    throw new ArgumentException(path + ": undeclared ID " + id + " in translation");
            return keys.Keys.OrderBy(k => k, StringComparer.Ordinal);
        }

        internal Domain Require(string path) => domains.TryGetValue(Full(path), out var d)
            ? d : throw new ArgumentException("Missing catalog " + path);

        internal sealed class Labels
        {
            internal readonly Dictionary<string, string> Source = new Dictionary<string, string>();
            internal readonly Dictionary<string, string> Display = new Dictionary<string, string>();
            internal readonly List<KeyValuePair<string, string>> Aliases = new List<KeyValuePair<string, string>>();
            internal bool DisplayOnly;
        }

        internal Dictionary<string, Labels> Load(string code, Func<string, IDictionary<string, string>> table,
            IDictionary<string, IEnumerable<string>> business, Func<string, bool> include = null)
        {
            var loaded = new Dictionary<string, Labels>();
            var stack = new List<string>();
            Labels Build(string path)
            {
                if (loaded.TryGetValue(path, out var ready)) return ready;
                if (stack.Contains(path)) throw new ArgumentException("Catalog cycle: " + string.Join(" -> ", stack) + " -> " + path);
                stack.Add(path);
                var d = Require(path);
                var labels = new Labels { DisplayOnly = (string)d.Rule["mode"] == "displayOnly" };
                var inputs = d.Rule["sources"] as JArray ?? new JArray();
                foreach (var input in inputs)
                {
                    var exclude = new HashSet<string>(input["exclude"]?.Values<string>() ?? Enumerable.Empty<string>());
                    void Import(string key, string text)
                    {
                        if (!string.IsNullOrEmpty(key) && !exclude.Contains(key) && !labels.Source.ContainsKey(key))
                            labels.Source.Add(key, text);
                    }
                    switch ((string)input["type"])
                    {
                        case "gameTable":
                            string start = (string)input["prefix"] ?? "", end = (string)input["suffix"] ?? "";
                            foreach (var pair in table((string)input["table"]).OrderBy(x => x.Key, StringComparer.Ordinal))
                            {
                                var k = pair.Key;
                                if (!k.StartsWith(start, StringComparison.Ordinal) || !k.EndsWith(end, StringComparison.Ordinal) ||
                                    k.Length <= start.Length + end.Length) continue;
                                var key = k.Substring(start.Length, k.Length - start.Length - end.Length);
                                Import((string)input["transform"] == "upperInvariant" ? key.ToUpperInvariant() : key, pair.Value);
                            }
                            break;
                        case "catalog":
                            var source = Build(Local(Full((string)input["domain"])));
                            foreach (var pair in (string)input["view"] == "source" ? source.Source : source.Display)
                                Import(pair.Key, pair.Value);
                            break;
                        default: throw new ArgumentException("Invalid source in " + path);
                    }
                }

                string Lookup(string reference)
                {
                    int split = reference.IndexOf(':');
                    if (split <= 0 || split == reference.Length - 1) throw new ArgumentException(path + ": invalid key " + reference);
                    if (table(reference.Substring(0, split)).TryGetValue(reference.Substring(split + 1), out var text)
                        && !string.IsNullOrWhiteSpace(text)) return text;
                    warn?.Invoke(path + " [" + code + "] missing " + reference);
                    return null;
                }

                var direct = d.Read(code + ".properties");
                var keys = d.Read("keys.properties");
                var known = business.TryGetValue(path, out var ids) ? ids : d.Ids;
                foreach (string id in known.Concat(labels.Source.Keys).Distinct())
                {
                    if (!direct.TryGetValue(id, out var label))
                    {
                        bool stop = keys.TryGetValue(id, out var key) && key == "-";
                        if (!stop && key != null) label = Lookup(key);
                        if (!stop && label == null) labels.Source.TryGetValue(id, out label);
                    }
                    labels.Display[id] = label;
                }
                if (d.Rule["suppressWhenEqual"] is JObject rules)
                {
                    var suppress = rules.Properties().Where(p => labels.Display.TryGetValue(p.Name, out var a) &&
                        a != null && labels.Display.TryGetValue((string)p.Value, out var b) && a == b).ToArray();
                    foreach (var p in suppress) labels.Display[p.Name] = null;
                }
                var check = new TranslationIndex(path + "/" + code, null);
                foreach (var p in labels.Display) check.Add(p.Key, p.Value);
                foreach (string suffix in new[] { code + ".alias.properties", "keys.alias.properties" })
                    foreach (var p in d.Read(suffix))
                    {
                        if (labels.DisplayOnly || !check.HasId(p.Key)) throw new ArgumentException(d.Paths[suffix] + ": invalid alias ID " + p.Key);
                        foreach (var value in TranslationIndex.SplitProperty(p.Value, true))
                        {
                            var text = suffix == "keys.alias.properties" ? Lookup(value) : value;
                            if (text == null) continue;
                            try { check.AddAlias(p.Key, text); }
                            catch (ArgumentException e) { throw new ArgumentException(d.Paths[suffix] + ": " + e.Message, e); }
                            labels.Aliases.Add(new KeyValuePair<string, string>(p.Key, text));
                        }
                    }
                stack.RemoveAt(stack.Count - 1);
                loaded.Add(path, labels);
                return labels;
            }
            foreach (var id in domains.Keys)
                if (include == null || include(Local(id))) Build(Local(id));
            return loaded;
        }
    }
}
