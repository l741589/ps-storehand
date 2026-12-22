using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Game;
using Storehand.Core.Fields;

namespace Storehand.Scripts
{
    /// <summary>
    /// Compiles the save-slot scripts from ModData. Player builds read only ModData; the dev
    /// build also seeds missing entries from <c>Mods/Storehand/scripts</c> so existing fixtures
    /// keep working during development (design M16 applies to player builds).
    /// </summary>
    internal static class ScriptLoader
    {
        public static string ScriptDir
        {
            get
            {
#if STOREHAND_DEV_BUILD
                return System.IO.Path.Combine(Paths.ModDir, "scripts");
#else
                return "";
#endif
            }
        }

        public static List<CompileResult> CheckAll(Storehand.Providers.FieldRegistry registry = null)
        {
            var results = new List<CompileResult>();
            int slot = ScriptStore.CurrentSlot();
            if (slot < 0) return results;

#if STOREHAND_DEV_BUILD
            SeedDevScripts(slot);
#endif

            try
            {
                var compiler = new ScriptBinder(registry ?? ProviderRuntime.Build());
                List<string> names = ScriptStore.ListScriptNames();
                for (int i = 0; i < names.Count; i++)
                {
                    string name = names[i];
                    string text = ScriptStore.Read(name);
                    if (text == null) continue;
                    string path = name + ScriptStore.Extension;
                    try { results.Add(compiler.Compile(text, path)); }
                    catch (Exception error)
                    {
                        ShLog.Error("compile " + path, error);
                        var failed = new ScriptFile { Path = path, Source = text };
                        failed.Diagnostics.Add(Diagnostic.LegacyError(path, 1, 1, error.Message));
                        results.Add(new Compiler().Compile(failed));
                    }
                }
            }
            catch (Exception e)
            {
                ShLog.Error("check scripts", e);
            }
            return results;
        }

#if STOREHAND_DEV_BUILD
        /// <summary>Dev only: copy fixtures that are missing from the slot (never overwrite).</summary>
        private static void SeedDevScripts(int slot)
        {
            try
            {
                string dir = System.IO.Path.Combine(Paths.ModDir, "scripts");
                if (!System.IO.Directory.Exists(dir)) return;
                string[] files = System.IO.Directory.GetFiles(dir, "*" + ScriptStore.Extension);
                for (int i = 0; i < files.Length; i++)
                {
                    string name = System.IO.Path.GetFileNameWithoutExtension(files[i]);
                    if (ScriptStore.Exists(name)) continue;
                    string text = System.IO.File.ReadAllText(files[i]);
                    ScriptStore.Write(name, text);
                    ShLog.Info("[scripts] 已从示例目录播种 " + name + ScriptStore.Extension);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("seed dev scripts: " + e.Message);
            }
        }
#endif

        public static List<string> Describe(List<CompileResult> results)
        {
            var lines = new List<string>();
            int errors = 0;
            for (int i = 0; i < results.Count; i++)
            {
                CompileResult result = results[i];
                string name = result.File != null && result.File.Path != null ? result.File.Path : "?";
                if (result.Success)
                {
                    lines.Add("OK   " + name + "  blocks=" + result.ValidBlocks().Count);
                    foreach (var diagnostic in result.Diagnostics)
                        if (diagnostic.Severity == DiagnosticSeverity.Warning) lines.Add("     " + diagnostic);
                    continue;
                }
                errors++;
                lines.Add("FAIL " + name + "  diagnostics=" + result.Diagnostics.Count);
                int shown = 0;
                for (int d = 0; d < result.Diagnostics.Count && shown < 5; d++)
                {
                    Diagnostic diag = result.Diagnostics[d];
                    if (diag.Severity != DiagnosticSeverity.Error) continue;
                    lines.Add("     " + diag);
                    shown++;
                }
            }
            if (results.Count == 0) lines.Add("当前存档没有脚本（目录 " + ScriptStore.FolderForDisplay() + "）");
            else lines.Add("—— " + results.Count + " 个文件，" + errors + " 个有错误");
            return lines;
        }
    }
}
