using System;
using System.Collections.Generic;

namespace Storehand.Select
{
    /// <summary>
    /// Minimal single-item mover on top of native inventory APIs. Multi-target retry,
    /// amount splitting and overflow policy belong to the executor, not here.
    /// </summary>
    public sealed class Mover
    {
        public bool TryMove(GameItem item, GameInventory target, out string reason)
        {
            return TryRoute(item, target, new[] { target }, out reason);
        }

        internal static bool CanTake(GameItem item) =>
            Selector.Owned(item) && item.parentInventory != null && item.MayRemove() && item.MaxNumRemove() > 0;

        private static bool ContainsTarget(GameItem item, GameInventory inv)
        {
            var seen = new HashSet<GameInventory>();
            while (inv != null && seen.Add(inv))
            {
                var owner = inv.parent as GameItem;
                if (owner == item) return true;
                inv = owner?.parentInventory;
            }
            return inv != null;
        }

        internal static bool CanPut(GameItem item, GameInventory target) =>
            item != null && target != null && target != item.parentInventory && !ContainsTarget(item, target) && !target.IsInsertLocked() &&
            target.MayHaveValidInventorySlot(item);

        // Search while the item still has its original parent. A machine can rank
        // panels itself. Never follow a passthrough out of the selected address.
        internal bool TryRoute(GameItem item, GraphNodeStorage destination, IList<GameInventory> allowed,
                               out string reason)
        {
            reason = null;
            if (!CanTake(item) || destination == null || (destination is GameInventory inv && !CanPut(item, inv))) { reason = "不可搬运"; return false; }
            var source = item.parentInventory;
            var original = item.modifiedShape;
            int remaining = item.unitCount;
            int moved = 0;
            while (remaining > 0 && item.parentInventory == source && CanTake(item))
            {
                var marker = destination.TryFindOneValidInventorySlot(item);
                if (marker == null || marker.numTransfer <= 0) break;
                var target = marker.inventory ?? marker.targetItem?.parentInventory;
                if (!allowed.Contains(target) || !CanPut(item, target) ||
                    (marker.targetItem != null && marker.targetItem.parentInventory != target)) break;
                int count = marker.TryAcceptOnce(remaining);
                if (count <= 0)
                {
                    if (item.parentInventory == null)
                    {
                        ModReflect.Set(item, "modifiedShape", original);
                        if (!source.UncheckedAccept(item)) throw new InvalidOperationException("搬运回滚失败");
                    }
                    break;
                }
                moved += count;
                remaining -= count;
            }
            if (moved == 0) reason = "目标没有可放位置";
            else if (remaining > 0) reason = "部分放入";
            return moved > 0;
        }

        /// <summary>
        /// Moves one item to an explicit grid cell. The native accept path re-searches a slot,
        /// so the positioned modifiedShape is written right before UncheckedAccept — the same
        /// sequence SlotMarker.AcceptUnchecked uses (verified by probe I18).
        /// </summary>
        public bool TryMoveToCell(GameItem item, GameInventory target, int x, int y, int rot, bool flip, out string reason)
        {
            reason = null;
            if (item == null) { reason = "物品为空"; return false; }
            if (target == null) { reason = "目标为空"; return false; }
            GameInventory source = item.parentInventory;
            if (source == null) { reason = "物品没有来源容器"; return false; }
            bool reposition = ReferenceEquals(source, target);
            if (!CanTake(item) || item.MaxNumRemove() < item.unitCount) { reason = "物品不可移除"; return false; }
            if (!(target is GameGridInventory) || (reposition ? target.IsInsertLocked() : !CanPut(item, target))) { reason = "目标不可放入"; return false; }

            GridShape original = item.modifiedShape ?? item.shape;
            var builder = new GridShapeBuilder(original).SetPosition(x, y);
            if (rot != 0) builder.SetOrientation(rot / 90);
            if (flip) builder.SetFlipped(true);
            GridShape positioned = builder.shape;

            // The native overlap predicate calls ignoredItems.Contains for each other item.
            // It excludes the moving item itself, so even repositioning can be checked before expulsion.
            if (!target.CheckShapePlacement(item, positioned, new List<GameItem>()))
            {
                reason = "目标格已被占用";
                return false;
            }

            if (!source.Expel(item)) { reason = "从来源移出失败"; return false; }
            try
            {
                if (!CanPut(item, target)) { reason = "目标不可放入"; return false; }
                ModReflect.Set(item, "modifiedShape", positioned);
                if (target.UncheckedAccept(item)) return true;
                reason = "放入目标失败";
                return false;
            }
            finally
            {
                if (item.parentInventory == null)
                {
                    ModReflect.Set(item, "modifiedShape", original);
                    if (!source.UncheckedAccept(item)) throw new InvalidOperationException("指定格搬运回滚失败");
                }
            }
        }

        public static GameInventory InventoryOf(GameItem item)
        {
            if (item == null) return null;
            PixelWindow window = item.contentWindow;
            if (window == null) return null;
            return window.childElement as GameInventory;
        }
    }
}
