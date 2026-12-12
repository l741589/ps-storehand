namespace Storehand.Core
{
    /// <summary>
    /// Build identity shared by the pure core and the game layer. Having this in Core
    /// proves at runtime that the second assembly was resolved and loaded before use.
    /// </summary>
    public static class BuildInfo
    {
        public const string ModId = "storehand";
        public const string Version = "0.0.1";

        public static string Describe()
        {
            return ModId + " core " + Version;
        }
    }
}
