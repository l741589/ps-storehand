using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Storehand.Game;

namespace Storehand.Scripts
{
    /// <summary>
    /// Script storage for v1.8.
    ///
    /// Runtime working copy:
    ///   ModData/storehand/runtime/scripts/&lt;name&gt;.pssh
    ///
    /// Per-save zip snapshot (one file, no directory):
    ///   ModData/storehand/scriptsets/&lt;scriptSetId&gt;.zip
    ///
    /// The save file stores only the scriptSetId in modData. All file access goes
    /// through the official ModHelper mod-data API (no `files` capability).
    /// </summary>
    internal static class ScriptStore
    {
        public const string ModId = "storehand";
        public const string Extension = ".pssh";

        private const string RuntimeDir = "runtime/scripts";
        private const string SnapshotDir = "scriptsets";
        private const string IdKey = "scriptSetId";
        private const string MetaEntry = "meta.txt";
        private const string FormatVersion = "1";
        private const string FileTimeFormat = "yyyyMMdd't'HHmmss'z'";
        private const string MetaTimeFormat = "yyyy-MM-ddTHH:mm:ssZ";
        private const int MaxEntryBytes = 4 * 1024 * 1024;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly HashSet<string> ReservedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        private static int _loadedSlot = -1;
        private static string _currentId;
        private static bool _initialized;
        private static Dictionary<string, string> _texts =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private sealed class SnapshotInfo
        {
            public string Id;
            public int Slot;
            public int Day;
            public DateTime Created;
        }

        private sealed class SnapshotMeta
        {
            public string Id;
            public int Slot;
            public int Day;
            public DateTime Created;
        }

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

        public static string CurrentSnapshotId
        {
            get
            {
                EnsureLoaded();
                return _currentId ?? "";
            }
        }

