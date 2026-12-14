#if STOREHAND_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

namespace Storehand.Game
{
    /// <summary>
    /// Dev-only runtime graph dump. Walks the live EmporiumEntry roots, the machinery
    /// panel rows (tabs) and every GameItem, and writes one JSON file. This is the exact
    /// parent/instance/tab information that the MCP bridge does not expose.
    ///
    /// Trigger: Storehand menu (I) → 导出运行时图, graphdump.request file,
    /// or Quantum Console built-in `call-static Storehand.Game.GraphConsole Run`.
    /// Output:   Mods/Storehand/graphdump.json (+ graphdump.request.done)
    /// </summary>
    internal static class GraphDump
    {
        private const int MaxDepth = 24;
        private const string OutputName = "graphdump.json";

        public static string OutputPath
        {
            get { return Path.Combine(Paths.ModDir, OutputName); }
        }

        public static string Run()
        {
            try
            {
                EmporiumEntry e = EmporiumEntry.Instance;
                if (e == null)
                {
                    ShLog.Warn("[graph] EmporiumEntry.Instance == null; load a save first");
                    return "not ready";
                }

                Dictionary<string, object> doc = new Dictionary<string, object>();
                doc["schemaVersion"] = 1;
                doc["generatedAt"] = DateTime.Now.ToString("o");
                doc["gameVersion"] = Application.version;
                doc["unityVersion"] = Application.unityVersion;
                doc["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                doc["saveSlot"] = SafeSaveSlot();
                doc["day"] = SafeDay();
                doc["storeState"] = SafeStoreState();
                doc["playerLocation"] = SafePlayerLocation();
                doc["isOutside"] = SafeIsOutside();
                doc["afterhourId"] = SafeAfterhourId();

                List<object> roots = new List<object>();
                EmporiumEntry entry = e;

                AddInventory(roots, "inv", "invElement", entry.invElement, "随身/背包主网格");
                AddInventory(roots, "back", "backInvinvElement", entry.backInvinvElement, "后仓柜台");
                AddInventory(roots, "back_counter", "backInvinvElementCounter", entry.backInvinvElementCounter, "无窗口；inventor 的 back 临时缓冲");
                AddInventory(roots, "front", "frontInvinvElement", entry.frontInvinvElement, "前台");
                AddInventory(roots, "showcase", "showcaseElement", entry.showcaseElement, "展示柜");
                AddInventory(roots, "hidden", "hiddenElement", entry.hiddenElement, "暗格");
                AddInventory(roots, "sold", "soldElement", entry.soldElement, "已售缓冲区；无玩家窗口");
                AddInventory(roots, "bazar_left", "bazarLeftinvElement", entry.bazarLeftinvElement, "24×4 网格；当前场景无入口");
                AddInventory(roots, "swap_buffer", "swapBufferElement", entry.swapBufferElement, "隐藏交换缓冲");

                AddFixture(roots, "doc", "docInvElement", entry.docInvElement, entry.dossier, "档案箱家具内部");
                AddFixture(roots, "trash", "trashInvElement", entry.trashInvElement, entry.trashcan, "垃圾桶家具内部；不是 trashcanInvElement");
                AddFixureInventory(roots, "trashcan", "trashcanInvElement", entry.trashcanInvElement, "读档后可能失效的引用；原样 dump");
                AddFixture(roots, "vending_machine", "vendingMachineElement", entry.vendingMachineElement, SlotItem(entry.vendingMachineElement), "自动售货机内部");
                AddFixture(roots, "vending_fountain", "vendingFountainElement", entry.vendingFountainElement, SlotItem(entry.vendingFountainElement), "自动售水机内部");
                AddFixture(roots, "faucet", "faucetElement", entry.faucetElement, SlotItem(entry.faucetElement), "水龙头家具");
                AddFixture(roots, "drain", "drainInvElement", entry.drainInvElement, SlotItem(entry.drainInvElement), "下水道家具");
                AddFixture(roots, "cassette_player", "cassettePlayerElement", entry.cassettePlayerElement, SlotItem(entry.cassettePlayerElement), "磁带机家具");

                AddAfterhour(roots, entry);
                doc["roots"] = roots;

                string json = JsonConvert.SerializeObject(doc, Formatting.Indented);
                string path = OutputPath;
                System.IO.Directory.CreateDirectory(Paths.ModDir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);

                string summary = "graphdump: roots=" + roots.Count + " -> " + path;
                ShLog.Info("[graph] " + summary);
                return summary;
            }
            catch (Exception ex)
            {
                ShLog.Error("[graph] dump failed", ex);
                return "failed: " + ex.Message;
            }
        }

        /// <summary>Run from a graphdump.request file; writes a .done marker.</summary>
        public static string RunRequested()
        {
            string result = Run();
            try
            {
                File.WriteAllText(Paths.GraphDonePath,
                    result + Environment.NewLine + DateTime.Now.ToString("o") + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                ShLog.Warn("[graph] write done marker: " + e.Message);
            }
            return result;
        }

        // ---------------------------------------------------------------- roots

        private static void AddInventory(List<object> roots, string name, string member,
            GameInventory inventory, string note)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["name"] = name;
            root["member"] = member;
            root["kind"] = "inventory";
            root["note"] = note;
            root["available"] = inventory != null;
            root["storage"] = inventory == null ? null : DumpInventory(inventory, 0, new HashSet<object>(ReferenceComparer.Instance));
            roots.Add(root);
        }

        private static void AddFixureInventory(List<object> roots, string name, string member,
            GameInventory inventory, string note)
        {
            AddInventory(roots, name, member, inventory, note);
        }

        private static void AddFixture(List<object> roots, string name, string member,
            GameInventory slot, GameItem fixture, string note)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["name"] = name;
            root["member"] = member;
            root["kind"] = "fixture";
            root["note"] = note;
            root["available"] = fixture != null || slot != null;
            root["fixture"] = fixture == null ? null : ItemSummary(fixture);
            root["slotType"] = slot == null ? null : slot.GetType().Name;
            PixelWindow window = fixture == null ? null : fixture.contentWindow;
            GraphNodeStorage child = window == null ? null : window.child;
            root["storage"] = child == null ? null : DumpElement(child, 1, new HashSet<object>(ReferenceComparer.Instance));
            roots.Add(root);
        }

