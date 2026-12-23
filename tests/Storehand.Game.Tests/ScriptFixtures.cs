using System;
using System.IO;
using Storehand.Game;

namespace Storehand.Scripts
{
    internal static partial class ScriptLoader
    {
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
    }
}
