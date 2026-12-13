using System;
using HarmonyLib;

namespace Storehand.Game
{
    /// <summary>
    /// Calls the script snapshot commit before every PlayerStore.SaveGame(), including
    /// saves made by other mods (e.g. the F5 quick-save mod) that do not fire
    /// OnGoingSleepLate. Harmony is game-provided; no extra capability is required.
    /// </summary>
    [HarmonyPatch(typeof(PlayerStore), "SaveGame")]
    internal static class SaveGamePatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                Scripts.ScriptStore.CommitForSave();
            }
            catch (Exception e)
            {
                ShLog.Error("script store SaveGame prefix", e);
            }
        }
    }
}
