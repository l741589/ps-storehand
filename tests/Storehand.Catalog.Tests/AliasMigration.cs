using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Storehand.Core.Lang;
using Storehand.Scripts;

// Offline only. Inputs stay read-only, even when validation fails.
internal static class AliasMigration
{
    internal static SortedDictionary<string, string> Convert(IDictionary<string, string> inputs)
    {
        const string root = "mod/config/i18n/";
        var resources = new CatalogResources(p => File.ReadAllText(root + p), null);
        var index = JObject.Parse(File.ReadAllText(root + "index.json"));
        var files = (JArray)index["files"];
        var output = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in files.Values<string>()) output.Add(path, File.ReadAllText(root + path));
        var groups = resources.Languages.ToDictionary(l => l, _ => new List<AliasEntry>());
        foreach (var pair in inputs.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var match = Regex.Match(pair.Key, @"^aliases(?:\.([\w-]+)(?:\.extra)?)?\.properties$");
            if (!match.Success) throw new ArgumentException(pair.Key);
            var code = match.Groups[1].Success ? resources.Locale(match.Groups[1].Value) : "zh";
            if (!groups.ContainsKey(code)) throw new ArgumentException("Unknown language " + pair.Key);
            foreach (var line in pair.Value.TrimStart('\uFEFF').Split('\n'))
            {
                if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
                var entries = AliasConfig.ParseEntries(new[] { line });
                if (entries.Count == 0 || entries.Any(e => e.Namespace != "root" && e.Namespace != "event"))
                    throw new ArgumentException(pair.Key + ": " + line);
                groups[code].AddRange(entries);
            }
        }
        foreach (var code in groups.Keys)
            foreach (var domain in new[] { "root", "event" })
            {
                string path = "script/" + domain + "." + code + ".alias.properties";
                if (!output.TryGetValue(path, out var existing)) continue;
                foreach (var p in TranslationIndex.Properties(path, existing, Fail))
                    foreach (var value in TranslationIndex.SplitProperty(p.Value, true))
                        groups[code].Add(new AliasEntry(domain, p.Key, value));
            }
        foreach (var pair in groups)
        {
            AliasConfig.Apply(pair.Value.Concat(groups["zh"]), Fail);
            foreach (var domain in pair.Value.GroupBy(e => e.Namespace))
            {
                string path = "script/" + domain.Key + "." + pair.Key + ".alias.properties";
                if (!output.ContainsKey(path)) files.Add(path);
                output[path] = string.Concat(domain.GroupBy(e => e.Canonical).OrderBy(g => g.Key, StringComparer.Ordinal)
                    .Select(g => g.Key + "=" + string.Join(",", g.Select(e => e.Alias).Distinct()
                        .OrderBy(a => a, StringComparer.Ordinal).Select(a => a.Replace("\\", "\\\\").Replace(",", "\\,"))) + "\n"));
            }
        }
        output["index.json"] = index.ToString();
        return output;
    }

    private static void Fail(string message) => throw new ArgumentException(message);

    internal static void Export(string source, string destination)
    {
        if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Output already exists");
        var input = Directory.GetFiles(source, "aliases*.properties").ToDictionary(Path.GetFileName, File.ReadAllText);
        if (input.Count == 0) throw new ArgumentException("No aliases found");
        var result = Convert(input);
        foreach (var p in result)
        {
            string path = Path.Combine(destination, p.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew));
            writer.Write(p.Value);
        }
    }
}
