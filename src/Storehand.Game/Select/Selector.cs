using System;
using System.Collections.Generic;
using Storehand.Core.Select;
using Storehand.Game;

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

        /// <summary>Appendix F: Chinese root names map to the internal root keys.</summary>
        private static readonly Dictionary<string, string> RootAliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "随身", "inv" }, { "后台", "back" }, { "后仓", "back" }, { "柜台", "back_counter" }, { "前台", "front" },
            { "单据", "doc" }, { "展示柜", "showcase" }, { "垃圾桶", "trash" }, { "暗格", "hidden" },
            { "已售", "sold" }, { "自动售货机", "vending_machine" }, { "自动售水机", "vending_fountain" },
            { "大垃圾桶", "trashcan" }, { "下水道", "drain" }, { "水龙头", "faucet" },
            { "磁带机", "cassette_player" }, { "集市左侧", "bazar_left" },
            { "交换缓冲", "swap_buffer" }, { "通宵区", "afterhours" }
        };

        public IReadOnlyDictionary<string, GameInventory> Roots
        {
            get { return _roots; }
        }

        public void RebuildRoots()
        {
            _roots.Clear();
            EmporiumEntry e = EmporiumEntry.Instance;
            if (e == null) return;
            Add("inv", e.invElement);
            Add("back", e.backInvinvElement);
            Add("back_counter", e.backInvinvElementCounter);
            Add("front", e.frontInvinvElement);
            Add("doc", e.docInvElement);
            Add("showcase", e.showcaseElement);
            Add("trash", e.trashInvElement);
            Add("hidden", e.hiddenElement);
            Add("sold", e.soldElement);
            Add("vending_machine", e.vendingMachineElement);
            Add("vending_fountain", e.vendingFountainElement);
            Add("trashcan", e.trashcanInvElement);
            Add("drain", e.drainInvElement);
            Add("faucet", e.faucetElement);
            Add("cassette_player", e.cassettePlayerElement);
            Add("bazar_left", e.bazarLeftinvElement);
            Add("swap_buffer", e.swapBufferElement);
        }

        private void Add(string name, GameInventory inventory)
        {
            if (inventory != null) _roots[name] = inventory;
        }

        // ---------------------------------------------------------- resolve

        public List<GameInventory> Resolve(AddressSpec[] addresses, List<string> unresolved)
        {
            var result = new List<GameInventory>();
            if (addresses == null) return result;
            foreach (AddressSpec address in addresses)
            {
                if (address == null || address.Name == null) continue;
                if (!string.IsNullOrEmpty(address.Pane))
                {
                    List<GameItem> owners = ResolveItems(address.Name);
                    var panes = new List<GameInventory>();
                    for (int i = 0; i < owners.Count; i++)
                    {
                        panes.AddRange(PanesOf(owners[i], address.Pane));
                    }
                    if (panes.Count == 0)
                    {
                        if (unresolved != null) unresolved.Add(Describe(address.Name) + "." + address.Pane);
                    }
                    else
                    {
                        result.AddRange(panes);
                    }
                    continue;
                }

                List<GameInventory> found = ResolveName(address.Name);
                if (found.Count == 0)
                {
                    if (unresolved != null) unresolved.Add(Describe(address.Name));
                }
                else
                {
                    result.AddRange(found);
                }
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
        private List<GameInventory> PanesOf(GameItem item, string pane)
        {
            var result = new List<GameInventory>();
            if (item == null || string.IsNullOrEmpty(pane)) return result;

            PixelWindow window = item.contentWindow;
            object child = window != null ? (object)window.childElement : null;
            if (child == null) return result;

            var row = child as MachineryPanelRow;
            if (row != null)
            {
                List<MachineryPanel> panels = null;
                try
                {
                    panels = ModReflect.Get<List<MachineryPanel>>(row, "panels");
                }
                catch (Exception e)
                {
                    ShLog.Warn("panels " + item.identifier + ": " + e.Message);
                }
                if (panels == null) return result;

                // The panel row's children are the inventories shown in the panels, in order.
                var inventories = new List<GameInventory>();
                if (row.children != null)
                {
                    for (int i = 0; i < row.children.Count; i++)
                    {
                        var inventory = row.children[i] as GameInventory;
                        if (inventory != null) inventories.Add(inventory);
                    }
                }

                for (int i = 0; i < panels.Count; i++)
                {
                    MachineryPanel panel = panels[i];
                    if (panel == null) continue;
                    if (!MatchesPane(pane, i, panel.role)) continue;

                    GameInventory inventory = null;
                    if (i < inventories.Count) inventory = inventories[i];
                    if (inventory == null)
                    {
                        try { inventory = ModReflect.Get<PixelElement>(panel, "content") as GameInventory; }
                        catch (Exception) { /* panel without an inventory */ }
                    }
                    if (inventory != null) result.Add(inventory);
                }
                return result;
            }

            var single = child as GameInventory;
            if (single != null && MatchesPane(pane, 0, null)) result.Add(single);
            return result;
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
            switch (spec.Kind)
            {
                case NameKind.Any:
                    foreach (var pair in _roots)
                    {
                        if (!result.Contains(pair.Value)) result.Add(pair.Value);
                    }
                    foreach (GameInventory nested in EnumerateNestedInventories()) result.Add(nested);
                    break;

                case NameKind.Backtick:
                    if (spec.IsUid)
                    {
                        int uid;
                        if (int.TryParse(spec.Text, out uid))
                        {
                            foreach (GameItem item in AllLiveItems())
                            {
                                if (item.uniqueId != uid) continue;
                                GameInventory inventory = InventoryOf(item);
                                if (inventory != null) result.Add(inventory);
                                break;
                            }
                        }
                    }
                    else
                    {
                        foreach (GameItem item in AllLiveItems())
                        {
                            if (item.identifier != spec.Text) continue;
                            GameInventory inventory = InventoryOf(item);
                            if (inventory != null) result.Add(inventory);
                        }
                    }
                    break;

                default:
                    // Address resolution gives root names priority over item ids.
                    GameInventory root;
                    string rootKey = spec.Text;
                    if (spec.Kind == NameKind.Bare && !_roots.ContainsKey(rootKey))
                    {
                        string mapped;
                        if (RootAliases.TryGetValue(rootKey, out mapped)) rootKey = mapped;
                    }
                    if (spec.Kind == NameKind.Bare && _roots.TryGetValue(rootKey, out root))
                    {
                        result.Add(root);
                        break;
                    }
                    foreach (GameItem item in AllLiveItems())
                    {
                        if (!MatchesCore(item, spec)) continue;
                        GameInventory inventory = InventoryOf(item);
                        if (inventory != null && !result.Contains(inventory)) result.Add(inventory);
                    }
                    break;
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
                    if (item == null || !seen.Add(item.uniqueId)) continue;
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

            List<GameItem> items = AllLiveItems();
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
            foreach (var pair in _roots)
            {
                AddItems(pair.Value, result, seen);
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
            foreach (var pair in _roots)
            {
                AddItemsDeep(pair.Value, result, seen, 0, maxDepth, maxItems);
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
                if (item == null || !seen.Add(item.uniqueId)) continue;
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
            foreach (var pair in _roots)
            {
                CollectGraph(pair.Value, result, seen, 0, maxDepth, maxItems);
            }
            return result;
        }

        private static void CollectGraph(GraphNodeStorage node, List<GameItem> result, HashSet<int> seen,
                                         int depth, int maxDepth, int maxItems)
        {
            if (node == null || depth > maxDepth || result.Count >= maxItems) return;
            GameItem item = node as GameItem;
            if (item != null && seen.Add(item.uniqueId)) result.Add(item);
            if (node.children == null) return;
            for (int i = 0; i < node.children.Count && result.Count < maxItems; i++)
            {
                CollectGraph(node.children[i], result, seen, depth + 1, maxDepth, maxItems);
            }
        }

        private static void AddItems(GameInventory inventory, List<GameItem> result, HashSet<int> seen)
        {
            if (inventory == null || inventory.childItems == null) return;
            for (int i = 0; i < inventory.childItems.Count; i++)
            {
                GameItem item = inventory.childItems[i];
                if (item == null || !seen.Add(item.uniqueId)) continue;
                result.Add(item);
            }
        }

        private IEnumerable<GameInventory> EnumerateNestedInventories()
        {
            foreach (GameItem item in AllLiveItems())
            {
                GameInventory inventory = InventoryOf(item);
                if (inventory != null) yield return inventory;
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

                if (addr.Name != null && addr.Name.Kind == NameKind.Bare)
                {
                    if (string.Equals(addr.Name.Text, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        AddUnique(result, DefaultRoots());
                        continue;
                    }
                    if (string.Equals(addr.Name.Text, "trashbin", StringComparison.OrdinalIgnoreCase))
                    {
                        GameInventory trash = Trashbin();
                        if (trash != null && !result.Contains(trash)) result.Add(trash);
                        continue;
                    }
                }

                List<GameInventory> found;
                if (!string.IsNullOrEmpty(addr.Pane))
                {
                    found = new List<GameInventory>();
                    List<GameItem> owners = ResolveItems(addr.Name);
                    for (int o = 0; o < owners.Count; o++) found.AddRange(PanesOf(owners[o], addr.Pane));
                }
                else
                {
                    found = ResolveName(addr.Name);
                }

                if (found.Count == 0)
                {
                    if (unresolved != null) unresolved.Add(addr.Text);
                    continue;
                }
                AddUnique(result, found);
            }
            return result;
        }

        /// <summary>The `默认` virtual root: roots reachable in the current scene (spec 6.4).</summary>
        public List<GameInventory> DefaultRoots()
        {
            var result = new List<GameInventory>();
            bool away = IsAwayFromStore();
            if (away)
            {
                AddRoot(result, "inv");
                AddRoot(result, "afterhours");
                AddRoot(result, "bazar_left");
                AddRoot(result, "swap_buffer");
                return result;
            }

            bool open = StoreIsOpen();
            AddRoot(result, "back");
            AddRoot(result, "back_counter");
            AddRoot(result, "doc");
            AddRoot(result, "showcase");
            AddRoot(result, "hidden");
            AddRoot(result, TrashbinName());
            if (open)
            {
                AddRoot(result, "front");
                AddRoot(result, "vending_machine");
                AddRoot(result, "vending_fountain");
            }
            return result;
        }

        /// <summary>`垃圾桶` / `trashbin`: the trash root currently in effect (spec 6.4).</summary>
        public GameInventory Trashbin()
        {
            GameInventory small;
            GameInventory large;
            _roots.TryGetValue("trash", out small);
            _roots.TryGetValue("trashcan", out large);
            if (large != null && (large.childItems == null || large.childItems.Count == 0) || small == null) return large ?? small;
            if (small != null && small.childItems != null && small.childItems.Count > 0) return small;
            return large ?? small;
        }

        private string TrashbinName()
        {
            GameInventory bin = Trashbin();
            if (bin == null) return null;
            foreach (var pair in _roots)
            {
                if (ReferenceEquals(pair.Value, bin)) return pair.Key;
            }
            return null;
        }

        private static bool IsAwayFromStore()
        {
            try
            {
                object value = ModReflect.CallStatic("HopperHelper", "IsAway", null);
                return value is bool && (bool)value;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool StoreIsOpen()
        {
            try
            {
                object store = ModReflect.CallStatic("PlayerStore", "get_Instance", null);
                if (store == null) return true;
                object state = ModReflect.Get(store, "storeState");
                return Convert.ToInt32(state) == 1; // PlayerStore.StoreState.OPEN
            }
            catch (Exception)
            {
                return true;
            }
        }

        private void AddRoot(List<GameInventory> into, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            GameInventory inventory;
            if (_roots.TryGetValue(name, out inventory) && inventory != null && !into.Contains(inventory))
            {
                into.Add(inventory);
            }
        }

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
