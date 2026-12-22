using System.Collections.Generic;
using Storehand.Core.Fields;
using UnityEngine;

namespace Storehand.Providers
{
    /// <summary>day / cash / open.</summary>
    public sealed class WorldFieldProvider : Provider<object>
    {
        public override string ProviderId => "world";
        public override string Kind => FieldKind.World;
        public override IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            Field("day", FieldKind.Int, (world, ctx) => FieldValue.Int(StoreStation.GetDayCounter())),
            Field("cash", FieldKind.Int, (world, ctx) => PlayerStore.Instance == null ? (FieldValue?)null : FieldValue.Int(PlayerStore.Instance.playerCash)),
            Field("open", FieldKind.Bool, (world, ctx) => ReadOpen()),
        });

        private static FieldValue? ReadOpen()
        {
            var shutter = StoreShutterButton.Instance;
            if (shutter == null) return null;
            try { return FieldValue.Bool(!ModReflect.Get<bool>(shutter, "isClosed")); }
            catch (System.Exception) { return null; }
        }
    }

    /// <summary>Item properties and path depth.</summary>
    public sealed class ItemFieldProvider : Provider<GameItem>
    {
        public override string ProviderId => "item";
        public override string Kind => FieldKind.Item;
        public override IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            Field("liquid", FieldKind.Long, (item, ctx) => ReadLiquid(item, true), sortable: true),
            Field("capacity", FieldKind.Long, (item, ctx) => ReadLiquid(item, false), sortable: true),
            Field("id", FieldKind.String, (item, ctx) => FieldValue.String(item.identifier), sortable: true, translate: false),
            Field("name", FieldKind.String, (item, ctx) => FieldValue.String(item.GetDisplayName(true)), sortable: true),
            Field("uid", FieldKind.Int, (item, ctx) => FieldValue.Int(item.uniqueId), sortable: true, translate: false),
            Field("value", FieldKind.Long, (item, ctx) => FieldValue.Long(item.GetCurrentValue(false, false, false, false, 0L)), sortable: true),
            Field("base_value", FieldKind.Long, (item, ctx) => FieldValue.Long(item.GetBaseValue()), sortable: true),
            Field("size", FieldKind.Int, (item, ctx) => FieldValue.Int(item.GetItemSize()), sortable: true),
            Field("depth", FieldKind.Int, (item, ctx) => FieldValue.Int(ctx.Depth), sortable: false, translate: false),
            Field("tag", FieldKind.TagMap, (item, ctx) => FieldValue.Reference(FieldKind.TagMap, item), valueCatalog: "item/tag", translate: false),
            Field("type", FieldKind.Set, (item, ctx) => SetProvider.Create(item.itemTypes), valueCatalog: "item/type"),
            Field("feature", FieldKind.FeatureMap, (item, ctx) => FieldValue.Reference(FieldKind.FeatureMap, item), valueCatalog: "item/feature", translate: false),
            Field("stolen", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("STOLEN_TAG"))),
            Field("contraband", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("CONTRABAND_ITEM_TAG"))),
            Field("owned", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("IS_OWNED_TAG"))),
            Field("is_container", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("CONTAINER_TAG"))),
            Field("is_machine", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("MACHINE") || HasType(item, "MACHINE"))),
            Field("broken", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("BROKEN_MACHINE_TAG"))),
            Field("powered", FieldKind.Bool, (item, ctx) => FieldValue.Bool(item.IsTag("is_machinery_powered")), translate: false),
            Field("contraband_level", FieldKind.Int, (item, ctx) => ReadLevel(item), sortable: true, valueCatalog: "item/contrabandLevel"),
        });

        private static FieldValue ReadLevel(GameItem item)
        {
            var state = item.modifiedState ?? item.state;
            return FieldValue.Int(state != null && state.TryGetTag("CONTRABAND_LEVEL", out var tag) &&
                tag != null ? tag.valueInt : 0);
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

        private static FieldValue? ReadLiquid(GameItem item, bool amount)
        {
            if (!item.IsTag("LIQUID_CONTAINER_TAG")) return null;
            var state = item.modifiedState ?? item.state;
            if (state?.dict == null) return null;
            if (amount) return FieldValue.Long(Storehand.Game.LiquidOps.Total(item));
            if (!state.TryGetTag("LIQUID_CONTAINER_CAPACITY", out var capacity) || capacity == null) return null;
            return FieldValue.Long(capacity.valueInt);
        }
    }

    public sealed class InventoryFieldProvider : Provider<GameInventory>
    {
        public override string ProviderId => "inventory";
        public override string Kind => FieldKind.Inventory;
        public override IReadOnlyList<FieldDefinition> Fields { get; } = System.Array.AsReadOnly(new[]
        {
            Field("locked", FieldKind.Bool, (inventory, ctx) => FieldValue.Bool(inventory.IsInsertLocked())),
            Field("kind", FieldKind.String, (inventory, ctx) => FieldValue.String(inventory is GameGridInventory ? "grid" : "slot"), translate: false),
            Field("free", FieldKind.Int, (inventory, ctx) => FieldValue.Int(InventoryMetrics.FreeSpace(inventory))),
        });


    }

    internal static class InventoryMetrics
    {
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
