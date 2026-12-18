using System;
using UnityEngine;
using Storehand.Menu;

namespace Storehand.Game
{
    /// <summary>
    /// Persistent MonoBehaviour. Owns the script-manager hotkey and waits for the world to
    /// become reachable before loading scripts (mods load before a save is restored).
    /// </summary>
    public sealed class StorehandDriver : MonoBehaviour
    {
        private ScriptMenuWindow _menu;
        private bool _s0Done;
        private float _nextProbe;
        private float _nextHookRetry;
        private bool _probeLogged;
#if STOREHAND_DEV_BUILD
        private DateTime _lastRequestWrite = DateTime.MinValue;
        private DateTime _lastGraphRequestWrite = DateTime.MinValue;
        private bool _menuAutoTried;
        private bool _loadChecked;
#endif

        private void Awake()
        {
            _menu = new ScriptMenuWindow();
            KeyBindHook.EnsureRegistered();
#if STOREHAND_DEV_BUILD
            try
            {
                if (System.IO.File.Exists(Paths.RequestPath))
                    _lastRequestWrite = System.IO.File.GetLastWriteTimeUtc(Paths.RequestPath);
                if (System.IO.File.Exists(Paths.GraphRequestPath))
                    _lastGraphRequestWrite = System.IO.File.GetLastWriteTimeUtc(Paths.GraphRequestPath);
            }
            catch (Exception)
            {
                // ignore: request polling simply starts empty
            }
#endif
            ShLog.Info("driver awake");
        }

#if STOREHAND_DEV_BUILD
        /// <summary>Dev only: re-runs the self test when selftest.request is rewritten.</summary>
        private void PollRequest()
        {
            try
            {
                if (!System.IO.File.Exists(Paths.RequestPath)) return;
                DateTime stamp = System.IO.File.GetLastWriteTimeUtc(Paths.RequestPath);
                if (stamp == _lastRequestWrite) return;
                _lastRequestWrite = stamp;
                ShLog.Info("request changed, running self test");
                ShLog.Info("self test report: " + SelfTest.RunRequested());
            }
            catch (Exception e)
            {
                ShLog.Warn("poll request: " + e.Message);
            }
        }
        /// <summary>Dev only: graph dump when graphdump.request is rewritten.</summary>
        private void PollGraphRequest()
        {
            try
            {
                if (!System.IO.File.Exists(Paths.GraphRequestPath)) return;
                DateTime stamp = System.IO.File.GetLastWriteTimeUtc(Paths.GraphRequestPath);
                if (stamp == _lastGraphRequestWrite) return;
                _lastGraphRequestWrite = stamp;
                ShLog.Info("graph request changed, dumping runtime graph");
                ShLog.Info("[graph] " + GraphDump.RunRequested());
            }
            catch (Exception e)
            {
                ShLog.Warn("poll graph request: " + e.Message);
            }
        }
#endif

        private void Update()
        {
            try
            {
                if (_menu != null) _menu.Tick();
                if (_menu != null && !_menu.IsInputFocused && !_menu.HasDialog && KeyBindHook.OpenPressed())
                {
                    _menu.Toggle();
                }

#if STOREHAND_DEV_BUILD
                // Dev-only rendering probe: presence of Mods/Storehand/menu.open auto-opens once.
                if (!_menuAutoTried && _s0Done && Time.realtimeSinceStartup > 3f)
                {
                    _menuAutoTried = true;
                    try
                    {
                        string marker = System.IO.Path.Combine(Paths.ModDir, "menu.open");
                        if (System.IO.File.Exists(marker))
                        {
                            _menu.Open();
                            ShLog.Info("[menu] auto-open (dev marker)");
                        }
                    }
                    catch (Exception autoError)
                    {
                        ShLog.Warn("menu auto-open: " + autoError.Message);
                    }
                }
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
#if STOREHAND_DEV_BUILD
                    PollRequest();
                    PollGraphRequest();
#endif
                    return;
                }
                if (Time.realtimeSinceStartup < _nextProbe) return;
                _nextProbe = Time.realtimeSinceStartup + 1f;

#if STOREHAND_DEV_BUILD
                // Explicit one-shot development request. Never autoload on ordinary startup.
                if (!_loadChecked && !WorldReady() && Time.realtimeSinceStartup > 10f &&
                    MainMenuUIController.Instance != null)
                {
                    _loadChecked = true;
                    var marker = System.IO.Path.Combine(Paths.ResolveReportDir(), "load-slot.once");
                    if (System.IO.File.Exists(marker) && int.TryParse(System.IO.File.ReadAllText(marker), out int slot))
                    {
                        string file = "save_" + slot + ".es3";
                        if (System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, file)))
                        {
                            System.IO.File.Delete(marker);
                            NewGameData.Instance.saveSlot = slot;
                            NewGameData.Instance.saveFile = file;
                            ShLog.Info("selftest loading " + file);
                            MainMenuUIController.Instance.StartNewGameClick();
                        }
                    }
                }
#endif
                if (!WorldReady()) return;

                _s0Done = true;
                if (StorehandMod.Bridge != null && StorehandMod.Bridge.SubscribedCount == 0)
                    StorehandMod.Bridge.Subscribe(StorehandMod.OnGameEvent);
                ShLog.Info("world ready; hooks=" + (StorehandMod.Bridge != null ? StorehandMod.Bridge.SubscribedCount : 0)
                           + " blocks=" + Scripts.ScriptRuntime.Load());
#if STOREHAND_DEV_BUILD
                ShLog.Info("self test report: " + SelfTest.RunRequested());
#endif
            }
            catch (Exception e)
            {
                ShLog.Error("Update", e);
            }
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
