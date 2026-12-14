using System;
using System.Collections.Generic;
using Storehand.Core.Select;
using Storehand.Game;
using RootNames = Storehand.Core.Lang.RootNames;

namespace Storehand.Select
{
    /// <summary>
    /// Read-only selector: resolves addresses to inventories, enumerates items and matches
    /// name specs. Deliberately independent from parsing and from block execution.
    /// </summary>
    public sealed class Selector
    {
        private readonly Dictionary<string, GameInventory> _roots = new Dictionary<string, GameInventory>();
        private readonly Dictionary<string, BareKind> _bareKinds = new Dictionary<string, BareKind>();

        private enum BareKind
        {
            Id,
            Display,
            Type,
            Tag,
            Flag
        }

        public Selector()
        {
            RebuildRoots();
        }

        private string[] _scene = new string[0];
        private readonly Dictionary<string, GameInventory> _slots = new Dictionary<string, GameInventory>();

        public IReadOnlyDictionary<string, GameInventory> Roots => _roots;
        public bool Active => _scene.Length != 0;

        public void RebuildRoots() => BindScene(RootRegistry.Current());

        internal void BindScene(string[] scene)
        {
            _bareKinds.Clear();
            _roots.Clear();
            _slots.Clear();
            _scene = scene;
            if (!Active) return;
            var e = EmporiumEntry.Instance;
            foreach (string name in _scene)
            {
                switch (name)
                {
                    case "inv": Add(name, e.invElement); break;
                    case "back": Add(name, e.backInvinvElement); break;
                    case "front": Add(name, e.frontInvinvElement); break;
                    case "showcase": Add(name, e.showcaseElement); break;
                    case "hidden": Add(name, e.hiddenElement); break;
                    case "ground": Add(name, e.afterhourInventory); break;
                    case "pocket1": Add(name, e.afterhourPocketSlotInvLeft); break;
                    case "pocket2": Add(name, e.afterhourPocketSlotInvRight); break;
                    case "backpack_slot": Add(name, e.afterhourPocketSlotInvBackpack); break;
                    case "doc": _slots[name] = e.docInvElement; break;
                    case "trashbin": _slots[name] = e.trashInvElement; break;
                    case "vending_machine": _slots[name] = e.vendingMachineElement; break;
                    case "vending_fountain": _slots[name] = e.vendingFountainElement; break;
                    case "cassette_player": _slots[name] = e.cassettePlayerElement; break;
                    case "faucet": _slots[name] = e.faucetElement; break;
                    case "drain": _slots[name] = e.drainInvElement; break;
                }
            }
        }

        private void Add(string name, GameInventory inventory)
        {
            if (inventory != null) _roots[name] = inventory;
        }

        internal GameItem Fixture(string name)
        {
            if (name == null || !_slots.TryGetValue(name, out var slot) || slot?.childItems == null ||
                slot.childItems.Count == 0) return null;
            return slot.childItems[0];
        }

        internal static bool Owned(GameItem item) => item != null && item.IsTag("IS_OWNED_TAG");

        private List<GameInventory> Root(string name, string pane = null)
        {
            var result = new List<GameInventory>();
            if (!Active) return result;
            if (name == "default") return DefaultRoots();
            if (name == "backpack") return Backpacks();
            if (name == "counter")
            {
                AddUnique(result, Root("back"));
                AddUnique(result, Root("front"));
            }
            else if (_roots.TryGetValue(name, out var direct)) result.Add(direct);
            else if (RootNames.Hidden(name))
            {
                if (_slots.TryGetValue(name.Substring(0, name.Length - 5), out var slot) && slot != null)
                    result.Add(slot);
            }
            else if (name != "faucet" && name != "drain")
                AddUnique(result, PanesOf(Fixture(name), pane));
            return result;
        }

        private List<GameInventory> BaseRoots()
        {
            var result = new List<GameInventory>();
            foreach (string name in _scene)
                if (name != "backpack" && name != "default") AddUnique(result, Root(name));
            return result;
        }

        private List<GameInventory> Backpacks()
        {
            var result = new List<GameInventory>();
            var roots = Root("backpack_slot");
            AddUnique(roots, BaseRoots());
            var seen = new HashSet<GameInventory>();
            foreach (var inventory in roots) FindBags(inventory, seen, result, 0);
            return result;
        }

        private static void FindBags(GameInventory inventory, HashSet<GameInventory> seen,
                                     List<GameInventory> result, int depth)
        {
            if (inventory == null || depth > 32 || !seen.Add(inventory) || inventory.childItems == null) return;
            foreach (var item in inventory.childItems)
            {
                if (!Owned(item) || item.contentWindow == null) continue;
                var children = PanesOf(item, null);
                if (item.IsTag("BACKPACK_TAG")) AddUnique(result, children);
                foreach (var child in children) FindBags(child, seen, result, depth + 1);
            }
        }