        private static void AddAfterhour(List<object> roots, EmporiumEntry e)
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["name"] = "afterhours";
            root["member"] = "afterhourWindow";
            root["kind"] = "panels";
            root["note"] = "通宵区窗口的四个独立面板";
            root["available"] = e.afterhourInventory != null || e.afterhourPocketSlotInvLeft != null ||
                                 e.afterhourPocketSlotInvRight != null || e.afterhourPocketSlotInvBackpack != null;
            List<object> panels = new List<object>();
            panels.Add(Panel("ground", "地面", e.afterhourInventory));
            panels.Add(Panel("pocket1", "口袋 #1", e.afterhourPocketSlotInvLeft));
            panels.Add(Panel("backpack", "背包", e.afterhourPocketSlotInvBackpack));
            panels.Add(Panel("pocket2", "口袋 #2", e.afterhourPocketSlotInvRight));
            root["panels"] = panels;
            roots.Add(root);
        }

        private static Dictionary<string, object> Panel(string role, string label, GameInventory inventory)
        {
            Dictionary<string, object> panel = new Dictionary<string, object>();
            panel["role"] = role;
            panel["label"] = label;
            panel["hidden"] = false;
            panel["content"] = inventory == null ? null
                : DumpInventory(inventory, 1, new HashSet<object>(ReferenceComparer.Instance));
            return panel;
        }

        // --------------------------------------------------------------- nodes

        private static object DumpElement(GraphNodeStorage element, int depth, HashSet<object> seen)
        {
            if (element == null) return null;
            if (depth > MaxDepth) return new Dictionary<string, object> { { "kind", "depthLimit" }, { "type", element.GetType().Name } };
            if (element is MachineryPanelRow row) return DumpPanelRow(row, depth, seen);
            if (element is GameInventory inventory) return DumpInventory(inventory, depth, seen);
            if (element is GameItem gameItem) return DumpItem(gameItem, depth, seen);
            return new Dictionary<string, object>
            {
                { "kind", "element" },
                { "type", element.GetType().Name },
            };
        }

