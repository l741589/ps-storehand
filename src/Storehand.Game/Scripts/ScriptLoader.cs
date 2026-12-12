using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Game;

namespace Storehand.Scripts
{
    /// <summary>
    /// Loads and compiles .pssh files from the mod's scripts folder. Pure compilation only;
    /// execution is the executor's job.
    /// </summary>
    internal static class ScriptLoader
    {
        public static string ScriptDir
        {
            get { return System.IO.Path.Combine(Paths.ModDir, "scripts"); }
        }

        public static List<CompileResult> CheckAll()
        {
            var results = new List<CompileResult>();
            try
            {
                if (!System.IO.Directory.Exists(ScriptDir)) return results;
                string[] files = System.IO.Directory.GetFiles(ScriptDir, "*.pssh");
                Array.Sort(files, StringComparer.Ordinal);
                var compiler = new Compiler();
                for (int i = 0; i < files.Length; i++)
                {
                    string text = System.IO.File.ReadAllText(files[i]);
                    results.Add(compiler.Compile(text, System.IO.Path.GetFileName(files[i])));
                }
            }
            catch (Exception e)
            {
                ShLog.Error("check scripts", e);
            }
            return results;
        }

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
            if (results.Count == 0) lines.Add("没有找到 *.pssh（目录 " + ScriptDir + "）");
            else lines.Add("—— " + results.Count + " 个文件，" + errors + " 个有错误");
            return lines;
        }
    }
}