        // ---------------------------------------------------------- resolve

        public List<GameInventory> Resolve(AddressSpec[] addresses, List<string> unresolved)
        {
            var result = new List<GameInventory>();
            if (addresses == null) return result;
            foreach (AddressSpec address in addresses)
            {
                if (address?.Name == null) continue;
                var addr = new Storehand.Core.Lang.Addr { Name = address.Name, Pane = address.Pane };
                var found = ResolveAddresses(new[] { addr }, null);
                if (found.Count == 0 && !(address.Name.Kind == NameKind.Bare &&
                    RootNames.TryResolve(address.Name.Text, out _)))
                    unresolved?.Add(RootNames.Redact(Describe(address.Name)));
                AddUnique(result, found);
            }
            return result;
        }

        /// <summary>Items matched by a name, used by pane addressing and liquid lookups.</summary>
        public List<GameItem> ResolveItems(NameSpec spec)
        {
            var result = new List<GameItem>();
            if (spec == null) return result;
            List<GameItem> pool = AllLiveItemsGraph();
            for (int i = 0; i < pool.Count; i++)
            {
                GameItem item = pool[i];
                if (item == null) continue;
                switch (spec.Kind)
                {
                    case NameKind.Backtick:
                        if (spec.IsUid)
                        {
                            int uid;
                            if (int.TryParse(spec.Text, out uid) && item.uniqueId == uid) result.Add(item);
                        }
                        else if (item.identifier == spec.Text)
                        {
                            result.Add(item);
                        }
                        break;
                    default:
                        if (MatchesName(item, spec)) result.Add(item);
                        break;
                }
            }
            return result;
        }