        /// <summary>Dump a panel content, including MachineryTabs (storage-bay tabs).</summary>
        private static object DumpPixel(PixelElement element, int depth, HashSet<object> seen)
        {
            if (element == null) return null;
            if (element is MachineryTabs tabs) return DumpTabs(tabs, depth, seen);
            if (element is GraphNodeStorage storage) return DumpElement(storage, depth, seen);
            if (element is GridPixelElement grid)
            {
                Dictionary<string, object> node = new Dictionary<string, object>();
                node["kind"] = "grid";
                node["type"] = element.GetType().Name;
                List<object> storages = new List<object>();
                HashSet<GraphNodeStorage> seenStorages = new HashSet<GraphNodeStorage>(ReferenceComparer.Instance);
                try
                {
                    if (grid.children != null)
                    {
                        for (int i = 0; i < grid.children.Count; i++)
                        {
                            GraphNodeStorage child = grid.children[i];
                            if (child == null || !seenStorages.Add(child)) continue;
                            storages.Add(DumpElement(child, depth + 1, seen));
                        }
                    }
                    List<GraphNodeStorage> linked = ModReflect.Get<List<GraphNodeStorage>>(grid, "linkedContainerStorage");
                    if (linked != null)
                    {
                        for (int i = 0; i < linked.Count; i++)
                        {
                            GraphNodeStorage child = linked[i];
                            if (child == null || !seenStorages.Add(child)) continue;
                            storages.Add(DumpElement(child, depth + 1, seen));
                        }
                    }
                    PixelElement[] childElements = ModReflect.Get<PixelElement[]>(grid, "childElements");
                    if (childElements != null)
                    {
                        for (int i = 0; i < childElements.Length; i++)
                        {
                            PixelElement child = childElements[i];
                            if (child == null) continue;
                            GameItem childItem = child as GameItem;
                            if (childItem != null) storages.Add(DumpItem(childItem, depth + 1, seen));
                            else storages.Add(DumpPixel(child, depth + 1, seen));
                        }
                    }
                }
                catch (Exception e) { node["collectError"] = e.Message; }
                node["storages"] = storages;
                return node;
            }
            if (element is MachineryContainer container)
            {
                Dictionary<string, object> node = new Dictionary<string, object>();
                node["kind"] = "machineryContainer";
                node["type"] = element.GetType().Name;
                List<object> storages = new List<object>();
                try
                {
                    List<GraphNodeStorage> collected = new List<GraphNodeStorage>();
                    container.CollectStorage(collected);
                    for (int i = 0; i < collected.Count; i++)
                        storages.Add(DumpElement(collected[i], depth + 1, seen));
                }
                catch (Exception e) { node["collectError"] = e.Message; }
                node["storages"] = storages;
                return node;
            }
            return new Dictionary<string, object>
            {
                { "kind", "element" },
                { "type", element.GetType().Name },
            };
        }

        private static object DumpTabs(MachineryTabs tabs, int depth, HashSet<object> seen)
        {
            if (tabs == null) return null;
            if (depth > MaxDepth) return new Dictionary<string, object> { { "kind", "depthLimit" }, { "type", "MachineryTabs" } };
            if (seen.Contains(tabs))
                return new Dictionary<string, object> { { "kind", "cycle" }, { "type", "MachineryTabs" } };
            seen.Add(tabs);

            Dictionary<string, object> node = new Dictionary<string, object>();
            node["kind"] = "tabs";
            node["type"] = tabs.GetType().Name;
            node["selected"] = SafeInt(delegate { return tabs.selected; });
            int count = SafeInt(delegate { return tabs.count; });
            node["count"] = count;
            List<object> list = new List<object>();
            for (int i = 0; i < count; i++)
            {
                Dictionary<string, object> tab = new Dictionary<string, object>();
                tab["index"] = i;
                tab["caption"] = SafeString(delegate { return tabs.GetCaption(i); });
                tab["selected"] = i == SafeInt(delegate { return tabs.selected; });
                PixelElement page = null;
                try { page = tabs.GetPage(i); } catch (Exception) { }
                if (page != null)
                {
                    tab["content"] = DumpPixel(page, depth + 1, seen);
                }
                else
                {
                    GameInventory inv = null;
                    try { inv = tabs.GetTabInventory(i); } catch (Exception) { }
                    tab["content"] = inv == null ? null : DumpInventory(inv, depth + 1, seen);
                }
                list.Add(tab);
            }
            node["tabs"] = list;
            return node;
        }

        private static object DumpInventory(GameInventory inventory, int depth, HashSet<object> seen)
        {
            if (inventory == null) return null;
            if (depth > MaxDepth) return new Dictionary<string, object> { { "kind", "depthLimit" }, { "type", inventory.GetType().Name } };
            if (seen.Contains(inventory))
                return new Dictionary<string, object> { { "kind", "cycle" }, { "type", inventory.GetType().Name } };
            seen.Add(inventory);

            Dictionary<string, object> node = new Dictionary<string, object>();
            node["kind"] = "inventory";
            node["type"] = inventory.GetType().Name;
            node["identifier"] = inventory.identifier;
            node["width"] = ShapeWidth(inventory);
            node["height"] = ShapeHeight(inventory);

