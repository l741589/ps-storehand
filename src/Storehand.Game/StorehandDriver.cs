using System;
using UnityEngine;
using Storehand.Menu;

namespace Storehand.Game
{
    /// <summary>
    /// Persistent MonoBehaviour. Owns the script-manager hotkey and waits for the world to
    /// become reachable before loading scripts (mods load before a save is restored).
    /// </summary>
    public sealed partial class StorehandDriver : MonoBehaviour
    {
        private ScriptMenuWindow _menu;
        private bool _s0Done;
        private float _nextProbe;
        private float _nextHookRetry;
        private bool _probeLogged;

        private void Awake()
        {
            _menu = new ScriptMenuWindow();
            KeyBindHook.EnsureRegistered();
#if STOREHAND_DEV_BUILD
            InitializeRequests();
#endif
            ShLog.Info("driver awake");
        }


        private void Update()
        {
            try
            {
                bool menuWasOpen = _menu != null && _menu.IsOpen;
                if (_menu != null) _menu.Tick();
                if (_menu != null && !_menu.IsInputFocused && !_menu.HasDialog && KeyBindHook.OpenPressed())
                {
                    menuWasOpen = true;
                    _menu.Toggle();
                }

#if STOREHAND_DEV_BUILD
                ProbeMenu();
#endif

                // ModHook may not exist yet when OnEnable runs; keep retrying cheaply.
                if (!_probeLogged && Time.realtimeSinceStartup > 1f)
                {
                    _probeLogged = true;
                    ShLog.Info("hook probe: " + Storehand.Events.EventBridge.Probe());
                }
                if (StorehandMod.Bridge != null && StorehandMod.Bridge.SubscribedCount == 0 &&
                    Time.realtimeSinceStartup >= _nextHookRetry)
                {
                    _nextHookRetry = Time.realtimeSinceStartup + 2f;
                    int hooked = StorehandMod.Bridge.Subscribe(StorehandMod.OnGameEvent);
                    if (hooked > 0) ShLog.Info("hooks subscribed: " + hooked);
                }

                if (_s0Done)
                {
                    Scripts.ScriptRuntime.Keys?.Tick(menuWasOpen || _menu == null || _menu.IsOpen ||
                        _menu.HasDialog || _menu.IsInputFocused);
#if STOREHAND_DEV_BUILD
                    PollRequests();
#endif
                    return;
                }
                if (Time.realtimeSinceStartup < _nextProbe) return;
                _nextProbe = Time.realtimeSinceStartup + 1f;

#if STOREHAND_DEV_BUILD
                LoadTestSlot();
#endif
                if (!WorldReady()) return;

                _s0Done = true;
                if (StorehandMod.Bridge != null && StorehandMod.Bridge.SubscribedCount == 0)
                    StorehandMod.Bridge.Subscribe(StorehandMod.OnGameEvent);
                ShLog.Info("world ready; hooks=" + (StorehandMod.Bridge != null ? StorehandMod.Bridge.SubscribedCount : 0)
                           + " blocks=" + Scripts.ScriptRuntime.Load());
#if STOREHAND_DEV_BUILD
                RunSelfTest();
#endif
            }
            catch (Exception e)
            {
                ShLog.Error("Update", e);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Scripts.ScriptRuntime.Keys?.Reset();
        }

        private void OnGUI()
        {
            if (_menu != null) _menu.Draw();
        }

        private static bool WorldReady()
        {
            try
            {
                return EmporiumEntry.Instance != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
