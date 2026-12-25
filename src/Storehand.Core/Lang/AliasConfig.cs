using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    /// <summary>One `<namespace>.<canonical>=alias` entry parsed from alias properties.</summary>
    public sealed class AliasEntry
    {
        public AliasEntry(string namespaceName, string canonical, string alias)
        {
            Namespace = namespaceName ?? string.Empty;
            Canonical = canonical ?? string.Empty;
            Alias = alias ?? string.Empty;
        }

        public string Namespace { get; private set; }
        public string Canonical { get; private set; }
        public string Alias { get; private set; }
    }

    /// <summary>
    /// Reusable name-alias domain: canonical names stay with the owning feature while aliases
    /// are validated, layered and resolved through the same rules. Root names and event names
    /// each own a domain; future alias consumers can define another namespace without writing
    /// their own properties parser or conflict handling.
    /// </summary>
    public sealed class AliasDomain
    {
        private readonly string _namespaceName;
        private readonly string _label;
        private readonly HashSet<string> _canonicals;
        private readonly HashSet<string> _reserved;
        private readonly Func<string, bool> _aliasValidator;
        private readonly Func<string, string> _redact;
        private Dictionary<string, string> _aliases =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public AliasDomain(string namespaceName, string label, IEnumerable<string> canonicalNames,
                           IEnumerable<string> reservedAliases = null, Func<string, bool> aliasValidator = null,
                           Func<string, string> redact = null)
        {
            _namespaceName = namespaceName ?? string.Empty;
            _label = string.IsNullOrEmpty(label) ? _namespaceName : label;
            _canonicals = new HashSet<string>(canonicalNames ?? new string[0], StringComparer.Ordinal);
            _reserved = new HashSet<string>(StringComparer.Ordinal);
            if (reservedAliases != null)
            {
                foreach (string name in reservedAliases) _reserved.Add(name);
            }
            foreach (string name in _canonicals) _reserved.Add(name);
            _aliasValidator = aliasValidator;
            _redact = redact;
        }

        public string Namespace
        {
            get { return _namespaceName; }
        }

        public bool TryResolve(string alias, out string canonical)
        {
            canonical = null;
            return !string.IsNullOrEmpty(alias) && _aliases.TryGetValue(alias, out canonical);
        }

        /// <summary>
        /// Atomically rebuilds this domain from entries belonging to its namespace. Later entries
        /// add aliases on top of earlier ones; conflicts leave the earlier mapping in place.
        /// </summary>
        public void Reload(IEnumerable<AliasEntry> entries, Action<string> warn)
        {
            var next = new Dictionary<string, string>(StringComparer.Ordinal);
            if (entries != null)
            {
                foreach (AliasEntry entry in entries)
                {
                    if (entry == null || !string.Equals(entry.Namespace, _namespaceName, StringComparison.Ordinal)) continue;
                    string canonical = entry.Canonical;
                    if (!_canonicals.Contains(canonical))
                    {
                        Warn(warn, _label + " alias target is unknown: " + canonical);
                        continue;
                    }
                    string alias = entry.Alias;
                    if (alias.Length == 0 || string.Equals(alias, canonical, StringComparison.Ordinal)) continue;
                    if (_aliasValidator != null && !_aliasValidator(alias))
                    {
                        Warn(warn, _label + " alias is invalid: " + alias);
                        continue;
                    }
                    string old;
                    if (_reserved.Contains(alias) || (next.TryGetValue(alias, out old) && !string.Equals(old, canonical, StringComparison.Ordinal)))
                    {
                        Warn(warn, _label + " alias conflict: " + alias);
                        continue;
                    }
                    next[alias] = canonical;
                }
            }
            _aliases = next;
        }

        private void Warn(Action<string> warn, string message)
        {
            if (warn == null) return;
            warn(_redact == null ? message : _redact(message));
        }
    }

    /// <summary>
    /// Shared loader for localized alias properties. Files are layered in caller order (base,
    /// locale, locale extras); root.* and event.* share one parse pass and the same conflict
    /// and override rules.
    /// </summary>
    public static class AliasConfig
    {
        public static List<AliasEntry> ParseEntries(IEnumerable<string> files)
        {
            var entries = new List<AliasEntry>();
            if (files == null) return entries;
            foreach (string file in files)
            {
                if (file == null) continue;
                foreach (string rawLine in file.Split('\n'))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] parts = line.Split('=');
                    if (parts.Length != 2) continue;
                    string key = parts[0].Trim();
                    int dot = key.IndexOf('.');
                    if (dot <= 0 || dot == key.Length - 1) continue;
                    string namespaceName = key.Substring(0, dot).Trim();
                    string canonical = key.Substring(dot + 1).Trim();
                    if (namespaceName.Length == 0 || canonical.Length == 0) continue;
                    foreach (string value in parts[1].Split(','))
                    {
                        string alias = value.Trim();
                        if (alias.Length > 0) entries.Add(new AliasEntry(namespaceName, canonical, alias));
                    }
                }
            }
            return entries;
        }

        public static void Apply(IEnumerable<AliasEntry> entries, Action<string> warn)
        {
            RootNames.ReloadAliases(entries, warn);
            EventTable.ReloadAliases(entries, warn);
        }

        public static void Load(IEnumerable<string> files, Action<string> warn)
        {
            List<AliasEntry> entries = ParseEntries(files);
            RootNames.ReloadAliases(entries, warn);
            EventTable.ReloadAliases(entries, warn);
        }
    }
}