            List<object> items = new List<object>();
            HashSet<GraphNodeStorage> itemContents = new HashSet<GraphNodeStorage>(ReferenceComparer.Instance);
            HashSet<int> directUids = new HashSet<int>();
            if (inventory.childItems != null)
            {
                for (int i = 0; i < inventory.childItems.Count; i++)
                {
                    GameItem item = inventory.childItems[i];
                    if (item != null) directUids.Add(item.uniqueId);
                    items.Add(DumpItem(item, depth + 1, seen));
                    if (item != null && item.contentWindow != null && item.contentWindow.child != null)
                        itemContents.Add(item.contentWindow.child);
                }
            }
            node["items"] = items;

            // Linked inventories that are not an item's content window (document archive,
            // storage panes, etc.). Skip GameItemElement views of direct items, which are
            // already represented by childItems. Already-dumped nodes become cycle markers.
            List<object> linked = new List<object>();
            try
            {
                if (inventory.children != null)
                {
                    for (int i = 0; i < inventory.children.Count; i++)
                    {
                        GraphNodeStorage child = inventory.children[i];
                        if (child == null || itemContents.Contains(child)) continue;
                        GameItem childItem = child as GameItem;
                        if (childItem != null && directUids.Contains(childItem.uniqueId)) continue;
                        linked.Add(DumpElement(child, depth + 1, seen));
                    }
                }
            }
            catch (Exception e) { node["linkedError"] = e.Message; }
            node["linkedStorages"] = linked;
            return node;
        }

        private static object DumpItem(GameItem item, int depth, HashSet<object> seen)
        {
            if (item == null) return null;
            if (depth > MaxDepth) return new Dictionary<string, object> { { "kind", "depthLimit" } };

            Dictionary<string, object> node = new Dictionary<string, object>();
            node["kind"] = "item";
            node["uid"] = item.uniqueId;
            node["id"] = item.identifier;
            node["name"] = SafeDisplayName(item);
            node["unitCount"] = item.unitCount;
            node["owned"] = SafeOwned(item);
            node["itemTypes"] = item.itemTypes == null ? new List<string>() : new List<string>(item.itemTypes);
            node["tags"] = DumpTags(item);

            PixelWindow window = item.contentWindow;
            GraphNodeStorage child = window == null ? null : window.child;
            node["content"] = child == null ? null : DumpElement(child, depth + 1, seen);

            // Mod UI items can own an inventory that is not their contentWindow.child
            // (e.g. Document Storage Plus' MemoArchiveItem). Only these known wrappers
            // expose extra storages; normal items are already covered by content.
            List<object> linked = new List<object>();
            if (item.GetType().Name == "MemoArchiveItem")
            {
                try
                {
                    List<GraphNodeStorage> ch = ModReflect.Get<List<GraphNodeStorage>>(item, "children");
                    if (ch != null)
                    {
                        for (int i = 0; i < ch.Count; i++)
                            linked.Add(ch[i] == null ? null : DumpElement(ch[i], depth + 1, seen));
                    }
                }
                catch (Exception e) { node["linkedError"] = e.Message; }
            }
            node["linkedStorages"] = linked;
            return node;
        }

        private static object DumpPanelRow(MachineryPanelRow row, int depth, HashSet<object> seen)
        {
            if (row == null) return null;
            if (depth > MaxDepth) return new Dictionary<string, object> { { "kind", "depthLimit" }, { "type", "MachineryPanelRow" } };
            if (seen.Contains(row))
                return new Dictionary<string, object> { { "kind", "cycle" }, { "type", "MachineryPanelRow" } };
            seen.Add(row);

            Dictionary<string, object> node = new Dictionary<string, object>();
            node["kind"] = "panelRow";
            node["type"] = row.GetType().Name;
            node["columns"] = SafeInt(delegate { return row.columns; });

            List<object> panels = new List<object>();
            try
            {
                if (row.Panels != null)
                {
                    for (int i = 0; i < row.Panels.Count; i++)
                    {
                        MachineryPanel panel = row.Panels[i];
                        if (panel == null) continue;
                        Dictionary<string, object> p = new Dictionary<string, object>();
                        p["index"] = i;
                        p["role"] = panel.role;
                        p["label"] = SafePanelLabel(panel);
                        p["hidden"] = SafeBool(delegate { return panel.isHidden; });
                        PixelElement content = panel.content;
                        p["contentType"] = content == null ? null : content.GetType().Name;
                        if (content == null)
                        {
                            GraphNodeStorage fallback = null;
                            try { fallback = row.GetStorage(i); }
                            catch (Exception) { fallback = null; }
                            p["content"] = fallback == null ? null : DumpElement(fallback, depth + 1, seen);
                        }
                        else
                        {
                            p["content"] = DumpPixel(content, depth + 1, seen);
                        }
                        panels.Add(p);
                    }
                }
            }
            catch (Exception e)
            {
                node["panelError"] = e.Message;
            }
            node["panels"] = panels;
            return node;
        }