        public static string FolderForDisplay()
        {
            if (!EnsureLoaded()) return "";
            try
            {
                return ModHelper.GetModDataFolder(ModId).Replace('\\', '/') + "/" + RuntimeDir;
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>Called on OnGameLoadedInit; the actual load happens on first access.</summary>
        public static void ResetForLoad()
        {
            _initialized = false;
            _loadedSlot = -1;
            _currentId = null;
            _texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Lists .pssh names (without extension, flat) in the runtime directory.</summary>
        public static List<string> ListScriptNames()
        {
            var names = new List<string>();
            if (!EnsureLoaded()) return names;
            names.AddRange(_texts.Keys);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        public static bool Exists(string name)
        {
            if (!EnsureLoaded()) return false;
            return !string.IsNullOrEmpty(name) && _texts.ContainsKey(name);
        }

        public static string Read(string name)
        {
            if (!EnsureLoaded() || string.IsNullOrEmpty(name)) return null;
            string text;
            return _texts.TryGetValue(name, out text) ? text : null;
        }

        public static bool Write(string name, string text)
        {
            if (!EnsureLoaded()) return false;
            string error;
            if (!IsValidName(name, out error)) return false;
            string normalized = NormalizeName(name);
            text = StripBom(text ?? "");
            _texts[normalized] = text;
            try
            {
                WriteRuntimeFile(normalized, text);
                return true;
            }
            catch (Exception e)
            {
                ShLog.Warn("写入运行时脚本失败 " + normalized + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Updates only the in-memory working text. The editor uses this on every
        /// keystroke, then flushes to the runtime directory after a short delay; a
        /// game save in between still snapshots the latest text.
        /// </summary>
        public static bool SetDraft(string name, string text)
        {
            if (!EnsureLoaded()) return false;
            string error;
            if (!IsValidName(name, out error)) return false;
            _texts[NormalizeName(name)] = StripBom(text ?? "");
            return true;
        }

        public static bool Delete(string name)
        {
            if (!EnsureLoaded()) return false;
            string normalized = NormalizeName(name);
            _texts.Remove(normalized);
            try
            {
                ModHelper.DeleteModDataFile(ModId, RuntimePath(normalized));
                return true;
            }
            catch (Exception e)
            {
                ShLog.Warn("删除运行时脚本失败 " + normalized + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Re-reads runtime files after an external import. Discards in-memory drafts;
        /// the next game save snapshots the runtime directory.
        /// </summary>
        public static bool RefreshFromRuntime()
        {
            if (!EnsureLoaded()) return false;
            _texts = ReadRuntime();
            return true;
        }

        /// <summary>
        /// Called from OnGoingSleepLate, before PlayerStore.SaveGame(). Writes a new
        /// zip snapshot and points the upcoming save at it. If the zip write fails,
        /// the old scriptSetId is left untouched.
        /// </summary>
        public static bool CommitForSave()
        {
            if (!EnsureLoaded()) return false;
            int slot = CurrentSlot();
            if (slot < 0) return false;

            try { ReplaceRuntime(_texts); }
            catch (Exception e) { ShLog.Warn("提交前刷新运行时目录失败: " + e.Message); }

            int day = CurrentDay();
            string id = GenerateUniqueId(slot, day);
            if (id == null) return false;

            byte[] bytes;
            try
            {
                bytes = BuildZip(id, slot, day);
            }
            catch (Exception e)
            {
                ShLog.Warn("构建脚本快照失败: " + e.Message);
                return false;
            }

            try
            {
                ModHelper.WriteModDataFileBytes(ModId, SnapshotPath(id), bytes);
            }
            catch (Exception e)
            {
                ShLog.Warn("写入脚本快照失败 " + id + ": " + e.Message);
                return false;
            }

            try
            {
                ModHelper.SetModData(ModId, IdKey, id);
            }
            catch (Exception e)
            {
                ShLog.Warn("写入 scriptSetId 失败 " + id + ": " + e.Message);
                return false;
            }

            _currentId = id;
            _loadedSlot = slot;
            ShLog.Info("[scripts] snapshot " + id + " bytes=" + bytes.Length + " scripts=" + _texts.Count);
            return true;
        }

        /// <summary>
        /// Called from OnWakingUpLate, after SaveGame() and the game's history trim.
        /// Cleans only the current slot; other slots are never touched.
        /// </summary>
        public static void CleanupAfterSave()
        {
            if (!EnsureLoaded()) return;
            int slot = CurrentSlot();
            if (slot < 0) return;

            int n;
            try { n = EmporiumOption.SaveHistoryDays; }
            catch (Exception) { n = 3; }
            if (n < 1) n = 1;
            int keep = n * 2;

            var snapshots = new List<SnapshotInfo>();
            try
            {
                List<string> files = ModHelper.ListModDataFiles(ModId);
                for (int i = 0; i < files.Count; i++)
                {
                    string stem;
                    if (!TryGetSnapshotStem(files[i], out stem)) continue;
                    SnapshotInfo info;
                    if (!TryParseSnapshotName(stem, out info)) continue;
                    if (info.Slot != slot) continue;
                    snapshots.Add(info);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("列出脚本快照失败: " + e.Message);
                return;
            }

            snapshots.Sort(CompareNewestFirst);
            int latestDay = int.MinValue;
            for (int i = 0; i < snapshots.Count; i++)
            {
                if (snapshots[i].Day > latestDay) latestDay = snapshots[i].Day;
            }

            int deleted = 0;
            for (int i = 0; i < snapshots.Count; i++)
            {
                SnapshotInfo info = snapshots[i];
                if (string.Equals(info.Id, _currentId, StringComparison.Ordinal)) continue;
                bool keepByCount = i < keep;
                bool keepByDay = latestDay == int.MinValue || latestDay - info.Day <= keep;
                if (keepByCount || keepByDay) continue;

                if (!MetaMatches(info)) continue;
                try
                {
                    if (ModHelper.DeleteModDataFile(ModId, SnapshotPath(info.Id))) deleted++;
                }
                catch (Exception e)
                {
                    ShLog.Warn("删除旧脚本快照失败 " + info.Id + ": " + e.Message);
                }
            }

            if (deleted > 0) ShLog.Info("[scripts] cleanup removed " + deleted + " old snapshot(s)");
        }

        // ------------------------------------------------------------ loading

        private static bool EnsureLoaded()
        {
            int slot = CurrentSlot();
            if (slot < 0)
            {
                if (_initialized) ResetState();
                return false;
            }

            string id = ReadCurrentId();
            if (_initialized && _loadedSlot == slot &&
                string.Equals(_currentId ?? "", id ?? "", StringComparison.Ordinal))
            {
                return true;
            }

            ResetState();
            _loadedSlot = slot;
            _currentId = id ?? "";
            _initialized = true;

            if (!string.IsNullOrEmpty(_currentId))
            {
                Dictionary<string, string> snapshot;
                if (TryReadSnapshot(_currentId, out snapshot))
                {
                    try { ReplaceRuntime(snapshot); }
                    catch (Exception e) { ShLog.Warn("覆盖运行时目录失败: " + e.Message); }
                    _texts = new Dictionary<string, string>(snapshot, StringComparer.OrdinalIgnoreCase);
                    ShLog.Info("[scripts] loaded snapshot " + _currentId + " scripts=" + _texts.Count);
                }
                else
                {
                    ShLog.Warn("[scripts] 快照不可读: " + _currentId + "，运行时目录清空");
                    try { ClearRuntime(); }
                    catch (Exception e) { ShLog.Warn("清空运行时目录失败: " + e.Message); }
                    _texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
                return true;
            }

            // No scriptSetId: only the active save may import the legacy slot directory.
            try { ClearRuntime(); }
            catch (Exception e) { ShLog.Warn("清空运行时目录失败: " + e.Message); }
            if (IsActiveSave())
            {
                Dictionary<string, string> legacy = ReadLegacy(slot);
                if (legacy.Count > 0)
                {
                    try { ReplaceRuntime(legacy); }
                    catch (Exception e) { ShLog.Warn("迁移旧脚本到运行时失败: " + e.Message); }
                    _texts = legacy;
                    ShLog.Info("[scripts] 已从旧 slot 目录迁移 " + legacy.Count + " 个脚本");
                    return true;
                }
            }

            _texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            return true;
        }

        private static void ResetState()
        {
            _initialized = false;
            _loadedSlot = -1;
            _currentId = null;
            _texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private static string ReadCurrentId()
        {
            try { return ModHelper.GetModData(ModId, IdKey, "") ?? ""; }
            catch (Exception e)
            {
                ShLog.Warn("读取 scriptSetId 失败: " + e.Message);
                return "";
            }
        }

        private static bool IsActiveSave()
        {
            try
            {
                NewGameData data = NewGameData.Instance;
                return data != null && string.IsNullOrEmpty(data.saveFile);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------ runtime

        private static string RuntimePath(string name)
        {
            return RuntimeDir + "/" + name + Extension;
        }

        private static List<string> ListRuntimeFiles()
        {
            var result = new List<string>();
            List<string> files = ModHelper.ListModDataFiles(ModId);
            string prefix = RuntimeDir + "/";
            for (int i = 0; i < files.Count; i++)
            {
                string relative = (files[i] ?? "").Replace('\\', '/');
                if (!relative.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string tail = relative.Substring(prefix.Length);
                if (tail.Length == 0 || tail.IndexOf('/') >= 0) continue;
                if (!tail.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) continue;
                result.Add(relative);
            }
            return result;
        }

        private static Dictionary<string, string> ReadRuntime()
        {
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> files = ListRuntimeFiles();
            for (int i = 0; i < files.Count; i++)
            {
                string relative = files[i];
                string tail = relative.Substring((RuntimeDir + "/").Length);
                string name = tail.Substring(0, tail.Length - Extension.Length);
                if (!IsValidName(name, out _)) continue;
                try
                {
                    string text = ModHelper.ReadModDataFileText(ModId, relative);
                    if (text == null) continue;
                    texts[name] = StripBom(text);
                }
                catch (Exception e)
                {
                    ShLog.Warn("读取运行时脚本失败 " + name + ": " + e.Message);
                }
            }
            return texts;
        }

        private static void ClearRuntime()
        {
            List<string> files = ListRuntimeFiles();
            for (int i = 0; i < files.Count; i++)
            {
                try { ModHelper.DeleteModDataFile(ModId, files[i]); }
                catch (Exception e) { ShLog.Warn("清理运行时文件失败 " + files[i] + ": " + e.Message); }
            }
        }

        private static void ReplaceRuntime(Dictionary<string, string> texts)
        {
            List<string> existing = ListRuntimeFiles();
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in texts.Keys) keep.Add(RuntimePath(name));
            for (int i = 0; i < existing.Count; i++)
            {
                if (keep.Contains(existing[i])) continue;
                try { ModHelper.DeleteModDataFile(ModId, existing[i]); }
                catch (Exception e) { ShLog.Warn("清理运行时文件失败 " + existing[i] + ": " + e.Message); }
            }
            foreach (KeyValuePair<string, string> pair in texts)
            {
                WriteRuntimeFile(pair.Key, pair.Value);
            }
        }

        private static void WriteRuntimeFile(string name, string text)
        {
            ModHelper.WriteModDataFileText(ModId, RuntimePath(name), text ?? "");
        }

        private static Dictionary<string, string> ReadLegacy(int slot)
        {
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string prefix = "slots/" + slot + "/scripts/";
            try
            {
                List<string> files = ModHelper.ListModDataFiles(ModId);
                for (int i = 0; i < files.Count; i++)
                {
                    string relative = (files[i] ?? "").Replace('\\', '/');
                    if (!relative.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string tail = relative.Substring(prefix.Length);
                    if (tail.Length == 0 || tail.IndexOf('/') >= 0) continue;
                    if (!tail.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) continue;
                    string name = tail.Substring(0, tail.Length - Extension.Length);
                    if (!IsValidName(name, out _)) continue;
                    string text = ModHelper.ReadModDataFileText(ModId, relative);
                    if (text != null) texts[name] = StripBom(text);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("读取旧 slot 脚本失败: " + e.Message);
            }
            return texts;
        }

        // ------------------------------------------------------------ zip

        private static byte[] BuildZip(string id, int slot, int day)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    WriteEntry(zip, MetaEntry, BuildMeta(id, slot, day));
                    foreach (KeyValuePair<string, string> pair in _texts)
                    {
                        WriteEntry(zip, "scripts/" + pair.Key + Extension, pair.Value);
                    }
                }
                return stream.ToArray();
            }
        }

        private static string BuildMeta(string id, int slot, int day)
        {
            string created = DateTime.UtcNow.ToString(MetaTimeFormat, CultureInfo.InvariantCulture);
            return "format=" + FormatVersion + "\n" +
                   "id=" + id + "\n" +
                   "slot=" + slot.ToString(CultureInfo.InvariantCulture) + "\n" +
                   "day=" + day.ToString(CultureInfo.InvariantCulture) + "\n" +
                   "created=" + created + "\n";
        }

        private static void WriteEntry(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
            byte[] bytes = Utf8NoBom.GetBytes(text ?? "");
            using (Stream output = entry.Open())
            {
                output.Write(bytes, 0, bytes.Length);
            }
        }

        private static bool TryReadSnapshot(string id, out Dictionary<string, string> texts)
        {
            texts = null;
            byte[] bytes;
            try { bytes = ModHelper.ReadModDataFileBytes(ModId, SnapshotPath(id)); }
            catch (Exception e)
            {
                ShLog.Warn("读取快照字节失败 " + id + ": " + e.Message);
                return false;
            }
            if (bytes == null) return false;

            var parsed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string metaText = null;
            bool metaSeen = false;
            try
            {
                using (var stream = new MemoryStream(bytes))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    for (int i = 0; i < zip.Entries.Count; i++)
                    {
                        ZipArchiveEntry entry = zip.Entries[i];
                        string name = entry.FullName ?? "";
                        if (string.Equals(name, MetaEntry, StringComparison.Ordinal))
                        {
                            if (metaSeen) return false;
                            metaSeen = true;
                            metaText = ReadEntryText(entry);
                            continue;
                        }

                        const string scriptPrefix = "scripts/";
                        if (!name.StartsWith(scriptPrefix, StringComparison.Ordinal)) return false;
                        string tail = name.Substring(scriptPrefix.Length);
                        if (tail.Length == 0 || tail.IndexOf('/') >= 0) return false;
                        if (!tail.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return false;
                        string scriptName = tail.Substring(0, tail.Length - Extension.Length);
                        string error;
                        if (!IsValidName(scriptName, out error)) return false;
                        if (parsed.ContainsKey(scriptName)) return false;
                        parsed[scriptName] = StripBom(ReadEntryText(entry));
                    }
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("解析快照失败 " + id + ": " + e.Message);
                return false;
            }

            if (!metaSeen || metaText == null) return false;
            SnapshotMeta meta;
            if (!TryParseMeta(metaText, out meta)) return false;
            if (!string.Equals(meta.Id, id, StringComparison.Ordinal)) return false;
            texts = parsed;
            return true;
        }

        private static string ReadEntryText(ZipArchiveEntry entry)
        {
            using (Stream input = entry.Open())
            using (var copy = new MemoryStream())
            {
                input.CopyTo(copy);
                if (copy.Length > MaxEntryBytes) throw new InvalidDataException("entry too large");
                string text = Encoding.UTF8.GetString(copy.ToArray());
                return StripBom(text);
            }
        }

        private static bool TryReadMeta(string id, out SnapshotMeta meta)
        {
            meta = null;
            byte[] bytes;
            try { bytes = ModHelper.ReadModDataFileBytes(ModId, SnapshotPath(id)); }
            catch (Exception) { return false; }
            if (bytes == null) return false;

            string metaText = null;
            try
            {
                using (var stream = new MemoryStream(bytes))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    for (int i = 0; i < zip.Entries.Count; i++)
                    {
                        if (!string.Equals(zip.Entries[i].FullName, MetaEntry, StringComparison.Ordinal)) continue;
                        if (metaText != null) return false;
                        metaText = ReadEntryText(zip.Entries[i]);
                    }
                }
            }
            catch (Exception) { return false; }

            return metaText != null && TryParseMeta(metaText, out meta);
        }

        private static bool TryParseMeta(string text, out SnapshotMeta meta)
        {
            meta = null;
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                if (key.Length > 0) values[key] = value;
            }

            string id;
            string slotText;
            string dayText;
            if (!values.TryGetValue("id", out id) || string.IsNullOrEmpty(id)) return false;
            if (!values.TryGetValue("slot", out slotText)) return false;
            if (!values.TryGetValue("day", out dayText)) return false;

            int slot;
            int day;
            if (!int.TryParse(slotText, NumberStyles.None, CultureInfo.InvariantCulture, out slot)) return false;
            if (!int.TryParse(dayText, NumberStyles.None, CultureInfo.InvariantCulture, out day)) return false;

            meta = new SnapshotMeta
            {
                Id = id,
                Slot = slot,
                Day = day,
                Created = DateTime.MinValue
            };
            return true;
        }

        private static bool MetaMatches(SnapshotInfo info)
        {
            SnapshotMeta meta;
            if (!TryReadMeta(info.Id, out meta)) return false;
            return string.Equals(meta.Id, info.Id, StringComparison.Ordinal) &&
                   meta.Slot == info.Slot && meta.Day == info.Day;
        }

        // ------------------------------------------------------------ names

        private static string GenerateUniqueId(int slot, int day)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                string stamp = DateTime.UtcNow.ToString(FileTimeFormat, CultureInfo.InvariantCulture);
                string nonce = Guid.NewGuid().ToString("N").Substring(0, 4);
                string id = "s" + slot.ToString("D2", CultureInfo.InvariantCulture) +
                            "_d" + day.ToString("D4", CultureInfo.InvariantCulture) +
                            "_" + stamp + "_" + nonce;
                try
                {
                    if (!ModHelper.ModDataFileExists(ModId, SnapshotPath(id))) return id;
                }
                catch (Exception)
                {
                    return id;
                }
            }
            return null;
        }

        private static bool TryGetSnapshotStem(string relativePath, out string stem)
        {
            stem = null;
            string relative = (relativePath ?? "").Replace('\\', '/');
            string prefix = SnapshotDir + "/";
            if (!relative.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string tail = relative.Substring(prefix.Length);
            if (tail.Length == 0 || tail.IndexOf('/') >= 0) return false;
            if (!tail.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return false;
            stem = tail.Substring(0, tail.Length - 4);
            return true;
        }

        private static string SnapshotPath(string id)
        {
            return SnapshotDir + "/" + id + ".zip";
        }

        private static bool TryParseSnapshotName(string stem, out SnapshotInfo info)
        {
            info = null;
            string[] parts = (stem ?? "").Split('_');
            if (parts.Length != 4) return false;
            if (parts[0].Length < 2 || parts[0][0] != 's') return false;
            if (parts[1].Length < 2 || parts[1][0] != 'd') return false;

            int slot;
            int day;
            if (!int.TryParse(parts[0].Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out slot)) return false;
            if (!int.TryParse(parts[1].Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out day)) return false;

            string stamp = parts[2];
            if (stamp.Length != 16) return false;
            for (int i = 0; i < 8; i++) if (!IsDigit(stamp[i])) return false;
            if (stamp[8] != 't') return false;
            for (int i = 9; i < 15; i++) if (!IsDigit(stamp[i])) return false;
            if (stamp[15] != 'z') return false;

            DateTime created;
            if (!DateTime.TryParseExact(stamp, FileTimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out created)) return false;

            string nonce = parts[3];
            if (nonce.Length != 4) return false;
            for (int i = 0; i < nonce.Length; i++)
            {
                char c = nonce[i];
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
                if (!ok) return false;
            }

            info = new SnapshotInfo
            {
                Id = stem,
                Slot = slot,
                Day = day,
                Created = created
            };
            return true;
        }

        private static int CompareNewestFirst(SnapshotInfo a, SnapshotInfo b)
        {
            int c = b.Created.CompareTo(a.Created);
            if (c != 0) return c;
            return string.CompareOrdinal(b.Id, a.Id);
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static int CurrentDay()
        {
            try
            {
                StoreStation station = StoreStation.Instance;
                if (station != null) return station.dayCounter;
            }
            catch (Exception)
            {
                // fall through
            }
            return 0;
        }

        private static string StripBom(string text)
        {
            if (!string.IsNullOrEmpty(text) && text[0] == '\uFEFF') return text.Substring(1);
            return text;
        }

        // ------------------------------------------------------------ names (public)

        public static bool IsValidName(string entered, out string error)
        {
            error = null;
            string name = (entered ?? "").Trim();
            if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - Extension.Length).Trim();
            }

            if (name.Length == 0) { error = Storehand.Menu.MenuText.Chinese ? "名称不能为空" : "Enter a name"; return false; }
            if (name.Length > 64) { error = Storehand.Menu.MenuText.Chinese ? "名称最多 64 个字符" : "Maximum length is 64 characters"; return false; }
            if (name.StartsWith(".", StringComparison.Ordinal)) { error = Storehand.Menu.MenuText.Chinese ? "名称不能以点开头" : "Name cannot start with a dot"; return false; }
            if (name.Contains("..")) { error = Storehand.Menu.MenuText.Chinese ? "名称不能包含 .." : "Name cannot contain .."; return false; }
            if (name.IndexOf('/') >= 0 || name.IndexOf('\\') >= 0) { error = Storehand.Menu.MenuText.Chinese ? "名称不能包含路径分隔符" : "Path separators are not allowed"; return false; }

            char[] invalid = { ':', '*', '?', '"', '<', '>', '|' };
            for (int i = 0; i < invalid.Length; i++)
            {
                if (name.IndexOf(invalid[i]) >= 0) { error = Storehand.Menu.MenuText.Chinese ? "名称包含非法字符" : "Invalid character in name"; return false; }
            }
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsControl(name[i])) { error = Storehand.Menu.MenuText.Chinese ? "名称包含控制字符" : "Control characters are not allowed"; return false; }
            }

            string stem = name;
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (ReservedNames.Contains(stem)) { error = Storehand.Menu.MenuText.Chinese ? "名称是系统保留名" : "Reserved system name"; return false; }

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
