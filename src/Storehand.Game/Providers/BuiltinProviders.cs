using System.Collections.Generic;
using Storehand.Core.Fields;
using UnityEngine;

namespace Storehand.Providers
{
    /// <summary>day / cash / open.</summary>
    public sealed class WorldFieldProvider : IFieldProvider
    {
        public string ProviderId => "world";
        public FieldScope Scope => FieldScope.World;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("day", FieldKind.Int),
            new FieldDefinition("cash", FieldKind.Int),
            new FieldDefinition("open", FieldKind.Bool),
        });

        public bool Supports(in FieldContext ctx)
        {
            return ctx.IsWorld;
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

    /// <summary>Item properties and path depth.</summary>
    public sealed class ItemFieldProvider : IFieldProvider
    {
        public string ProviderId => "item";
        public FieldScope Scope => FieldScope.Item;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("liquid", FieldKind.Long, sortable: true),
            new FieldDefinition("capacity", FieldKind.Long, sortable: true),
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

        public bool Supports(in FieldContext ctx)
        {
            return ctx.Item != null;
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            GameItem item = ctx.Item;
            if (item == null)
            {
                value = default(FieldValue);
                return false;
            }

            switch (field)
            {
                case "liquid":
                case "capacity":
                    return TryGetLiquid(item, field, out value);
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

        private static bool TryGetLiquid(GameItem item, string field, out FieldValue value)
        {
            value = default;
            if (!item.IsTag("LIQUID_CONTAINER_TAG")) return false;
            var state = item.modifiedState ?? item.state;
            if (state?.dict == null) return false;
            if (field == "liquid")
            {
                value = FieldValue.Long(Storehand.Game.LiquidOps.Total(item));
                return true;
            }
            if (!state.TryGetTag("LIQUID_CONTAINER_CAPACITY", out var capacity) || capacity == null)
                return false;
            value = FieldValue.Long(capacity.valueInt);
            return true;
        }
    }

    public sealed class InventoryFieldProvider : IFieldProvider
    {
        public string ProviderId => "inventory";
        public FieldScope Scope => FieldScope.Inventory;
        public IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            new FieldDefinition("locked", FieldKind.Bool),
            new FieldDefinition("kind", FieldKind.String, translate: false),
            new FieldDefinition("free", FieldKind.Int),
        });

        public bool Supports(in FieldContext ctx) => ctx.Inventory != null;

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            value = default;
            var inventory = ctx.Inventory;
            if (inventory == null) return false;
            switch (field)
            {
                case "locked": value = FieldValue.Bool(inventory.IsInsertLocked()); return true;
                case "kind": value = FieldValue.String(inventory is GameGridInventory ? "grid" : "slot"); return true;
                case "free": value = FieldValue.Int(FreeSpace(inventory)); return true;
                default: return false;
            }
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