        // -------------------------------------------------------------- helpers

        private static GameItem SlotItem(GameInventory inventory)
        {
            if (inventory == null || inventory.childItems == null || inventory.childItems.Count == 0)
                return null;
            return inventory.childItems[0];
        }

        private static Dictionary<string, object> ItemSummary(GameItem item)
        {
            if (item == null) return null;
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["uid"] = item.uniqueId;
            d["id"] = item.identifier;
            d["name"] = SafeDisplayName(item);
            d["unitCount"] = item.unitCount;
            return d;
        }

        private static List<object> DumpTags(GameItem item)
        {
            List<object> tags = new List<object>();
            try
            {
                TagSystem state = item.state;
                if (state == null || state.dict == null) return tags;
                foreach (KeyValuePair<string, TagState> pair in state.dict)
                {
                    TagState ts = pair.Value;
                    if (ts == null || !ts.IsEnabled()) continue;
                    Dictionary<string, object> t = new Dictionary<string, object>();
                    t["key"] = pair.Key;
                    string s = null;
                    try { s = ts.GetString(); } catch (Exception) { }
                    if (!string.IsNullOrEmpty(s)) t["string"] = s;
                    tags.Add(t);
                }
            }
            catch (Exception e)
            {
                ShLog.Warn("[graph] tags: " + e.Message);
            }
            return tags;
        }

        private static int ShapeWidth(GameInventory inventory)
        {
            try
            {
                GameGridInventory grid = inventory as GameGridInventory;
                if (grid != null && grid.inventoryShape != null) return grid.inventoryShape.width;
            }
            catch (Exception) { }
            return 0;
        }

        private static int ShapeHeight(GameInventory inventory)
        {
            try
            {
                GameGridInventory grid = inventory as GameGridInventory;
                if (grid != null && grid.inventoryShape != null) return grid.inventoryShape.height;
            }
            catch (Exception) { }
            return 0;
        }

        private static string SafePanelLabel(MachineryPanel panel)
        {
            try
            {
                if (panel.label == null) return null;
                return panel.label.GetText();
            }
            catch (Exception) { return null; }
        }

        private static string SafeDisplayName(GameItem item)
        {
            try { return item.GetDisplayName(true); }
            catch (Exception) { return item.identifier; }
        }

        private static bool SafeOwned(GameItem item)
        {
            try { return item.IsTag("IS_OWNED_TAG"); }
            catch (Exception) { return false; }
        }

        private static int SafeInt(Func<int> f)
        {
            try { return f(); } catch (Exception) { return 0; }
        }

        private static bool SafeBool(Func<bool> f)
        {
            try { return f(); } catch (Exception) { return false; }
        }

        private static string SafeString(Func<string> f)
        {
            try { return f(); } catch (Exception) { return ""; }
        }

        private static string SafeSaveSlot()
        {
            try
            {
                return NewGameData.Instance == null ? "-1" : NewGameData.Instance.saveSlot.ToString();
            }
            catch (Exception) { return "?"; }
        }

        private static string SafeDay()
        {
            try
            {
                return StoreStation.Instance == null ? "?" : StoreStation.Instance.dayCounter.ToString();
            }
            catch (Exception) { return "?"; }
        }

        private static string SafeStoreState()
        {
            try
            {
                return PlayerStore.Instance == null ? "?" : PlayerStore.Instance.storeState.ToString();
            }
            catch (Exception) { return "?"; }
        }

        private static string SafePlayerLocation()
        {
            try
            {
                return PlayerStore.Instance == null ? "?" : PlayerStore.Instance.playerLocation.ToString();
            }
            catch (Exception) { return "?"; }
        }

        private static string SafeIsOutside()
        {
            try
            {
                return MapUIManager.Instance != null && MapUIManager.Instance.IsOutside ? "true" : "false";
            }
            catch (Exception) { return "?"; }
        }

        private static string SafeAfterhourId()
        {
            try
            {
                return MapUIManager.Instance == null || MapUIManager.Instance.Current == null
                    ? ""
                    : MapUIManager.Instance.Current.Id;
            }
            catch (Exception) { return ""; }
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();

            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }
    }
}
#endif
