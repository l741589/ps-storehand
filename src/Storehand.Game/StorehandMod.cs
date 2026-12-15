using System;
using Storehand.Events;
using UnityEngine;

namespace Storehand.Game
{
    /// <summary>Native game MOD entry point. Loader calls Init, then OnEnable/OnDisable.</summary>
    public sealed class StorehandMod : IMod
    {
        internal static StorehandMod Instance;
        internal static ModManifest Manifest;
        internal static EventBridge Bridge;
        internal static bool SavePatchApplied;

        private GameObject _driver;

        public void Init(ModManifest manifest)
        {
            Manifest = manifest;
            Instance = this;
            ShLog.Info("Init " + Storehand.Core.BuildInfo.Describe() + " (manifest=" + (manifest != null ? manifest.ID : "null") + ")");
        }

        public void OnEnable()
        {
            try
            {
                if (_driver == null)
                {
                    _driver = new GameObject("Storehand.Driver");
                    UnityEngine.Object.DontDestroyOnLoad(_driver);
                    _driver.AddComponent<StorehandDriver>();
                }
                if (Bridge == null) Bridge = new EventBridge();
                Bridge.Subscribe(OnGameEvent);
                // Harmony attributes are applied by the game's mod loader
                // (owner "mod.storehand"); do not PatchAll here or the prefix runs twice.
                SavePatchApplied = true;
                ShLog.Info("OnEnable (hooks=" + Bridge.SubscribedCount + ")");
            }
            catch (Exception e)
            {
                ShLog.Error("OnEnable", e);
            }
        }

        public void OnDisable()
        {
            try
            {
                SavePatchApplied = false;
                if (Bridge != null) ShLog.Info("OnDisable (unhooked=" + Bridge.Unsubscribe() + ")");
                if (_driver != null)
                {
                    UnityEngine.Object.Destroy(_driver);
                    _driver = null;
                }
            }
            catch (Exception e)
            {
                ShLog.Error("OnDisable", e);
            }
        }

        internal static void OnGameEvent(string name, string locationId)
        {
            if (string.Equals(name, "OnGameLoadedInit", StringComparison.Ordinal) ||
                string.Equals(name, "OnNewGameStarted", StringComparison.Ordinal))
            {
                Scripts.ScriptStore.ResetForLoad();
            }

            ShLog.Info("[event] " + name + (string.IsNullOrEmpty(locationId) ? "" : " location=" + locationId));
            // Only the ten script-facing hooks reach ScriptRuntime. Internal lifecycle hooks
            // (OnGameLoadedInit / OnNewGameStarted / OnGoingSleepLate) stay storage-only.
            if (EventBridge.IsScriptHook(name))
            {
                try
                {
                    Scripts.ScriptRuntime.HandleEvent(new GameEvent(name, locationId));
                }
                catch (Exception e)
                {
                    ShLog.Error("dispatch " + name, e);
                }
            }

            try
            {
                if (!SavePatchApplied && string.Equals(name, "OnGoingSleepLate", StringComparison.Ordinal))
                {
                    // Fallback for environments where the SaveGame patch is unavailable.
                    Scripts.ScriptStore.CommitForSave();
                }
                else if (string.Equals(name, "OnWakingUpLate", StringComparison.Ordinal))
                {
                    Scripts.ScriptStore.CleanupAfterSave();
                }
            }
            catch (Exception e)
            {
                ShLog.Error("script storage " + name, e);
            }
        }
    }
}
