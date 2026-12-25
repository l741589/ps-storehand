namespace Storehand.Menu
{
    internal static class MenuText
    {
        internal static string Get(string id) => Storehand.Scripts.ScriptTranslations.Text("ui/menu", id);
        internal static string Format(string id, params object[] args) => string.Format(Get(id), args);

        public static string Title => Get("Title");
        public static string Subtitle => Get("Subtitle");
        public static string OpenScriptManager => Get("OpenScriptManager");
        public static string New => Get("New");
        public static string Refresh => Get("Refresh");
        public static string LoadStatus => Get("LoadStatus");
        public static string Test => Get("Test");
        public static string Delete => Get("Delete");
        public static string Enable => Get("Enable");
        public static string Disable => Get("Disable");
        public static string Cancel => Get("Cancel");
        public static string Ok => Get("Ok");
        public static string Close => Get("Close");
        public static string NoSave => Get("NoSave");
        public static string NoScripts => Get("NoScripts");
        public static string DeleteTitle => Get("DeleteTitle");
        public static string NewTitle => Get("NewTitle");
        public static string NameLabel => Get("NameLabel");
        public static string Create => Get("Create");
        public static string TestErrorTitle => Get("TestErrorTitle");
        public static string CopyErrors => Get("CopyErrors");
        public static string ErrorsCopied => Get("ErrorsCopied");
        public static string CopyFailed => Get("CopyFailed");
        public static string StatusReady => Get("StatusReady");
        public static string Deleted => Get("Deleted");
        public static string Refreshed => Get("Refreshed");
        public static string ScriptsCount => Get("ScriptsCount");
        public static string BlocksCount => Get("BlocksCount");
        public static string FolderHint => Get("FolderHint");
        public static string MigrationHint => Get("MigrationHint");

        public static string NoTestBlocks => Get("NoTestBlocks");
        public static string DeleteBody(string name) => Format("DeleteBody", name);
        public static string TestResult(int blocks, int moved) => Format("TestResult", blocks, moved);
        public static string Errors(int count) => Format("Errors", count);
        public static string OpenHint(string keyName) => Format("OpenHint", keyName);
    }
}
