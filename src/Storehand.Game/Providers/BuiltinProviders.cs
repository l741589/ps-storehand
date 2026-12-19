using System.Collections.Generic;
using Storehand.Core.Fields;
using UnityEngine;

namespace Storehand.Providers
{
    /// <summary>day / cash / open.</summary>
    public sealed class WorldFieldProvider : IFieldProviderV2
    {
        public string ProviderId => "world";
        public FieldScope Scope => FieldScope.World;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("day", FieldKind.Int),
            new FieldDefinition("cash", FieldKind.Int),
            new FieldDefinition("open", FieldKind.Bool),
        });

        IEnumerable<string> IFieldProvider.Fields => System.Linq.Enumerable.Select(Fields, f => f.Key);

        public bool Supports(in FieldContext ctx)
        {
            return ctx.Scope == FieldScope.World;
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            switch (field)
            {
                case "day":
                {
                    value = FieldValue.Int(StoreStation.GetDayCounter());
                    return true;
                }
                case "cash":
                {
                    PlayerStore store = PlayerStore.Instance;
                    if (store == null)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                    value = FieldValue.Int(store.playerCash);
                    return true;
                }
                case "open":
                {
                    StoreShutterButton shutter = StoreShutterButton.Instance;
                    if (shutter == null)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                    try
                    {
                        value = FieldValue.Bool(!ModReflect.Get<bool>(shutter, "isClosed"));
                        return true;
                    }
                    catch (System.Exception)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                }
            }

            value = default(FieldValue);
            return false;
        }
    }

    /// <summary>Item scope. Container fields fall back here through the registry.</summary>
    public sealed class ItemFieldProvider : IFieldProviderV2
    {
        public string ProviderId => "item";
        public FieldScope Scope => FieldScope.Item;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("id", FieldKind.String, sortable: true, translate: false),
            new FieldDefinition("name", FieldKind.String, sortable: true),
            new FieldDefinition("uid", FieldKind.Int, sortable: true, translate: false),
            new FieldDefinition("value", FieldKind.Long, sortable: true),
            new FieldDefinition("base_value", FieldKind.Long, sortable: true),
            new FieldDefinition("size", FieldKind.Int, sortable: true),
            new FieldDefinition("depth", FieldKind.Int, translate: false),
            new FieldDefinition("tag", FieldKind.Set, valueCatalog: "storehand/itemTag", translate: false),
            new FieldDefinition("type", FieldKind.Set, valueCatalog: "storehand/itemType"),
            new FieldDefinition("feature", FieldKind.Set, valueCatalog: "storehand/itemFeature", translate: false),
            new FieldDefinition("stolen", FieldKind.Bool),
            new FieldDefinition("contraband", FieldKind.Bool),
            new FieldDefinition("owned", FieldKind.Bool),
            new FieldDefinition("is_container", FieldKind.Bool),
            new FieldDefinition("is_machine", FieldKind.Bool),
            new FieldDefinition("broken", FieldKind.Bool),
            new FieldDefinition("powered", FieldKind.Bool, translate: false),
            new FieldDefinition("contraband_level", FieldKind.Int, sortable: true, valueCatalog: "storehand/contrabandLevel"),
        });

        IEnumerable<string> IFieldProvider.Fields => System.Linq.Enumerable.Select(Fields, f => f.Key);

        public bool Supports(in FieldContext ctx)
        {
            return ctx.Scope == FieldScope.Item || ctx.Scope == FieldScope.Container;
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            GameItem item = ctx.Item ?? ctx.Container;
            if (item == null)
            {
                value = default(FieldValue);
                return false;
            }

            switch (field)
            {
                case "id":
                    value = FieldValue.String(item.identifier);
                    return true;
                case "name":
                    value = FieldValue.String(item.GetDisplayName(true));
                    return true;
                case "uid":
                    value = FieldValue.Int(item.uniqueId);
                    return true;
                case "value":
                    value = FieldValue.Long(item.GetCurrentValue(false, false, false, false, 0L));
                    return true;
                case "base_value":
                    value = FieldValue.Long(item.GetBaseValue());
                    return true;
                case "size":
                    value = FieldValue.Int(item.GetItemSize());
                    return true;
                case "depth":
                    value = FieldValue.Int(ctx.Depth);
                    return true;
                case "tag":
                {
                    TagSystem state = item.modifiedState ?? item.state;
                    if (state == null || state.dict == null)
                    {
                        value = FieldValue.Set(null);
                        return true;
                    }
                    var tags = new List<string>(state.dict.Count);
                    foreach (var pair in state.dict)
                    {
                        if (pair.Value != null && pair.Value.valueEnabled) tags.Add(pair.Key);
                    }
                    value = FieldValue.Set(tags);
                    return true;
                }
                case "type":
                    value = FieldValue.Set(item.itemTypes);
                    return true;
                case "feature":
                {
                    var features = new List<string>();
                    if (item.itemFeatures != null)
                    {
                        for (int i = 0; i < item.itemFeatures.Count; i++)
                        {
                            ItemFeature f = item.itemFeatures[i];
                            if (Storehand.Game.ItemQuery.Visible(item, f)) features.Add(f.category);
                        }
                    }
                    value = FieldValue.Set(features);
                    return true;
                }
                case "stolen":
                    value = FieldValue.Bool(item.IsTag("STOLEN_TAG"));
                    return true;
                case "contraband":
                    value = FieldValue.Bool(item.IsTag("CONTRABAND_ITEM_TAG"));
                    return true;
                case "owned":
                    value = FieldValue.Bool(item.IsTag("IS_OWNED_TAG"));
                    return true;
                case "is_container":
                    value = FieldValue.Bool(item.IsTag("CONTAINER_TAG"));
                    return true;
                case "is_machine":
                    value = FieldValue.Bool(item.IsTag("MACHINE") || HasType(item, "MACHINE"));
                    return true;
                case "broken":
                    value = FieldValue.Bool(item.IsTag("BROKEN_MACHINE_TAG"));
                    return true;
                case "powered":
                    value = FieldValue.Bool(item.IsTag("is_machinery_powered"));
                    return true;
                case "contraband_level":
                {
                    TagSystem state = item.modifiedState ?? item.state;
                    TagState tag;
                    if (state != null && state.TryGetTag("CONTRABAND_LEVEL", out tag) && tag != null)
                    {
                        value = FieldValue.Int(tag.valueInt);
                        return true;
                    }
                    value = FieldValue.Int(0);
                    return true;
                }
            }

            value = default(FieldValue);
            return false;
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
    }

    /// <summary>Liquid scope: total volume + capacity of a liquid container item.</summary>
    public sealed class ItemLiquidFieldProvider : IFieldProviderV2
    {
        private static readonly LiquidFieldProvider Inner = new LiquidFieldProvider();

        public FieldScope Scope
        {
            get { return FieldScope.Item; }
        }

        public string ProviderId => "liquid";
        IEnumerable<string> IFieldProvider.Fields => ((IFieldProvider)Inner).Fields;
        public IReadOnlyList<FieldDefinition> Fields
        {
            get { return Inner.Fields; }
        }

        public bool Supports(in FieldContext ctx)
        {
            GameItem item = ctx.Item ?? ctx.Container;
            return ctx.Scope == FieldScope.Item && item != null && item.IsTag("LIQUID_CONTAINER_TAG");
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            return Inner.TryGet(in ctx, field, out value);
        }
    }

    public sealed class LiquidFieldProvider : IFieldProviderV2
    {
        private const string PartPrefix = "CURRENT_PART_";
        private const string CapacityTag = "LIQUID_CONTAINER_CAPACITY";
        public string ProviderId => "liquid";
        public FieldScope Scope => FieldScope.Liquid;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("liquid", FieldKind.Long, sortable: true),
            new FieldDefinition("capacity", FieldKind.Long, sortable: true),
        });

        IEnumerable<string> IFieldProvider.Fields => System.Linq.Enumerable.Select(Fields, f => f.Key);

        public bool Supports(in FieldContext ctx)
        {
            GameItem item = ctx.Item ?? ctx.Container;
            return ctx.Scope == FieldScope.Liquid && item != null && item.IsTag("LIQUID_CONTAINER_TAG");
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            GameItem item = ctx.Item ?? ctx.Container;
            TagSystem state = item != null ? (item.modifiedState ?? item.state) : null;
            if (state == null || state.dict == null)
            {
                value = default(FieldValue);
                return false;
            }

            switch (field)
            {
                case "liquid":
                {
                    long total = 0;
                    foreach (var pair in state.dict)
                    {
                        if (pair.Key != null && pair.Key.StartsWith(PartPrefix) && pair.Value != null)
                            total += pair.Value.valueInt;
                    }
                    value = FieldValue.Long(total);
                    return true;
                }
                case "capacity":
                {
                    TagState tag;
                    if (state.TryGetTag(CapacityTag, out tag) && tag != null)
                    {
                        value = FieldValue.Long(tag.valueInt);
                        return true;
                    }
                    value = default(FieldValue);
                    return false;
                }
            }

            value = default(FieldValue);
            return false;
        }
    }

    /// <summary>Container scope: locked / kind / depth. `free` is not settled yet.</summary>
    public sealed class ContainerFieldProvider : IFieldProviderV2
    {
        public string ProviderId => "container";
        public FieldScope Scope => FieldScope.Container;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("locked", FieldKind.Bool),
            new FieldDefinition("kind", FieldKind.String, translate: false),
            new FieldDefinition("depth", FieldKind.Int, translate: false),
            new FieldDefinition("free", FieldKind.Int),
        });

        IEnumerable<string> IFieldProvider.Fields => System.Linq.Enumerable.Select(Fields, f => f.Key);

        public bool Supports(in FieldContext ctx)
        {
            return ctx.Scope == FieldScope.Container && (ctx.Container != null);
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            GameInventory inventory = ResolveInventory(ctx.Container);
            switch (field)
            {
                case "depth":
                    value = FieldValue.Int(ctx.Depth);
                    return true;
                case "locked":
                    if (inventory == null)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                    value = FieldValue.Bool(inventory.IsInsertLocked());
                    return true;
                case "kind":
                    if (inventory == null)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                    value = FieldValue.String(inventory is GameGridInventory ? "grid" : "slot");
                    return true;
                case "free":
                {
                    if (inventory == null)
                    {
                        value = default(FieldValue);
                        return false;
                    }
                    value = FieldValue.Int(FreeSpace(inventory));
                    return true;
                }
            }

            value = default(FieldValue);
            return false;
        }

        public static GameInventory ResolveInventory(GameItem container)
        {
            if (container == null) return null;
            PixelWindow window = container.contentWindow;
            if (window == null) return null;
            return window.childElement as GameInventory;
        }

        internal static int FreeSpace(GameInventory inventory)
        {
            GameGridInventory grid = inventory as GameGridInventory;
            if (grid != null)
            {
                GridShape shape = grid.inventoryShape;
                if (shape == null) return 0;
                int area = shape.width * shape.height;
                int used = 0;
                if (inventory.childItems != null)
                {
                    for (int i = 0; i < inventory.childItems.Count; i++)
                    {
                        GameItem item = inventory.childItems[i];
                        if (item != null) used += item.GetItemSize();
                    }
                }
                int free = area - used;
                return free > 0 ? free : 0;
            }

            return inventory.childItems == null || inventory.childItems.Count == 0 ? 1 : 0;
        }
    }
}
