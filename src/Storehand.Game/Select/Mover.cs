using System;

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
            reason = null;
            if (item == null) { reason = "物品为空"; return false; }
            if (target == null) { reason = "目标为空"; return false; }

            GameInventory source = item.parentInventory;
            if (source == null) { reason = "物品没有来源容器"; return false; }
            if (ReferenceEquals(source, target)) { reason = "目标就是来源"; return false; }
            if (!item.MayRemove()) { reason = "物品不可移除"; return false; }
            if (!target.MayHaveValidInventorySlot(item)) { reason = "目标没有可放位置"; return false; }

            if (!source.Expel(item)) { reason = "从来源移出失败"; return false; }

            // Let the native placement search a valid slot. UncheckedAccept does not place the
            // item (it keeps its old modifiedShape), which lets moved items overlap.
            int units = item.unitCount;
            target.TryAcceptAll(item);
            if (item.parentInventory != null && item.unitCount == units) return true;

            if (item.parentInventory == null)
            {
                bool restored = source.UncheckedAccept(item);
                reason = restored ? "放入目标失败（已回滚）" : "放入失败且回滚失败";
                return false;
            }

            reason = "部分放入";
            return true;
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
            if (ReferenceEquals(source, target)) { reason = "目标就是来源"; return false; }
            if (!item.MayRemove()) { reason = "物品不可移除"; return false; }

            GridShape original = item.modifiedShape ?? item.shape;
            var builder = new GridShapeBuilder(original).SetPosition(x, y);
            if (rot != 0) builder.SetOrientation(rot / 90);
            if (flip) builder.SetFlipped(true);
            GridShape positioned = builder.shape;

            if (!target.CheckShapePlacement(item, positioned, null))
            {
                reason = "目标格已被占用";
                return false;
            }

            if (!source.Expel(item)) { reason = "从来源移出失败"; return false; }

            try
            {
                ModReflect.Set(item, "modifiedShape", positioned);
            }
            catch (Exception e)
            {
                source.UncheckedAccept(item);
                reason = "写入 modifiedShape 失败: " + e.Message;
                return false;
            }

            if (target.UncheckedAccept(item)) return true;

            try { ModReflect.Set(item, "modifiedShape", original); }
            catch (Exception) { }
            bool restored = source.UncheckedAccept(item);
            reason = restored ? "放入目标失败（已回滚）" : "放入失败且回滚失败";
            return false;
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
