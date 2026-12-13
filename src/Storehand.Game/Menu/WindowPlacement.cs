using System;
using UnityEngine;
using Storehand.Game;

namespace Storehand.Menu
{
    /// <summary>Window position persisted in ModData/storehand/ui/window.json (not per save).</summary>
    internal static class WindowPlacement
    {
        private const string FileName = "ui/window.json";
        private const string NativeFileName = "ui/window.native.json";
        // Keep at least this much of the title bar on screen when restoring/clamping.
        private const float DragHandleReach = 80f;
        private const float MinVisibleTitleHeight = 24f;

        public static bool TryLoad(out float x, out float y)
        {
            return TryLoadFile(FileName, out x, out y);
        }

        public static bool TryLoadNative(out float x, out float y)
        {
            return TryLoadFile(NativeFileName, out x, out y);
        }

        private static bool TryLoadFile(string fileName, out float x, out float y)
        {
            x = 0f;
            y = 0f;
            try
            {
                string text = ModHelper.ReadModDataFileText(ScriptStoreModId, fileName);
                if (string.IsNullOrEmpty(text)) return false;
                float parsedX;
                float parsedY;
                if (!TryParse(text, "x", out parsedX) || !TryParse(text, "y", out parsedY)) return false;
                x = parsedX;
                y = parsedY;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void Save(float x, float y)
        {
            SaveFile(FileName, x, y);
        }

        public static void SaveNative(float x, float y)
        {
            SaveFile(NativeFileName, x, y);
        }

        private static void SaveFile(string fileName, float x, float y)
        {
            try
            {
                string text = "{\"x\":" + x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                              + ",\"y\":" + y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "}";
                ModHelper.WriteModDataFileText(ScriptStoreModId, fileName, text);
            }
            catch (Exception e)
            {
                ShLog.Warn("保存窗口位置失败: " + e.Message);
            }
        }

        /// <summary>Keeps part of the title bar reachable; full window may stay off-screen.</summary>
        public static Vector2 Clamp(float x, float y, float width, float titleHeight)
        {
            float minX = DragHandleReach - width;
            float maxX = Screen.width - DragHandleReach;
            float minY = 0f;
            float maxY = Screen.height - Mathf.Max(MinVisibleTitleHeight, titleHeight);
            if (maxX < minX) maxX = Screen.width - width;
            if (maxY < minY) maxY = Screen.height - MinVisibleTitleHeight;
            return new Vector2(Mathf.Clamp(x, minX, maxX), Mathf.Clamp(y, minY, maxY));
        }

        private static bool TryParse(string json, string key, out float value)
        {
            value = 0f;
            int index = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (index < 0) return false;
            int colon = json.IndexOf(':', index);
            if (colon < 0) return false;
            int end = colon + 1;
            while (end < json.Length && (json[end] == ' ' || json[end] == '\t')) end++;
            int start = end;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-' || json[end] == '.')) end++;
            if (end <= start) return false;
            return float.TryParse(json.Substring(start, end - start),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        // Keep the dependency one-way: placement only needs the mod id.
        private const string ScriptStoreModId = "storehand";
    }
}
