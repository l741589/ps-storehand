#if STOREHAND_DEV_BUILD
using System;
using System.IO;
using UnityEngine;

namespace Storehand.Game
{
    /// <summary>
    /// Every path the mod touches. Kept in one place so S0 can print them in the report.
    /// </summary>
    internal static class Paths
    {
        /// <summary>Fallback only; the selftest request is expected to carry reportDir.</summary>
        public const string FallbackReportDir = @"D:\Git\dsh\ps-storage-task\test-results";

        public static string GameRoot
        {
            get { return System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..")); }
        }

        public static string ModDir
        {
            get { return System.IO.Path.Combine(GameRoot, "Mods", "Storehand"); }
        }

        public static string RequestPath
        {
            get { return System.IO.Path.Combine(ModDir, "selftest.request"); }
        }

        public static string DonePath
        {
            get { return System.IO.Path.Combine(ModDir, "selftest.request.done"); }
        }

        public static string GraphRequestPath
        {
            get { return System.IO.Path.Combine(ModDir, "graphdump.request"); }
        }

        public static string GraphDonePath
        {
            get { return System.IO.Path.Combine(ModDir, "graphdump.request.done"); }
        }

        public static string GraphOutputPath
        {
            get { return System.IO.Path.Combine(ModDir, "graphdump.json"); }
        }

        public static string ResolveReportDir()
        {
            try
            {
                if (System.IO.File.Exists(RequestPath))
                {
                    string text = System.IO.File.ReadAllText(RequestPath);
                    string dir = JsonText.GetString(text, "reportDir");
                    if (!string.IsNullOrEmpty(dir)) return dir;
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("read selftest.request failed: " + e.Message);
            }
            return FallbackReportDir;
        }
    }
}
#endif
