#if STOREHAND_DEV_BUILD
using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Select;
using Storehand.Providers;

namespace Storehand.Game
{
    internal static partial class SelfTest
    {
        private static SuiteResult RunRoots()
        {
            var suite = new SuiteResult { Name = "roots" };
            var selector = new Selector();
            void Check(string id, bool ok, string detail) => Add(suite, ok ? Ok(id, detail) : No(id, detail));
            List<GameInventory> Resolve(string root, string pane = null) =>
                selector.ResolveAddresses(new[] { new Addr { Name = NameSpec.Bare(root), Pane = pane } }, null);
            Check("R01", RootRegistry.Match("unknown", null).Length == 0 &&
                RootRegistry.Match("store", "unknown").Length == 0, "unmatched scenes");
            Check("R02", Array.IndexOf(RootRegistry.Match("store", "open"), "front") >= 0 &&
                Array.IndexOf(RootRegistry.Match("store", "closed"), "front") < 0, "store phases");
            foreach (string location in new[] { "inventor", "commissary", "dumping_ground" })
            {
                var keys = RootRegistry.Match(location, null);
                Check(location, Array.IndexOf(keys, "inv") < 0 && Array.IndexOf(keys, "backpack_slot") >= 0 &&
                    (Array.IndexOf(keys, "counter") >= 0) == (location == "inventor"), "config");
            }
            var roots = selector.DefaultRoots();
            Check("R03", selector.Active && roots.Count > 0 && !roots.Contains(EmporiumEntry.Instance.soldElement),
                  "defaults=" + roots.Count + " state=" + PlayerStore.Instance.storeState);
            Check("R04", RootNames.TryResolve("柜台", out var name) && name == "counter", "aliases");
            var tabs = new MachineryTabs();
            tabs.AddTab("第1页", new GameGridInventory(2, 2));
            var page = new Selector.Panel { Index = 0, Tabs = tabs };
            Check("TAB1", page.Matches("第1页", null) && page.Matches("0", null) &&
                page.Matches("*", null) && !page.Matches("第2页", null) &&
                !new Selector.Panel().Matches("第1页", null), "tab caption and index");
            tabs.SetCaption(0, "冷藏区");
            Check("TAB2", !page.Matches("第1页", null) && page.Matches("chill", null, "冷藏区"),
                "renamed caption retains original spelling");
            tabs.SetCaption(0, "1");
            Check("TAB3", !page.Matches("1", null) && page.Matches("1", null, "1", true),
                "quoted numeric caption");
            tabs.SetCaption(0, "幼鼠区");
            var first = new Selector.Panel();
            var second = new Selector.Panel();
            var peer = new Selector.Panel { Index = 0, Tabs = tabs };
            var layer = new List<Selector.Panel> { first, second };
            first.Children.Add(page);
            second.Children.Add(peer);
            List<Selector.Panel> FindTabs(bool deep) => new List<Selector.Panel>(
                Selector.MatchingPanels(layer, "幼鼠区", null, "幼鼠区", false, deep));
            var matches = FindTabs(true);
            Check("TAB4", FindTabs(false).Count == 0 && matches.Count == 2 &&
                matches[0] == page && matches[1] == peer, "all peers in structural order");
            second.Tabs = tabs;
            matches = FindTabs(true);
            Check("TAB5", matches.Count == 1 && matches[0] == second, "shallow match shadows deeper siblings");
            if (Resolve("inv").Count == 0) return suite;
            foreach (string nameKey in new[] { "doc", "trashbin" })
            {
                var slots = Resolve(nameKey + "_slot");
                var inside = Resolve(nameKey);
                Check(nameKey, slots.Count == 1 && !roots.Contains(slots[0]) && inside.Count == 1 &&
                    roots.Contains(inside[0]) && inside[0] == Selector.InventoryOf(slots[0].childItems[0]),
                    "slots=" + slots.Count + " inventories=" + inside.Count);
            }
            Check("R05", Resolve("backpack_slot").Count == 0 && Resolve("ground").Count == 0 &&
                Resolve("counter").Count == 1 + Resolve("front").Count, "counter and outdoor isolation");
            var cassette = Resolve("cassette_player");
            var storage = Resolve("cassette_player", "storage");
            var tape = Resolve("cassette_player", "cassette");
            Check("R06", cassette.Count == 2 && storage.Count == 1 && tape.Count == 1 &&
                storage[0] != tape[0] && cassette.Contains(storage[0]) && cassette.Contains(tape[0]) &&
                Resolve("cassette_player", "volume").Count == 0, "cassette inventories=" + cassette.Count);
            selector.BindScene(RootRegistry.Match("store", "open"));
            Check("R08", Resolve("front").Count == 1 && Resolve("counter").Count == 2 &&
                Resolve("vending_machine", "inventory").Count == 1 &&
                Resolve("vending_machine", "control").Count == 0 &&
                Resolve("vending_fountain", "pure_water").Count == 1, "open config on live fixtures");
            selector.BindScene(RootRegistry.Match("inventor", null));
            Check("R09", Resolve("inv").Count == 0 && Resolve("ground").Count == 1 &&
                Resolve("counter").Count == 2 && Resolve("backpack_slot").Count == 1, "inventor binding only");
            selector.BindScene(RootRegistry.Match("unknown", null));
            Check("R10", Resolve("default").Count == 0 && Resolve("doc_slot").Count == 0 &&
                Resolve("inv").Count == 0 && selector.AllLiveItemsGraph().Count == 0, "empty binding");
            selector.RebuildRoots();
            int stuck = 0, removable = 0;
            foreach (var sample in selector.AllLiveItemsGraph(32, 10000))
            {
                if (!sample.IsTag("MODULE_STUCK_TAG")) continue;
                stuck++;
                if (Mover.CanTake(sample)) removable++;
            }
            Add(suite, stuck == 0 ? Skip("R11", "no stuck modules") : removable == 0 ?
                Ok("R11", "blocked=" + stuck) : No("R11", "removable=" + removable));
            var compiled = new Compiler().Compile("on test do\n within ground do\n take 1 * from inv\n end\n take 1 * from inv\nend", "roots.pssh");
            if (!compiled.Success) Add(suite, No("R07", compiled.Diagnostics[0].Message));
            else
            {
                var run = new BlockExecutor.TestRunner(selector, new Mover(), FieldRegistryFactory.Registry).Run(compiled.ValidBlocks()[0]);
                Check("R07", run.Stats.SkippedStatements == 1 && run.Stats.Taken == 1 && run.Stats.Failed == 0,
                    run.Stats.Summary + " " + run.Error);
            }
            return suite;
        }

