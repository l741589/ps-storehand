using System;
using UnityEngine;

namespace Storehand.Game
{
    /// <summary>
    /// Persistent MonoBehaviour. Owns the console hotkey and waits for the world to become
    /// reachable before running the S0 report (mods load before a save is restored).
    /// </summary>
    public sealed class StorehandDriver : MonoBehaviour
    {
        private ConsoleWindow _console;
        private bool _s0Done;
        private float _nextProbe;
        private float _nextHookRetry;

        private void Awake()
        {
            _console = new ConsoleWindow();
            try
            {
                if (System.IO.File.Exists(Paths.RequestPath))
                    _lastRequestWrite = System.IO.File.GetLastWriteTimeUtc(Paths.RequestPath);
            }
            catch (Exception)
            {
                // ignore: request polling simply starts empty
            }
            ShLog.Info("driver awake");
        }

        /// <summary>Re-runs the self test when selftest.request is rewritten, without a restart.</summary>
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

        private bool _probeLogged;
        private DateTime _lastRequestWrite = DateTime.MinValue;

        private void Update()
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.I) && (_console == null || !_console.IsInputFocused))
                {
                    if (_console != null) _console.Toggle();
                }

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
                    PollRequest();
                    return;
                }
                if (Time.realtimeSinceStartup < _nextProbe) return;
                _nextProbe = Time.realtimeSinceStartup + 1f;

                if (!WorldReady()) return;

                _s0Done = true;
                if (StorehandMod.Bridge != null && StorehandMod.Bridge.SubscribedCount == 0)
                    StorehandMod.Bridge.Subscribe(StorehandMod.OnGameEvent);
                ShLog.Info("world ready; hooks=" + (StorehandMod.Bridge != null ? StorehandMod.Bridge.SubscribedCount : 0)
                           + " blocks=" + Scripts.ScriptRuntime.Load());
                string path = SelfTest.RunRequested();
                ShLog.Info("self test report: " + path);
            }
            catch (Exception e)
            {
                ShLog.Error("Update", e);
            }
        }

        private void OnGUI()
        {
            if (_console != null) _console.Draw();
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
