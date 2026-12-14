using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    public static class RootNames
    {
        private static readonly HashSet<string> Names = new HashSet<string>(
            ("inv back front doc showcase hidden vending_machine vending_fountain cassette_player " +
             "drain faucet default trashbin counter ground pocket1 pocket2 backpack backpack_slot " +
             "doc_slot trashbin_slot vending_machine_slot vending_fountain_slot cassette_player_slot faucet_slot drain_slot").Split(' '));
        private static Dictionary<string,string> aliases = new Dictionary<string,string>();

        public static bool Machine(string name) =>
            name == "vending_machine" || name == "vending_fountain" || name == "cassette_player";

        public static bool Hidden(string name) => name != null && name.EndsWith("_slot", StringComparison.Ordinal) && Names.Contains(name);

        public static string Redact(string text)
        {
            if (text == null || !text.Contains("_slot")) return text;
            foreach (string name in Names)
                if (Hidden(name)) text = text.Replace(name, "[slot]");
            return text;
        }

        public static bool TryResolve(string text, out string name)
        {
            name = null;
            if (string.IsNullOrEmpty(text)) return false;
            if (Names.Contains(text)) { name = text; return true; }
            if (text.Equals("default", StringComparison.OrdinalIgnoreCase) ||
                text.Equals("trashbin", StringComparison.OrdinalIgnoreCase))
            { name = text.ToLowerInvariant(); return true; }
            return aliases.TryGetValue(text, out name);
        }

        public static void LoadAliases(IEnumerable<string> files, Action<string> warn)
        {
            var next = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (string file in files)
            {
                if (file == null) continue;
                foreach (string line in file.Split('\n'))
                {
                    string[] parts = line.Trim().Split('=');
                    if (parts.Length != 2 || !parts[0].StartsWith("root.", StringComparison.Ordinal)) continue;
                    string name = parts[0].Substring(5).Trim();
                    if (!Names.Contains(name) || Hidden(name)) continue;
                    foreach (string value in parts[1].Split(','))
                    {
                        string alias = value.Trim();
                        if (alias.Length == 0 || alias == name) continue;
                        if (Names.Contains(alias) || (next.TryGetValue(alias, out string old) && old != name))
                        {
                            warn?.Invoke(Redact("Root alias conflict: " + alias));
                            continue;
                        }
                        next[alias] = name;
                    }
                }
            }
            aliases = next;
        }
    }
}
