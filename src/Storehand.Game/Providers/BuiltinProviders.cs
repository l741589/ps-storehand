using System.Collections.Generic;
using Storehand.Core.Fields;
using UnityEngine;

namespace Storehand.Providers
{
    /// <summary>day / cash / open.</summary>
    public sealed class WorldFieldProvider : IFieldProvider
    {
        private static readonly string[] Names =
        {
            "day", "cash", "open"
        };

        public FieldScope Scope
        {
            get { return FieldScope.World; }
        }

        public IEnumerable<string> Fields
        {
            get { return Names; }
        }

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
    public sealed class ItemFieldProvider : IFieldProvider
    {
        private static readonly string[] Names =
        {
            "id", "name", "uid", "value", "base_value", "size", "depth",
            "tag", "type", "feature",
            "stolen", "contraband", "owned", "is_container", "is_machine", "broken", "powered",
            "contraband_level"
        };

        public FieldScope Scope
        {
            get { return FieldScope.Item; }
        }

        public IEnumerable<string> Fields
        {
            get { return Names; }
        }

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
                            if (f != null && f.identifier != null) features.Add(f.identifier);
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
    public sealed class ItemLiquidFieldProvider : IFieldProvider
    {
        private static readonly LiquidFieldProvider Inner = new LiquidFieldProvider();

        public FieldScope Scope
        {
            get { return FieldScope.Item; }
        }

        public System.Collections.Generic.IEnumerable<string> Fields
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

    public sealed class LiquidFieldProvider : IFieldProvider
    {
        private const string PartPrefix = "CURRENT_PART_";
        private const string CapacityTag = "LIQUID_CONTAINER_CAPACITY";

        private static readonly string[] Names =
        {
            "liquid", "capacity"
        };

        public FieldScope Scope
        {
            get { return FieldScope.Liquid; }
        }

        public IEnumerable<string> Fields
        {
            get { return Names; }
        }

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
    public sealed class ContainerFieldProvider : IFieldProvider
    {
        private static readonly string[] Names =
        {
            "locked", "kind", "depth", "free"
        };

        public FieldScope Scope
        {
            get { return FieldScope.Container; }
        }

        public IEnumerable<string> Fields
        {
            get { return Names; }
        }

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
