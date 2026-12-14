using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Game;

namespace Storehand.Scripts
{
    /// <summary>Owns the compiled v0.39 blocks and dispatches ModHook events to them.</summary>
    internal static class ScriptRuntime
    {
        private static readonly List<Block> Blocks = new List<Block>();
        private static readonly HashSet<Block> Disabled = new HashSet<Block>();
        private static Storehand.Select.Selector _selector;
        private static Storehand.Select.Mover _mover;
        private static BlockExecutor _executor;

        public static int BlockCount
        {
            get { return Blocks.Count; }
        }

        private static readonly List<CompileResult> LastCompiled = new List<CompileResult>();

        /// <summary>Results of the latest compile pass (for the script manager diagnostics).</summary>
        public static List<CompileResult> LastResults
        {
            get { return LastCompiled; }
        }

        /// <summary>Number of blocks that ran in the latest TriggerTestEvent call.</summary>
        public static int LastTestBlockCount { get; private set; }

        public static int Load()
        {
            List<CompileResult> results;
            return Reload(out results);
        }

        public static int Reload(out List<CompileResult> results)
        {
            Storehand.Select.RootRegistry.Reload();
            results = ScriptLoader.CheckAll();
            LastCompiled.Clear();
            LastCompiled.AddRange(results);
            Blocks.Clear();
            Disabled.Clear();
            for (int i = 0; i < results.Count; i++)
            {
                if (!results[i].Success) continue;
                Blocks.AddRange(results[i].ValidBlocks());
            }
            if (_executor == null)
            {
                _selector = new Storehand.Select.Selector();
                _mover = new Storehand.Select.Mover();
                _executor = new BlockExecutor(_selector, _mover, ProviderRuntime.Registry);
            }
            return Blocks.Count;
        }

        /// <summary>
        /// Runs the `test` blocks of one script only (design §4). Each matching block runs once;
        /// returns the number of moved items and records the block count.
        /// </summary>
        public static int TriggerTestEvent(string scriptName)
        {
            LastTestBlockCount = 0;
            string wanted = NormalizeScriptName(scriptName);
            if (wanted.Length == 0) return 0;
            if (_executor == null) Load();
            if (_selector != null) _selector.RebuildRoots();

            int moved = 0;
            for (int i = 0; i < Blocks.Count; i++)
            {
                Block block = Blocks[i];
                if (Disabled.Contains(block)) continue;
                if (!block.Hooks.Contains("test")) continue;
                if (!string.Equals(NormalizeScriptName(block.Path), wanted, StringComparison.Ordinal)) continue;
                moved += RunOne(block, false);
                LastTestBlockCount++;
            }
            return moved;
        }

        private static string NormalizeScriptName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            int slash = name.LastIndexOfAny(new[] { '/', '\\' });
            string last = slash >= 0 ? name.Substring(slash + 1) : name;
            if (last.EndsWith(ScriptStore.Extension, StringComparison.OrdinalIgnoreCase))
            {
                last = last.Substring(0, last.Length - ScriptStore.Extension.Length);
            }
            return last;
        }

        /// <summary>Runs every block bound to the hook; returns the number of moved items.</summary>
        public static int HandleEvent(string hook)
        {
            if (Blocks.Count == 0 || _executor == null) return 0;
            if (_selector != null) _selector.RebuildRoots();

            int moved = 0;
            for (int i = 0; i < Blocks.Count; i++)
            {
                Block block = Blocks[i];
                if (Disabled.Contains(block)) continue;
                if (!block.Hooks.Contains(hook)) continue;
                moved += RunOne(block, false);
            }
            return moved;
        }

        public static int ActiveBlockCount
        {
            get { return Blocks.Count - Disabled.Count; }
        }

        public static int DisabledCount
        {
            get { return Disabled.Count; }
        }

        /// <summary>I07 harness: runs a block with an injected exception to exercise the disable path.</summary>
        internal static bool SimulateFailure(int index)
        {
            if (index < 0 || index >= Blocks.Count) return false;
            Block block = Blocks[index];
            if (Disabled.Contains(block)) return false;
            RunOne(block, true);
            return Disabled.Contains(block);
        }

        private static int RunOne(Block block, bool injectFault)
        {
            try
            {
                if (injectFault) throw new InvalidOperationException("injected fault (I07 harness)");
                BlockExecutor.RunResult result = _executor.Run(block);
                ShLog.Info("[exec] " + block + " " + (result.Skipped ? "条件未满足" : result.Stats.Summary));
                for (int i = 0; i < result.Stats.Notes.Count; i++) ShLog.Info("[exec] " + result.Stats.Notes[i]);
                return result.Stats.Moved;
            }
            catch (Exception e)
            {
                Disabled.Add(block);
                ShLog.Warn("[exec] 块已禁用（运行时异常）: " + block + " -> " + e.Message);
                return 0;
            }
        }

        public static List<string> DescribeBlocks()
        {
            var lines = new List<string>();
            for (int i = 0; i < Blocks.Count; i++)
            {
                Block block = Blocks[i];
                lines.Add("#" + i + "  " + block + "  hooks=" + block.Hooks.Count);
            }
            if (lines.Count == 0) lines.Add("没有已加载的块（先 pssh reload）");
            return lines;
        }

        public static bool RunBlock(int index, out string summary)
        {
            summary = "";
            if (_executor == null) Load();
            if (index < 0 || index >= Blocks.Count)
            {
                summary = "块编号超出范围";
                return false;
            }
            if (_selector != null) _selector.RebuildRoots();
            BlockExecutor.RunResult result = _executor.Run(Blocks[index]);
            summary = (result.Skipped ? "条件未满足" : result.Stats.Summary);
            return !result.Skipped;
        }

        public static bool AdvanceDay(out string error)
        {
            error = null;
            try
            {
                StoreStation station = StoreStation.Instance;
                if (station == null)
                {
                    error = "StoreStation.Instance 为 null";
                    return false;
                }
                ModReflect.Call(station, "StartDay", null);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                ShLog.Warn("StartDay: " + e);
                return false;
            }
        }

        /// <summary>
        /// Fires a native ModHook event through ModReflect. `test` is the MOD's own event and
        /// dispatches directly (spec 8.4).
        /// </summary>
        public static bool FireEvent(string hook, out string error)
        {
            error = null;
            if (string.Equals(hook, "test", StringComparison.OrdinalIgnoreCase))
            {
                // Design §4: `test` targets one script; the script manager passes its name.
                error = "test 需要脚本名（请用脚本管理器的测试按钮）";
                return false;
            }

            string baseName;
            switch (hook)
            {
                case "shutter_closed_late":
                case "OnShutterClosedLate":
                    baseName = "ShutterClosedLate";
                    break;
                case "shutter_closed_early":
                case "OnShutterClosedEarly":
                    baseName = "ShutterClosedEarly";
                    break;
                case "nightly_services_late":
                case "OnHandlingNightlyServicesLate":
                    baseName = "HandlingNightlyServicesLate";
                    break;
                case "nightly_services_early":
                case "OnHandlingNightlyServicesEarly":
                    baseName = "HandlingNightlyServicesEarly";
                    break;
                default:
                    error = "未知事件别名: " + hook;
                    return false;
            }

            try
            {
                ModReflect.CallStatic(typeof(ModHook), "FireOn" + baseName, null);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                ShLog.Warn("fire " + hook + ": " + e);
                return false;
            }
        }
    }
}