        private static void TestMachineRoute(SuiteResult suite)
        {
            var selector = new Selector();
            var machine = selector.Fixture("cassette_player");
            var panels = Selector.PanesOf(machine, "storage");
            var back = EmporiumEntry.Instance.backInvinvElement;
            if (panels.Count != 1 || back == null) { Add(suite, Skip("RM3", "no storage")); return; }
            var home = panels[0];
            var mover = new Mover();
            foreach (var item in home.childItems)
            {
                if (item.uniqueId <= 0 || item.unitCount != 1 || !Mover.CanTake(item) ||
                    back.TryFindOneValidInventorySlot(item)?.inventory != back) continue;
                string key = "`" + item.uniqueId + "`";
                var compiler = new Compiler();
                var move = compiler.Compile("on test do\n take " + key + " from cassette_player::storage to back\nend", "machine.pssh");
                var put = compiler.Compile("on test do\n take " + key + " from back\n put to cassette_player\nend", "machine.pssh");
                if (!move.Success || !put.Success) { Add(suite, No("RM3", "compile")); return; }
                var executor = new BlockExecutor.TestRunner(selector, mover, FieldRegistryFactory.Registry);
                try
                {
                    var run = executor.Run(move.ValidBlocks()[0]);
                    if (item.parentInventory != back) { Add(suite, No("RM3", "take: " + run.Stats.Summary + run.Error)); return; }
                    var expected = machine.TryFindOneValidInventorySlot(item)?.inventory;
                    run = executor.Run(put.ValidBlocks()[0]);
                    Add(suite, expected != null && item.parentInventory == expected && run.Stats.Moved == 1
                        ? Ok("RM3", "explicit pane -> back -> native route")
                        : No("RM3", "put: " + run.Stats.Summary + run.Error));
                }
                finally
                {
                    if (item.parentInventory != home && !mover.TryMove(item, home, out var reason))
                        Add(suite, No("RM4", "restore: " + reason));
                }
                return;
            }
            Add(suite, Skip("RM3", "no movable cassette"));
        }

        private static SuiteResult RunRootMove(int expected)
        {
            var suite = new SuiteResult { Name = "rootmove" };
            if (NewGameData.Instance == null || NewGameData.Instance.saveSlot != expected ||
                !new Selector().Roots.ContainsKey("inv"))
            {
                Add(suite, Skip("RM", "slot or scene mismatch"));
                return suite;
            }
            TestMachineRoute(suite);
            var entry = EmporiumEntry.Instance;
            var inv = entry.invElement;
            var back = entry.backInvinvElement;
            var mover = new Mover();
            foreach (var item in inv.childItems)
            {
                if (!Mover.CanTake(item) || item.unitCount != 1 || item.contentWindow != null ||
                    item.IsTag("PINNED_TAG") || back.TryFindOneValidInventorySlot(item)?.inventory != back) continue;
                string reason;
                if (back.IsInsertLocked() || back.IsRemoveLocked()) continue;
                back.LockInv();
                try
                {
                    bool refused = !mover.TryMove(item, back, out _) &&
                        !mover.TryMoveToCell(item, back, 0, 0, 0, false, out _) && item.parentInventory == inv;
                    Add(suite, refused ? Ok("RM1", "insert lock") : No("RM1", "insert lock ignored"));
                    if (!refused) return suite;
                }
                finally { back.UnlockInv(); }
                bool moved = mover.TryMove(item, back, out reason) && item.parentInventory == back;
                if (moved)
                {
                    back.LockInv();
                    try
                    {
                        bool blocked = !Mover.CanTake(item) && !mover.TryMove(item, inv, out _) && item.parentInventory == back;
                        Add(suite, blocked ? Ok("RM2", "remove lock") : No("RM2", "remove lock ignored"));
                    }
                    finally { back.UnlockInv(); }
                }
                bool restored = moved && mover.TryMove(item, inv, out reason) && item.parentInventory == inv;
                Add(suite, restored ? Ok("RM", "inv -> back -> inv") : No("RM", "moved=" + moved + " " + reason));
                return suite;
            }
            Add(suite, Skip("RM", "no single item"));
            return suite;
        }
    }
}
#endif
