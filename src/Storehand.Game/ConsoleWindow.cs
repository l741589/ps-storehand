using System;
using System.Collections.Generic;
using UnityEngine;

namespace Storehand.Game
{
    /// <summary>
    /// Minimal IMGUI console (hotkey I). Player-side entry point; commands are plain text
    /// with the pssh prefix so the same parser can later be registered with Quantum Console.
    /// </summary>
    internal sealed class ConsoleWindow
    {
        private const int MaxLines = 300;

        private bool _open;
        private string _input = "";
        private readonly List<string> _lines = new List<string>();
        private Vector2 _scroll;

        public bool IsInputFocused { get; private set; }

        public void Toggle()
        {
            _open = !_open;
            if (_open)
            {
                if (_lines.Count == 0) Print(HelpText());
                _scroll = new Vector2(0f, float.MaxValue);
            }
            IsInputFocused = false;
        }

        public void Draw()
        {
            if (!_open) return;

            int oldDepth = GUI.depth;
            GUI.depth = -1000;
            try
            {
                GUI.Box(new Rect(16f, 16f, 800f, 450f), "");

                GUILayout.BeginArea(new Rect(26f, 26f, 780f, 430f));
                GUILayout.Label("Storehand " + Storehand.Core.BuildInfo.Version + "    pssh help    （I 关闭）");

                _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(340f));
                for (int i = 0; i < _lines.Count; i++) GUILayout.Label(_lines[i]);
                GUILayout.EndScrollView();

                GUI.SetNextControlName("pssh-input");
                _input = GUILayout.TextField(_input ?? "", GUILayout.Height(24f));
                IsInputFocused = GUI.GetNameOfFocusedControl() == "pssh-input";
                GUILayout.EndArea();

                Event e = Event.current;
                if (e != null && e.type == EventType.KeyDown &&
                    (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) &&
                    IsInputFocused)
                {
                    Execute(_input);
                    _input = "";
                    e.Use();
                }
            }
            catch (Exception ex)
            {
                ShLog.Error("console draw", ex);
                _open = false;
            }
            finally
            {
                GUI.depth = oldDepth;
            }
        }

        private void Print(string line)
        {
            _lines.Add(line ?? "");
            while (_lines.Count > MaxLines) _lines.RemoveAt(0);
            _scroll = new Vector2(0f, float.MaxValue);
        }

        private void Execute(string raw)
        {
            string cmd = (raw ?? "").Trim();
            if (cmd.Length == 0) return;
            Print("> " + cmd);

            string[] parts = cmd.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;
            if (!string.Equals(parts[0], "pssh", StringComparison.OrdinalIgnoreCase))
            {
                Print("未知命令。输入 pssh help 查看命令。");
                return;
            }

            string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "help";
            switch (sub)
            {
                case "help":
                    Print(HelpText());
                    break;
                case "status":
                    Print("worldReady=" + WorldReady() + "  modDir=" + Paths.ModDir);
                    break;
                case "selftest":
                    Print("运行自检 ...");
                    Print("report: " + SelfTest.Run("all"));
                    break;
                case "check":
                {
                    var results = Storehand.Scripts.ScriptLoader.CheckAll();
                    foreach (string line in Storehand.Scripts.ScriptLoader.Describe(results)) Print(line);
                    break;
                }
                case "reload":
                    Print("blocks=" + Storehand.Scripts.ScriptRuntime.Load());
                    break;
                case "list":
                    foreach (string line in Storehand.Scripts.ScriptRuntime.DescribeBlocks()) Print(line);
                    break;
                case "run":
                {
                    int index;
                    if (parts.Length < 3 || !int.TryParse(parts[2], out index))
                    {
                        Print("用法: pssh run <块编号>（编号见 pssh list）");
                        break;
                    }
                    string summary;
                    Storehand.Scripts.ScriptRuntime.RunBlock(index, out summary);
                    Print("#" + index + " " + summary);
                    break;
                }
                case "fire":
                {
                    if (parts.Length < 3)
                    {
                        Print("用法: pssh fire <shutter_closed_late | nightly_services_late>");
                        break;
                    }
                    string error;
                    bool ok = Storehand.Scripts.ScriptRuntime.FireEvent(parts[2], out error);
                    Print(ok ? "已触发 " + parts[2] : "触发失败: " + error);
                    break;
                }
                default:
                    Print("未知命令: " + sub + "。输入 pssh help 查看命令。");
                    break;
            }
        }

        private static bool WorldReady()
        {
            try { return EmporiumEntry.Instance != null; } catch { return false; }
        }

        private static string HelpText()
        {
            return
                "pssh help            显示本帮助\n" +
                "pssh status          世界与路径状态\n" +
                "pssh selftest        运行全部自检并写报告\n" +
                "pssh check           编译 scripts/*.pssh 并列出诊断\n" +
                "pssh reload          重新加载脚本\n" +
                "pssh list            列出已加载的块（编号）\n" +
                "pssh run <n>         手动执行第 n 个块";
        }
    }
}
