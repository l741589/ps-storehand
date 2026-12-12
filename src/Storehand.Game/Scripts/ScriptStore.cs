using System;
using System.Collections.Generic;
using Storehand.Game;

namespace Storehand.Scripts
{
    /// <summary>
    /// Save-slot script storage under ModData. All file access goes through the official
    /// ModHelper mod-data API (no `files` capability, no arbitrary paths).
    ///
    /// Layout: ModData/storehand/slots/&lt;saveSlotId&gt;/scripts/&lt;name&gt;.pssh
    /// </summary>
    internal static class ScriptStore
    {
        public const string ModId = "storehand";
        public const string Extension = ".pssh";

        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        /// <summary>Current save slot, or -1 when no save is loaded.</summary>
        public static int CurrentSlot()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null) return -1;
                return store.saveSlotId;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        public static string ScriptsDir(int slot)
        {
            return "slots/" + slot + "/scripts";
        }

        public static string FolderForDisplay()
        {
            int slot = CurrentSlot();
            if (slot < 0) return "";
            try
            {
                return ModHelper.GetModDataFolder(ModId).Replace('\\', '/') + "/" + ScriptsDir(slot);
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>Lists .pssh names (without extension, no directory) in the current slot.</summary>
        public static List<string> ListScriptNames()
        {
            var names = new List<string>();
            int slot = CurrentSlot();
            if (slot < 0) return names;

            string prefix = ScriptsDir(slot) + "/";
            try
            {
                List<string> files = ModHelper.ListModDataFiles(ModId);
                for (int i = 0; i < files.Count; i++)
                {
                    string relative = (files[i] ?? "").Replace('\\', '/');
                    if (!relative.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string tail = relative.Substring(prefix.Length);
                    if (tail.Length == 0 || tail.IndexOf('/') >= 0) continue; // scripts are flat
                    if (!tail.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) continue;
                    string name = tail.Substring(0, tail.Length - Extension.Length);
                    if (!names.Contains(name)) names.Add(name);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("列出脚本失败: " + e.Message);
            }

            names.Sort(StringComparer.Ordinal);
            return names;
        }

        public static bool Exists(string name)
        {
            int slot = CurrentSlot();
            if (slot < 0 || !IsValidName(name, out string ignored)) return false;
            try
            {
                return ModHelper.ModDataFileExists(ModId, RelativePath(slot, name));
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string Read(string name)
        {
            int slot = CurrentSlot();
            if (slot < 0) return null;
            try
            {
                string text = ModHelper.ReadModDataFileText(ModId, RelativePath(slot, name));
                if (text == null) return null;
                // File.ReadAllText keeps a decoded BOM as U+FEFF.
                if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
                return text;
            }
            catch (Exception e)
            {
                ShLog.Warn("读取脚本失败 " + name + ": " + e.Message);
                return null;
            }
        }

        public static bool Write(string name, string text)
        {
            int slot = CurrentSlot();
            if (slot < 0) return false;
            try
            {
                ModHelper.WriteModDataFileText(ModId, RelativePath(slot, name), text ?? "");
                return true;
            }
            catch (Exception e)
            {
                ShLog.Warn("写入脚本失败 " + name + ": " + e.Message);
                return false;
            }
        }

        public static bool Delete(string name)
        {
            int slot = CurrentSlot();
            if (slot < 0) return false;
            try
            {
                return ModHelper.DeleteModDataFile(ModId, RelativePath(slot, name));
            }
            catch (Exception e)
            {
                ShLog.Warn("删除脚本失败 " + name + ": " + e.Message);
                return false;
            }
        }

        public static string RelativePath(int slot, string name)
        {
            return ScriptsDir(slot) + "/" + name + Extension;
        }

        /// <summary>Validates a player-entered script name (without extension).</summary>
        public static bool IsValidName(string entered, out string error)
        {
            error = null;
            string name = (entered ?? "").Trim();
            if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - Extension.Length).Trim();
            }

            if (name.Length == 0) { error = "名称不能为空"; return false; }
            if (name.Length > 64) { error = "名称最多 64 个字符"; return false; }
            if (name.StartsWith(".", StringComparison.Ordinal)) { error = "名称不能以点开头"; return false; }
            if (name.Contains("..")) { error = "名称不能包含 .."; return false; }
            if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) { error = "名称不能包含路径分隔符"; return false; }

            char[] invalid = { ':', '*', '?', '"', '<', '>', '|' };
            for (int i = 0; i < invalid.Length; i++)
            {
                if (name.IndexOf(invalid[i]) >= 0) { error = "名称包含非法字符"; return false; }
            }
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsControl(name[i])) { error = "名称包含控制字符"; return false; }
            }

            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (ReservedNames.Contains(stem)) { error = "名称是系统保留名"; return false; }

            return true;
        }

        public static string NormalizeName(string entered)
        {
            string name = (entered ?? "").Trim();
            if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - Extension.Length).Trim();
            }
            return name;
        }
    }
}
