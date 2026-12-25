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
        private static readonly HashSet<string> PublicNames = BuildPublicNames();
        public static IEnumerable<string> CatalogIds => PublicNames;
        private static readonly AliasDomain Aliases = new AliasDomain("root", "Root", PublicNames, Names, null, Redact);

        private static HashSet<string> BuildPublicNames()
        {
            var publicNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in Names)
            {
                if (!Hidden(name)) publicNames.Add(name);
            }
            return publicNames;
        }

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

        public static bool TryResolve(string text, out string name, bool aliases = true)
        {
            name = null;
            if (string.IsNullOrEmpty(text)) return false;
            if (Names.Contains(text)) { name = text; return true; }
            if (text.Equals("default", StringComparison.OrdinalIgnoreCase) ||
                text.Equals("trashbin", StringComparison.OrdinalIgnoreCase))
            { name = text.ToLowerInvariant(); return true; }
            return aliases && Aliases.TryResolve(text, out name);
        }

        internal static void ReloadAliases(IEnumerable<AliasEntry> entries, Action<string> warn)
        {
            Aliases.Reload(entries, warn);
        }
    }
}