        private static bool MatchesName(GameItem item, NameSpec spec)
        {
            if (item == null || spec == null || spec.Text == null) return false;
            if (spec.Kind == NameKind.Any) return true;
            if (spec.Kind == NameKind.Quoted)
            {
                return string.Equals(DisplayName(item), spec.Text, StringComparison.Ordinal);
            }
            if (string.Equals(item.identifier, spec.Text, StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(DisplayName(item), spec.Text, StringComparison.Ordinal);
        }

        /// <summary>
        /// Expands one pane name of a container item. Machinery items expose a panel row whose
        /// panels carry a role (`chill` / `freeze`) and the inventory they show.
        /// </summary>
        internal static List<GameInventory> PanesOf(GameItem item, string pane)
        {
            var result = new List<GameInventory>();
            if (item == null || item.contentWindow == null) return result;
            var child = item.contentWindow.childElement;
            if (child is MachineryPanelRow row)
            {
                var panels = row.Panels;
                if (panels == null) return result;
                for (int i = 0; i < panels.Count; i++)
                {
                    var panel = panels[i];
                    if (panel == null) continue;
                    if (!string.IsNullOrEmpty(pane) && !MatchesPane(pane, i, panel.role) &&
                        (panel.label == null || panel.label.GetText() != pane)) continue;
                    if (panel.content != null) AddPanel(result, panel.content);
                    else if (row.GetStorage(i) is GameInventory inv) AddUnique(result, new[] { inv });
                }
            }
            else if (string.IsNullOrEmpty(pane) || MatchesPane(pane, 0, null))
                AddPanel(result, child);
            return result;
        }

        private static void AddPanel(List<GameInventory> result, PixelElement content)
        {
            if (content is GameInventory inventory)
            {
                if (!result.Contains(inventory)) result.Add(inventory);
            }
            else if (content is MachineryTabs tabs)
            {
                for (int i = 0; i < tabs.count; i++)
                {
                    var tab = tabs.GetTabInventory(i);
                    if (tab != null && !result.Contains(tab)) result.Add(tab);
                }
            }
            else if (content is MachineryContainer container)
            {
                var nodes = new List<GraphNodeStorage>();
                container.CollectStorage(nodes);
                foreach (var node in nodes)
                    if (node is GameInventory inv && !result.Contains(inv)) result.Add(inv);
            }
        }

        private static bool MatchesPane(string pane, int index, string role)
        {
            if (string.Equals(pane, index.ToString(), StringComparison.Ordinal)) return true;
            if (!string.IsNullOrEmpty(role) && string.Equals(pane, role, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public List<GameInventory> ResolveName(NameSpec spec)
        {
            var result = new List<GameInventory>();
            if (spec == null) return result;
            if (spec.Kind == NameKind.Bare && RootNames.TryResolve(spec.Text, out string root))
                return Root(root);
            if (spec.Kind == NameKind.Any) AddUnique(result, BaseRoots());
            if (spec.Kind == NameKind.Bare && !TryResolveBare(spec.Text, out _)) return result;
            foreach (GameItem item in AllLiveItemsGraph())
            {
                if (Matches(item, spec))
                    AddUnique(result, PanesOf(item, null));
            }
            return result;
        }

        // ------------------------------------------------------------- pick

        public void SortItems(List<GameItem> items, SortSpec sort)
        {
            if (items == null) return;
            items.Sort((a, b) => Compare(a, b, sort));
        }

        public List<GameItem> Pick(IReadOnlyList<GameInventory> scope, NameSpec[] names, SortSpec sort, int? count)
        {
            var matches = new List<GameItem>();
            var seen = new HashSet<int>();
            if (scope == null) return matches;

            foreach (GameInventory inventory in scope)
            {
                if (inventory == null || inventory.childItems == null) continue;
                for (int i = 0; i < inventory.childItems.Count; i++)
                {
                    GameItem item = inventory.childItems[i];
                    if (!Owned(item) || !seen.Add(item.uniqueId)) continue;
                    if (MatchesAny(item, names)) matches.Add(item);
                }
            }

            matches.Sort((a, b) => Compare(a, b, sort));
            if (count.HasValue && count.Value >= 0 && matches.Count > count.Value)
                matches.RemoveRange(count.Value, matches.Count - count.Value);
            return matches;
        }

        public int CountMatches(GameInventory inventory, NameSpec[] names)
        {
            return Pick(inventory != null ? new List<GameInventory> { inventory } : new List<GameInventory>(), names, SortSpec.Default, null).Count;
        }

        // ---------------------------------------------------------- matching

        public bool MatchesAny(GameItem item, NameSpec[] names)
        {
            if (names == null || names.Length == 0) return true;
            for (int i = 0; i < names.Length; i++)
            {
                if (Matches(item, names[i])) return true;
            }
            return false;
        }

        public bool Matches(GameItem item, NameSpec spec)
        {
            if (item == null || spec == null) return false;

            if (spec.Modifiers != null)
            {
                for (int i = 0; i < spec.Modifiers.Length; i++)
                {
                    if (!MatchesModifier(item, spec.Modifiers[i])) return false;
                }
            }
            return MatchesCore(item, spec);
        }

        private bool MatchesModifier(GameItem item, Modifier modifier)
        {
            switch (modifier.Kind)
            {
                case ModifierKind.Tag:
                    return item.IsTag(modifier.Value);
                case ModifierKind.Type:
                    return item.IsGameItemType(modifier.Value) || HasType(item, modifier.Value);
                case ModifierKind.Category:
                    return MatchesCategory(item, modifier.Value);
                default:
                    return false;
            }
        }

        /// <summary>
        /// `.分类` names are localized in the spec; the game does not expose a category
        /// table, so resolve the documented Chinese examples to the game's type/tag ids.
        /// A category matches when the item has that type or that tag.
        /// </summary>
        private static readonly Dictionary<string, string> CategoryAliases =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "食物", "FOOD" },
                { "食品", "FOOD" },
                { "医疗品", "MEDICAL" },
                { "医疗", "MEDICAL" },
                { "日用品", "HOUSEHOLD_GOOD" },
                { "材料", "MATERIAL" },
                { "武器", "WEAPON" },
                { "化学品", "SUBSTANCE" },
                { "奢侈品", "LUXURY_ITEM" },
                { "水", "WATER" },
                { "工具", "TOOL" },
                { "文件", "DOCUMENT" },
                { "种子", "SEED" }
            };

        private bool MatchesCategory(GameItem item, string category)
        {
            if (item == null || string.IsNullOrEmpty(category)) return false;
            string key = category;
            string alias;
            if (CategoryAliases.TryGetValue(category, out alias)) key = alias;
            if (item.IsGameItemType(key) || item.IsTag(key)) return true;
            string upper = key.ToUpperInvariant();
            return !string.Equals(upper, key, StringComparison.Ordinal)
                   && (item.IsGameItemType(upper) || item.IsTag(upper));
        }

        private bool MatchesCore(GameItem item, NameSpec spec)
        {
            switch (spec.Kind)
            {
                case NameKind.Any:
                    return true;
                case NameKind.Backtick:
                    if (spec.IsUid)
                    {
                        int uid;
                        return int.TryParse(spec.Text, out uid) && item.uniqueId == uid;
                    }
                    return string.Equals(item.identifier, spec.Text, StringComparison.Ordinal);
                case NameKind.Quoted:
                    return DisplayMatches(item, spec.Text);
                default:
                    BareKind kind;
                    if (!TryResolveBare(spec.Text, out kind)) return false;
                    return MatchesBare(item, spec.Text, kind);
            }
        }

        private bool MatchesBare(GameItem item, string text, BareKind kind)
        {
            switch (kind)
            {
                case BareKind.Id:
                    return string.Equals(item.identifier, text, StringComparison.Ordinal);
                case BareKind.Display:
                    return DisplayMatches(item, text);
                case BareKind.Type:
                    return item.IsGameItemType(text) || HasType(item, text);
                case BareKind.Tag:
                    return item.IsTag(text);
                default:
                    return MatchesFlag(item, text);
            }
        }

        private static bool DisplayMatches(GameItem item, string text)
        {
            if (string.Equals(DisplayName(item), text, StringComparison.Ordinal)) return true;
            return AliasIndex.Instance.Matches(item, text);
        }

        private static bool MatchesFlag(GameItem item, string text)
        {
            switch (text)
            {
                case "contraband":
                case "违禁品":
                    return item.IsTag("CONTRABAND_ITEM_TAG");
                case "stolen":
                case "赃物":
                    return item.IsTag("STOLEN_TAG");
                case "broken":
                case "损坏":
                    return item.IsTag("BROKEN_MACHINE_TAG");
                case "owned":
                case "自有":
                    return item.IsTag("IS_OWNED_TAG");
                case "machine":
                case "机器":
                    return item.IsTag("MACHINE") || HasType(item, "MACHINE");
            }
            return false;
        }

        private bool TryResolveBare(string text, out BareKind kind)
        {
            if (string.IsNullOrEmpty(text))
            {
                kind = BareKind.Id;
                return false;
            }
            if (_bareKinds.TryGetValue(text, out kind)) return true;

            List<GameItem> items = AllLiveItemsGraph();
            kind = BareKind.Id;
            foreach (GameItem item in items) if (item.identifier == text) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Display;
            foreach (GameItem item in items) if (DisplayName(item) == text) { _bareKinds[text] = kind; return true; }
            if (AliasIndex.Instance.AnyMatch(text)) { kind = BareKind.Display; _bareKinds[text] = kind; return true; }
            kind = BareKind.Type;
            foreach (GameItem item in items) if (item.IsGameItemType(text) || HasType(item, text)) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Tag;
            foreach (GameItem item in items) if (item.IsTag(text)) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Flag;
            foreach (GameItem item in items) if (MatchesFlag(item, text)) { _bareKinds[text] = kind; return true; }

            return false;
        }

        // ------------------------------------------------------------- items

        public List<GameItem> AllLiveItems()
        {
            var result = new List<GameItem>();
            var seen = new HashSet<int>();
            foreach (var inventory in BaseRoots())
            {
                AddItems(inventory, result, seen);
            }
            return result;
        }

        /// <summary>
        /// Walks nested container items (backpacks, fridges) as well. Bounded so a pathological
        /// nesting cannot stall the frame.
        /// </summary>
        public List<GameItem> AllLiveItemsDeep(int maxDepth = 4, int maxItems = 2000)
        {
            var result = new List<GameItem>();
            var seen = new HashSet<int>();
            foreach (var inventory in BaseRoots())
            {
                AddItemsDeep(inventory, result, seen, 0, maxDepth, maxItems);
            }
            return result;
        }

        private static void AddItemsDeep(GameInventory inventory, List<GameItem> result, HashSet<int> seen,
                                         int depth, int maxDepth, int maxItems)
        {
            if (inventory == null || inventory.childItems == null || depth > maxDepth) return;
            for (int i = 0; i < inventory.childItems.Count && result.Count < maxItems; i++)
            {
                GameItem item = inventory.childItems[i];
                if (!Owned(item) || !seen.Add(item.uniqueId)) continue;
                result.Add(item);
                GameInventory inner = InventoryOf(item);
                if (inner != null) AddItemsDeep(inner, result, seen, depth + 1, maxDepth, maxItems);
            }
        }

        /// <summary>
        /// Walks the storage graph through <see cref="GraphNodeStorage.children"/> instead of the
        /// UI window, so items inside containers whose window was never opened are still reachable.
        /// </summary>
        public List<GameItem> AllLiveItemsGraph(int maxDepth = 8, int maxItems = 3000)
        {
            var result = new List<GameItem>();
            var seen = new HashSet<int>();
            foreach (var inventory in BaseRoots())
            {
                CollectGraph(inventory, result, seen, 0, maxDepth, maxItems);
            }
            return result;
        }

        private static void CollectGraph(GraphNodeStorage node, List<GameItem> result, HashSet<int> seen,
                                         int depth, int maxDepth, int maxItems)
        {
            if (node == null || depth > maxDepth || result.Count >= maxItems) return;
            GameItem item = node as GameItem;
            if (item != null)
            {
                if (!Owned(item) || !seen.Add(item.uniqueId)) return;
                result.Add(item);
            }
            var children = node.children;
            if (children == null) return;
            for (int i = 0; i < children.Count && result.Count < maxItems; i++)
            {
                CollectGraph(children[i], result, seen, depth + 1, maxDepth, maxItems);
            }
        }

        private static void AddItems(GameInventory inventory, List<GameItem> result, HashSet<int> seen)
        {
            if (inventory == null || inventory.childItems == null) return;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (!Owned(item) || !seen.Add(item.uniqueId)) continue;
                result.Add(item);
            }
        }

        public static GameInventory InventoryOf(GameItem item)
        {
            if (item == null) return null;
            PixelWindow window = item.contentWindow;
            if (window == null) return null;
            return window.childElement as GameInventory;
        }

        // ------------------------------------------------------ v0.39 addresses

        /// <summary>Resolves v0.39 addresses, including the virtual roots `default` / `trashbin`.</summary>
        public List<GameInventory> ResolveAddresses(Storehand.Core.Lang.Addr[] addresses, List<string> unresolved)
        {
            var result = new List<GameInventory>();
            if (addresses == null) return result;
            for (int i = 0; i < addresses.Length; i++)
            {
                Storehand.Core.Lang.Addr addr = addresses[i];
                if (addr == null || addr.Memory) continue;

                if (addr.Name == null) continue;
                if (addr.Name.Kind == NameKind.Bare && RootNames.TryResolve(addr.Name.Text, out var root))
                {
                    AddUnique(result, Root(root, addr.Pane));
                    continue;
                }
                int count = result.Count;
                if (string.IsNullOrEmpty(addr.Pane)) AddUnique(result, ResolveName(addr.Name));
                else foreach (var item in ResolveItems(addr.Name)) AddUnique(result, PanesOf(item, addr.Pane));
                if (count == result.Count) unresolved?.Add(RootNames.Redact(addr.Text));
            }
            return result;
        }

        public List<GameInventory> DefaultRoots()
        {
            var result = new List<GameInventory>();
            foreach (string name in _scene)
                if (name != "default") AddUnique(result, Root(name));
            return result;
        }

        public GameInventory Trashbin() => InventoryOf(Fixture("trashbin"));

        private static void AddUnique(List<GameInventory> into, IEnumerable<GameInventory> items)
        {
            if (items == null) return;
            foreach (GameInventory inventory in items)
            {
                if (inventory != null && !into.Contains(inventory)) into.Add(inventory);
            }
        }

        // ------------------------------------------------------------ sorting

        private static int Compare(GameItem a, GameItem b, SortSpec sort)
        {
            int result;
            switch (sort.Key)
            {
                case SortKey.Value:
                    result = a.GetCurrentValue(false, false, false, false, 0L).CompareTo(b.GetCurrentValue(false, false, false, false, 0L));
                    break;
                case SortKey.BaseValue:
                    result = a.GetBaseValue().CompareTo(b.GetBaseValue());
                    break;
                case SortKey.Size:
                    result = a.GetItemSize().CompareTo(b.GetItemSize());
                    break;
                case SortKey.Id:
                    result = string.CompareOrdinal(a.identifier, b.identifier);
                    break;
                case SortKey.Name:
                    result = string.CompareOrdinal(DisplayName(a), DisplayName(b));
                    break;
                default:
                    result = a.uniqueId.CompareTo(b.uniqueId);
                    break;
            }
            if (sort.Descending) result = -result;
            return result != 0 ? result : a.uniqueId.CompareTo(b.uniqueId);
        }

        // ------------------------------------------------------------ helpers

        public static string DisplayName(GameItem item)
        {
            return item != null ? item.GetDisplayName(true) : "";
        }

        private static bool HasType(GameItem item, string type)
        {
            if (item.itemTypes == null) return false;
            for (int i = 0; i < item.itemTypes.Count; i++)
            {
                if (item.itemTypes[i] == type) return true;
            }
            return false;
        }

        private static string Describe(NameSpec spec)
        {
            switch (spec.Kind)
            {
                case NameKind.Any: return "*";
                case NameKind.Backtick: return "`" + spec.Text + "`";
                case NameKind.Quoted: return "\"" + spec.Text + "\"";
                default: return spec.Text ?? "";
            }
        }
    }
}
