using System;
using UnityEngine;

namespace Storehand.Game
{
    public sealed partial class StorehandDriver
    {
        private DateTime _lastRequestWrite = DateTime.MinValue;
        private DateTime _lastGraphRequestWrite = DateTime.MinValue;
        private bool _menuAutoTried;
        private bool _loadChecked;

        private void InitializeRequests()
        {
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
        }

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

        private void ProbeMenu()
        {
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
        }

        private void PollRequests()
        {
            PollRequest();
            PollGraphRequest();
        }

        private void LoadTestSlot()
        {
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
        }

        private void RunSelfTest()
        {
            ShLog.Info("self test report: " + SelfTest.RunRequested());
        }
    }
}
