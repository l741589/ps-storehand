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

            if (target.UncheckedAccept(item)) return true;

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
