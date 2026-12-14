using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Storehand.Core.Lang;
using Storehand.Game;

namespace Storehand.Select
{
    internal static class RootRegistry
    {
        private static readonly string[] Empty = new string[0];
        private static JArray scenes;

        internal static void Reload()
        {
            scenes = new JArray();
            try
            {
                const string path = "config/aliases/aliases";
                string locale = ModHelper.GetCurrentLocale()?.Identifier.Code.Replace('-', '_');
                var files = new List<string> { ModHelper.ReadModFileText("storehand", path + ".properties") };
                if (!string.IsNullOrEmpty(locale))
                {
                    files.Add(ModHelper.ReadModFileText("storehand", path + "." + locale + ".properties"));
                    files.Add(ModHelper.ReadModFileText("storehand", path + "." + locale + ".extra.properties"));
                }
                RootNames.LoadAliases(files, message => ShLog.Warn(message));
                var config = JObject.Parse(ModHelper.ReadModFileText("storehand", "config/scenes.json"));
                scenes = config["scenes"] as JArray ?? new JArray();
            }
            catch (Exception e) { ShLog.Warn("Root configuration: " + e.Message); }
        }

        private static bool Matches(JToken filter, string value)
        {
            if (filter is JArray list)
            {
                foreach (var token in list) if ((string)token == value) return true;
                return false;
            }
            return (string)filter == value;
        }

        internal static string[] Match(string location, string phase)
        {
            if (scenes == null) Reload();
            foreach (var scene in scenes)
            {
                if (!(scene["match"] is JObject match) || !Matches(match["location"], location)) continue;
                if (match["storePhase"] != null && !Matches(match["storePhase"], phase)) continue;
                return scene["default"]?.ToObject<string[]>() ?? Empty;
            }
            return Empty;
        }

        internal static string[] Current()
        {
            try
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "InventoryScene" ||
                    EmporiumEntry.Instance == null || PlayerStore.Instance == null || MapUIManager.Instance == null)
                    return Empty;
                if (MapUIManager.Instance.IsOutside)
                {
                    switch (MapUIManager.Instance.Current?.Id)
                    {
                        case "dr_jackson": return Match("inventor", null);
                        case "commissary": return Match("commissary", null);
                        case "dumping_ground": return Match("dumping_ground", null);
                        default: return Empty;
                    }
                }
                if (PlayerStore.Instance.playerLocation.ToString() != "IN_STORE") return Empty;
                switch ((int)PlayerStore.Instance.storeState)
                {
                    case 0: case 2: return Match("store", "closed");
                    case 1: return Match("store", "open");
                    default: return Empty;
                }
            }
            catch (Exception) { return Empty; }
        }
    }
}
