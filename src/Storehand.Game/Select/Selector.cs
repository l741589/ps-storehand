using System;
using System.Linq;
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

        internal Storehand.Core.Lang.ScriptLanguage Language { get; set; }

        private enum BareKind
        {
            Id,
            Display,
            Type,
            Tag,
            Flag
        }

        public Selector() : this(true) { }

        internal Selector(bool bindScene)
        {
            if (bindScene) RebuildRoots();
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

        internal List<GameInventory> Root(string name, string pane = null)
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
                AddUnique(result, PanesOf(Fixture(name), pane, Language));
            return result;
        }

        private List<GameInventory> BaseRoots()
        {
            var result = new List<GameInventory>();
            foreach (string name in _scene)
                if (name != "backpack" && name != "default") AddUnique(result, Root(name));
            return result;
        }

        internal GameItem EquippedBag()
        {
            foreach (var slot in Root("backpack_slot"))
                if (slot.childItems != null)
                    foreach (var item in slot.childItems)
                        if (Owned(item) && item.IsTag("BACKPACK_TAG")) return item;
            return null;
        }

        private List<GameInventory> Backpacks() => PanesOf(EquippedBag(), null);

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
        internal static List<GameInventory> PanesOf(GameItem item, string pane, Storehand.Core.Lang.ScriptLanguage language = null)
        {
            var result = new List<GameInventory>();
            if (item == null) return result;
            var child = item.contentWindow?.childElement;
            if (pane == null && child == null)
            {
                if (item.children != null)
                    foreach (var node in item.children)
                        if (node is GameInventory inv && !result.Contains(inv)) result.Add(inv);
                return result;
            }
            if (pane == null && child is GameInventory direct)
            {
                result.Add(direct);
                return result;
            }
            foreach (var node in Panels(item))
                if (pane == null || node.Matches(pane, language)) AddUnique(result, node.Spaces);
            return result;
        }

        // Keep panel identity for :has counts, but deduplicate the inventories of a group.
        internal sealed class Panel
        {
            internal int Index;
            internal Panel Parent;
            internal MachineryPanel Source;
            internal MachineryTabs Tabs;
            internal readonly List<GameInventory> Spaces = new List<GameInventory>();
            internal readonly List<Panel> Children = new List<Panel>();

            internal bool Matches(string key, Storehand.Core.Lang.ScriptLanguage language,
                                  string caption = null, bool quoted = false)
            {
                if (quoted) return Tabs != null && Tabs.GetCaption(Index) == caption;
                if (key == "*" || key == Index.ToString()) return true;
                if (int.TryParse(key, out _)) return false;
                if (Tabs != null) return Tabs.GetCaption(Index) == (caption ?? key);
                if (Source == null) return false;
                return string.Equals(key, Source.role, StringComparison.OrdinalIgnoreCase) ||
                    (Source.label != null && (language == null ||
                        language.Uses(Storehand.Scripts.ScriptTranslations.Code(ModHelper.GetCurrentLocale()))) &&
                        Source.label.GetText() == key);
            }

            internal void Add(Panel child)
            {
                if (child.Spaces.Count == 0) return;
                child.Parent = this;
                Children.Add(child);
                AddUnique(Spaces, child.Spaces);
            }
        }

        // Resolve the nearest named layer before applying filters or continuing the path.
        internal static IEnumerable<Panel> MatchingPanels(List<Panel> level, string key,
            Storehand.Core.Lang.ScriptLanguage language, string caption, bool quoted, bool deep)
        {
            while (level.Count != 0)
            {
                bool found = false;
                foreach (var panel in level)
                {
                    if (!panel.Matches(key, language, caption, quoted)) continue;
                    found = true;
                    yield return panel;
                }
                if (!deep || found) yield break;
                var next = new List<Panel>();
                foreach (var panel in level) next.AddRange(panel.Children);
                level = next;
            }
        }

        internal static List<Panel> Panels(GameItem item)
        {
            var root = new Panel();
            if (item == null) return root.Children;
            var child = item.contentWindow?.childElement;
            if (child is MachineryPanelRow) Populate(root, child);
            else if (child != null)
            {
                var single = new Panel();
                Populate(single, child);
                root.Add(single);
            }
            else if (item.children != null)
                foreach (var node in item.children)
                    if (node is GameInventory inventory) AddStorage(root, inventory, root.Children.Count);
            return root.Children;
        }

        private static void AddStorage(Panel parent, GameInventory inventory, int index, MachineryTabs tabs = null)
        {
            if (inventory == null) return;
            var node = new Panel { Index = index, Tabs = tabs };
            node.Spaces.Add(inventory);
            parent.Add(node);
        }

        private static void Populate(Panel parent, PixelElement content)
        {
            if (content is GameInventory inventory) parent.Spaces.Add(inventory);
            else if (content is MachineryPanelRow row && row.Panels != null)
            {
                for (int i = 0; i < row.Panels.Count; i++)
                {
                    var source = row.Panels[i];
                    if (source == null) continue;
                    var node = new Panel { Source = source, Index = i };
                    if (source.content != null) Populate(node, source.content);
                    else if (row.GetStorage(i) is GameInventory inv) node.Spaces.Add(inv);
                    parent.Add(node);
                }
            }
            else if (content is MachineryTabs tabs)
            {
                for (int i = 0; i < tabs.count; i++) AddStorage(parent, tabs.GetTabInventory(i), i, tabs);
            }
            else if (content is MachineryContainer container)
            {
                var nodes = new List<GraphNodeStorage>();
                container.CollectStorage(nodes);
                for (int i = 0; i < nodes.Count; i++)
                    if (nodes[i] is GameInventory inv) AddStorage(parent, inv, i);
            }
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

        // Bind the spelling once. Bare words still depend on the live game's name index.
        internal static Func<Selector, GameItem, bool> CompileName(NameSpec spec, Storehand.Core.Lang.ScriptLanguage language, bool modifiersOnly = false)
        {
            string text = spec.Text;
            Func<Selector, GameItem, bool> core;
            switch (modifiersOnly ? NameKind.Any : spec.Kind)
            {
                case NameKind.Any: core = (_, item) => true; break;
                case NameKind.Backtick:
                    if (!spec.IsUid) core = (_, item) => item.identifier == text;
                    else
                    {
                        bool valid = int.TryParse(text, out int uid);
                        core = (_, item) => valid && item.uniqueId == uid;
                    }
                    break;
                case NameKind.Quoted: core = (selector, item) => selector.DisplayMatches(item, text); break;
                default: core = (selector, item) => selector.TryResolveBare(text, out var kind) && selector.MatchesBare(item, text, kind); break;
            }
            var modifiers = new Modifier[spec.Modifiers?.Length ?? 0];
            for (int i = 0; i < modifiers.Length; i++)
            {
                var m = spec.Modifiers[i];
                var catalog = m.Kind == ModifierKind.Tag ? "items/tag" : "items/type";
                modifiers[i] = new Modifier(m.Kind, language?.Resolve(catalog, m.Value) ?? m.Value);
            }
            return (selector, item) =>
            {
                if (item == null) return false;
                foreach (var m in modifiers)
                {
                    bool found = m.Kind == ModifierKind.Tag ? item.IsTag(m.Value) :
                        item.IsGameItemType(m.Value) || HasType(item, m.Value);
                    if (!found) return false;
                }
                return core(selector, item);
            };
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
            return modifier.Kind == ModifierKind.Tag
                ? MatchesTag(item, modifier.Value)
                : MatchesType(item, modifier.Value);
        }

        private bool MatchesTag(GameItem item, string text) =>
            item.IsTag(Language?.Resolve("items/tag", text) ?? text);

        private bool MatchesType(GameItem item, string text)
        {
            string id = Language?.Resolve("items/type", text) ?? text;
            return item.IsGameItemType(id) || HasType(item, id);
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
                    return MatchesType(item, text);
                case BareKind.Tag:
                    return MatchesTag(item, text);
                default:
                    return MatchesFlag(item, text);
            }
        }

        private bool DisplayMatches(GameItem item, string text)
        {
            if (Language != null)
            {
                if (GeneralHelper.HasCustomName(item)) return DisplayName(item) == text;
                var ids = Language.ResolveAll("items/name", text);
                if (ids.Count != 0) return ids.Contains(item.identifier);
                return Language.Uses(Storehand.Scripts.ScriptTranslations.Code(ModHelper.GetCurrentLocale())) &&
                    DisplayName(item) == text;
            }
            if (string.Equals(DisplayName(item), text, StringComparison.Ordinal)) return true;
            return AliasIndex.Instance.Matches(item, text);
        }

        private bool MatchesFlag(GameItem item, string text)
        {
            if (Language != null)
            {
                if (text.Length > 0 && text[0] > 127 && !Language.Uses("zh")) return false;
                if (text == "已报废") text = "broken";
                if (text == "已拥有") text = "owned";
            }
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

            List<GameItem> items = AllLiveItemsGraph(int.MaxValue, int.MaxValue);
            kind = BareKind.Id;
            foreach (GameItem item in items) if (item.identifier == text) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Display;
            foreach (GameItem item in items) if (DisplayMatches(item, text)) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Type;
            foreach (GameItem item in items) if (MatchesType(item, text)) { _bareKinds[text] = kind; return true; }
            kind = BareKind.Tag;
            foreach (GameItem item in items) if (MatchesTag(item, text)) { _bareKinds[text] = kind; return true; }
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

        internal static int Compare(GameItem a, GameItem b, SortSpec sort, bool tie = true)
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
            return result != 0 || !tie ? result : a.uniqueId.CompareTo(b.uniqueId);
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
