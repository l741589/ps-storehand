using System;
using UnityEngine;
using Storehand.Game;

namespace Storehand.Menu
{
    /// <summary>zh/en UI text. Game locale `zh*` selects Chinese; everything else English.</summary>
    internal static class MenuText
    {
        private static bool? _chinese;

        public static bool Chinese
        {
            get
            {
                if (_chinese.HasValue) return _chinese.Value;
                bool zh = false;
                try
                {
                    object locale = ModReflect.CallStatic("UnityEngine.Localization.Settings.LocalizationSettings", "get_SelectedLocale", null);
                    if (locale != null)
                    {
                        object identifier = ModReflect.Get(locale, "Identifier");
                        object code = identifier != null ? ModReflect.Get(identifier, "Code") : null;
                        zh = code is string && ((string)code).StartsWith("zh", StringComparison.OrdinalIgnoreCase);
                    }
                }
                catch (Exception)
                {
                    zh = Application.systemLanguage == SystemLanguage.Chinese ||
                         Application.systemLanguage == SystemLanguage.ChineseSimplified ||
                         Application.systemLanguage == SystemLanguage.ChineseTraditional;
                }
                _chinese = zh;
                return zh;
            }
        }

        public static void Invalidate()
        {
            _chinese = null;
        }

        private static string T(string zh, string en)
        {
            return Chinese ? zh : en;
        }

        public static string Title { get { return T("店伙计 · 脚本管理器", "Storehand · Script Manager"); } }
        public static string Subtitle { get { return T("管理当前存档的 .pssh 脚本", "Manage this save's .pssh scripts"); } }
        public static string OpenScriptManager { get { return T("打开脚本管理器", "Open Script Manager"); } }
        public static string New { get { return T("新建", "New"); } }
        public static string Refresh { get { return T("刷新", "Refresh"); } }
        public static string Save { get { return T("保存", "Save"); } }
        public static string Test { get { return T("测试", "Test"); } }
        public static string Delete { get { return T("删除", "Delete"); } }
        public static string Cancel { get { return T("取消", "Cancel"); } }
        public static string Discard { get { return T("放弃", "Discard"); } }
        public static string Ok { get { return T("知道了", "OK"); } }
        public static string Close { get { return T("关闭", "Close"); } }
        public static string NoSave { get { return T("请先载入存档", "Load a save first"); } }
        public static string NoScripts { get { return T("这个存档还没有脚本", "This save has no scripts yet"); } }
        public static string UnsavedTitle { get { return T("有未保存的修改", "Unsaved changes"); } }
        public static string UnsavedBody { get { return T("当前脚本有未保存的内容，要保存吗？", "Save changes to the current script?"); } }
        public static string DeleteTitle { get { return T("删除脚本", "Delete script"); } }
        public static string NewTitle { get { return T("新建脚本", "New script"); } }
        public static string NameLabel { get { return T("脚本名", "Script name"); } }
        public static string Create { get { return T("创建", "Create"); } }
        public static string TestErrorTitle { get { return T("无法测试：当前脚本有错误", "Cannot test: current script has errors"); } }
        public static string StatusReady { get { return T("就绪", "Ready"); } }
        public static string Saved { get { return T("已保存", "Saved"); } }
        public static string Deleted { get { return T("已删除", "Deleted"); } }
        public static string Refreshed { get { return T("已刷新", "Refreshed"); } }
        public static string ScriptsCount { get { return T("脚本", "Scripts"); } }
        public static string BlocksCount { get { return T("已加载块", "Blocks"); } }
        public static string Dirty { get { return T("* 未保存", "* unsaved"); } }
        public static string FolderHint { get { return T("存档侧脚本目录（可在游戏外复制）", "Save-slot script folder (copy files outside the game)"); } }
        public static string MigrationHint
        {
            get
            {
                return T(
                    "旧版脚本目录不再自动加载；如需继续使用旧脚本，请把它们复制到当前存档的脚本目录。",
                    "The old scripts folder is no longer loaded; copy old scripts into this save's script folder to keep using them.");
            }
        }

        public static string DeleteBody(string name)
        {
            return Chinese
                ? "确定删除脚本「" + name + "」？此操作不可撤销。"
                : "Delete script \"" + name + "\"? This cannot be undone.";
        }

        public static string TestResult(int blocks, int moved)
        {
            return Chinese
                ? "测试执行 " + blocks + " 块，搬动 " + moved + " 件"
                : "Test ran " + blocks + " blocks, moved " + moved;
        }

        public static string NoTestBlocks
        {
            get { return T("没有监听 test 的块", "No block listens to test"); }
        }

        public static string Errors(int count)
        {
            return Chinese ? "错误 " + count + " 个" : count + " error(s)";
        }

        public static string OpenHint(string keyName)
        {
            return Chinese ? "打开：" + keyName : "Open: " + keyName;
        }
    }
}
