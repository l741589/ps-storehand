using System;

namespace Storehand.Game
{
    /// <summary>
    /// Liquid tag operations: native `TransferLiquid`/`RemoveVolume` still read the legacy
    /// LIQUID_CONTAINER_CURRENT/MAX tags on 1.0.1.5, so transfers rewrite `CURRENT_PART_*`
    /// proportionally.
    /// </summary>
    internal static class LiquidOps
    {
        public static long Total(GameItem item)
        {
            if (item == null) return 0;
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null || state.dict == null) return 0;
            long total = 0;
            foreach (var pair in state.dict)
            {
                if (pair.Key != null && pair.Key.StartsWith("CURRENT_PART_") && pair.Value != null)
                    total += pair.Value.valueInt;
            }
            return total;
        }

        public static long TagLong(GameItem item, string key)
        {
            if (item == null) return 0;
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null) return 0;
            TagState tag;
            if (!state.TryGetTag(key, out tag) || tag == null) return 0;
            return tag.valueInt;
        }

        public static long Pour(GameItem fromItem, GameItem toItem)
        {
            if (fromItem == null || toItem == null) return 0;
            long moved = 0;
            try
            {
                long before = Total(fromItem);
                LiquidContainerHelper.TransferLiquid(toItem, fromItem);
                long after = Total(fromItem);
                moved = before - after;
                if (moved <= 0) moved = TransferParts(fromItem, toItem);
            }
            catch (Exception e)
            {
                ShLog.Warn("pour: " + e.Message);
            }
            return moved;
        }

        public static long FillFromFaucet(GameItem item)
        {
            if (!FaucetUnlocked())
            {
                ShLog.Info("[exec] 水龙头未解锁，跳过灌装");
                return 0;
            }
            if (item == null) return 0;
            long capacity = TagLong(item, "LIQUID_CONTAINER_CAPACITY");
            long before = Total(item);
            long room = capacity - before;
            if (room <= 0) return 0;
            try
            {
                LiquidContainerHelper.AddLiquid(item, (int)room);
            }
            catch (Exception e)
            {
                ShLog.Warn("faucet: " + e.Message);
            }
            if (Total(item) <= before) AddWaterPart(item, room);
            long after = Total(item);
            return after > before ? after - before : 0;
        }

        public static long Drain(GameItem item)
        {
            if (item == null) return 0;
            long volume = Total(item);
            if (volume <= 0) return 0;
            try
            {
                LiquidContainerHelper.RemoveVolume(item, (int)volume);
            }
            catch (Exception e)
            {
                ShLog.Warn("drain: " + e.Message);
            }

            // RemoveVolume still uses the legacy tags on 1.0.1.5; zero the parts ourselves.
            if (Total(item) > 0) ZeroParts(item);
            long after = Total(item);
            return after < volume ? volume - after : 0;
        }

        private static bool FaucetUnlocked()
        {
            string[] ids = { "RUSTWATER_TAP", "GUTTERFLOW_TAP" };
            for (int i = 0; i < ids.Length; i++)
            {
                try
                {
                    object value = ModReflect.CallStatic(typeof(NetworkUpgrade), "IsUnlocked", new object[] { ids[i] });
                    if (value is bool && (bool)value) return true;
                }
                catch (Exception)
                {
                    // upgrade system unavailable on this version
                }
            }
            return false;
        }

        private static void AddWaterPart(GameItem item, long amount)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null) return;
            TagState tag;
            if (!state.TryGetTag("CURRENT_PART_WATER", out tag) || tag == null) return;
            tag.SetInt((int)(tag.valueInt + amount));
        }

        private static void ZeroParts(GameItem item)
        {
            TagSystem state = item.modifiedState ?? item.state;
            if (state == null || state.dict == null) return;
            foreach (var pair in state.dict)
            {
                if (pair.Key != null && pair.Key.StartsWith("CURRENT_PART_") && pair.Value != null)
                    pair.Value.SetInt(0);
            }
        }

        private static long TransferParts(GameItem source, GameItem target)
        {
            long sourceTotal = Total(source);
            if (sourceTotal <= 0) return 0;

            long capacity = TagLong(target, "LIQUID_CONTAINER_CAPACITY");
            long room = capacity - Total(target);
            if (room <= 0) return 0;

            long amount = Math.Min(sourceTotal, room);
            if (amount <= 0) return 0;

            TagSystem from = source.modifiedState ?? source.state;
            TagSystem to = target.modifiedState ?? target.state;
            if (from == null || from.dict == null || to == null || to.dict == null) return 0;

            long moved = 0;
            foreach (var pair in from.dict)
            {
                if (pair.Key == null || !pair.Key.StartsWith("CURRENT_PART_") || pair.Value == null) continue;
                long part = pair.Value.valueInt;
                if (part <= 0) continue;

                long share = part * amount / sourceTotal;
                if (share <= 0) continue;

                TagState destination;
                if (!to.TryGetTag(pair.Key, out destination) || destination == null) continue;

                pair.Value.SetInt((int)(part - share));
                destination.SetInt(destination.GetInt() + (int)share);
                moved += share;
            }
            return moved;
        }
    }
}
