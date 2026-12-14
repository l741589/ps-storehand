#if STOREHAND_DEV_BUILD
namespace Storehand.Game
{
    /// <summary>
    /// Public static entry point for Quantum Console's built-in `call-static` command.
    /// Mods cannot register QC commands, but a built-in call-static can resolve this type:
    ///     call-static Storehand.Game.GraphConsole Run
    /// </summary>
    public static class GraphConsole
    {
        public static string Run()
        {
            return GraphDump.Run();
        }
    }
}
#endif
