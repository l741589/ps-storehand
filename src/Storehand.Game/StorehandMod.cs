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

        internal static void OnGameEvent(string name)
        {
            ShLog.Info("[event] " + name);
            try
            {
                Scripts.ScriptRuntime.HandleEvent(name);
            }
            catch (Exception e)
            {
                ShLog.Error("dispatch " + name, e);
            }
        }
    }
}
