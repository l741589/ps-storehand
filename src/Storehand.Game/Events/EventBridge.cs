using System;
using System.Collections.Generic;
using Storehand.Game;

namespace Storehand.Events
{
    /// <summary>
    /// Subscribes to the 32 ModHook delegates of SCRIPT_SPEC v0.39 through the game's own
    /// ModReflect API. Raw System.Reflection was rejected by the MOD scanner
    /// ("新版本未通过模组扫描检查"), so every member access goes through ModReflect.
    /// </summary>
    internal sealed class EventBridge
    {
        private static readonly string[] ZeroArgHooks =
        {
            "OnGameLoadedInit", "OnGameLoadedEarly", "OnGameLoadedNormal", "OnGameLoadedLate",
            "OnShutterOpenedEarly", "OnShutterOpenedLate", "OnShutterClosedEarly", "OnShutterClosedLate",
            "OnGoingSleepEarly", "OnGoingSleepLate", "OnWakingUpEarly", "OnWakingUpLate",
            "OnLeavingStoreEarly", "OnLeavingStoreLate", "OnReturningStoreEarly", "OnReturningStoreLate",
            "OnHandlingNightlyServicesEarly", "OnHandlingNightlyServicesLate"
        };

        private static readonly string[] CustomerHooks =
        {
            "OnGenerateCustomerVeryEarly", "OnGenerateCustomerEarly", "OnGenerateCustomerNormal",
            "OnGenerateCustomerLate", "OnGenerateCustomerVeryLate"
        };

        private static readonly string[] InventorHooks =
        {
            "OnPlaceInventorInventoryItemEarly", "OnPlaceInventorInventoryItemLate"
        };

        private static readonly string[] ArriveHooks = { "OnAfterhourArriveEarly", "OnAfterhourArriveLate" };
        private static readonly string[] LeaveHooks = { "OnAfterhourLeaveEarly", "OnAfterhourLeaveLate" };
        private static readonly string[] EventStartHooks = { "OnAfterhourEventStarted" };
        private static readonly string[] EventEndHooks = { "OnAfterhourEventEnded" };
        private static readonly string[] NewGameHooks = { "OnNewGameStarted" };

        /// <summary>All 32 hooks of appendix A (19 zero-argument + 13 argument-carrying).</summary>
        internal static readonly string[] HookNames = BuildHookNames();

        private static string[] BuildHookNames()
        {
            var names = new List<string>();
            names.AddRange(ZeroArgHooks);
            names.AddRange(CustomerHooks);
            names.AddRange(InventorHooks);
            names.AddRange(ArriveHooks);
            names.AddRange(LeaveHooks);
            names.AddRange(EventStartHooks);
            names.AddRange(EventEndHooks);
            names.AddRange(NewGameHooks);
            return names.ToArray();
        }

        private readonly Dictionary<string, Delegate> _subscribed = new Dictionary<string, Delegate>();
        private ModHook _hook;

        public int SubscribedCount
        {
            get { return _subscribed.Count; }
        }

        public int Subscribe(Action<string> onEvent)
        {
            Unsubscribe();
            _hook = ResolveHook();
            if (_hook == null)
            {
                ShLog.Warn("ModHook 实例不存在，稍后重试");
                return 0;
            }

            for (int i = 0; i < ZeroArgHooks.Length; i++)
            {
                string name = ZeroArgHooks[i];
                if (!TryGet(name, out Delegate current)) continue;
                string captured = name;
                Action handler = () => onEvent(captured);
                Combine(name, current, handler);
            }

            Subscribe1<StoreClientManager>(CustomerHooks, onEvent);
            Subscribe1<List<GameItem>>(InventorHooks, onEvent);
            Subscribe1<string>(ArriveHooks, onEvent);
            Subscribe1<string>(LeaveHooks, onEvent);
            Subscribe1<string>(NewGameHooks, onEvent);
            Subscribe2<string, string>(EventStartHooks, onEvent);
            Subscribe2<string, string>(EventEndHooks, onEvent);

            return _subscribed.Count;
        }

        private void Subscribe1<T>(string[] names, Action<string> onEvent)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (!TryGet(name, out Delegate current)) continue;
                string captured = name;
                Action<T> handler = value => onEvent(captured);
                Combine(name, current, handler);
            }
        }

        private void Subscribe2<T1, T2>(string[] names, Action<string> onEvent)
        {
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                if (!TryGet(name, out Delegate current)) continue;
                string captured = name;
                Action<T1, T2> handler = (a, b) => onEvent(captured);
                Combine(name, current, handler);
            }
        }

        private void Combine(string name, Delegate current, Delegate handler)
        {
            try
            {
                ModReflect.Set(_hook, name, Delegate.Combine(current, handler));
                _subscribed[name] = handler;
            }
            catch (Exception e)
            {
                ShLog.Warn("subscribe " + name + ": " + e.Message);
            }
        }

        public int Unsubscribe()
        {
            if (_hook != null)
            {
                foreach (var pair in _subscribed)
                {
                    try
                    {
                        if (!TryGet(pair.Key, out Delegate current)) continue;
                        ModReflect.Set(_hook, pair.Key, Delegate.Remove(current, pair.Value));
                    }
                    catch (Exception e)
                    {
                        ShLog.Warn("unsubscribe " + pair.Key + ": " + e.Message);
                    }
                }
            }
            int removed = _subscribed.Count;
            _subscribed.Clear();
            return removed;
        }

        private bool TryGet(string name, out Delegate value)
        {
            try
            {
                value = ModReflect.Get<Delegate>(_hook, name);
                return true;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        internal static ModHook ResolveHook()
        {
            ModHook hook = ModHook.Instance;
            if (hook == null) hook = UnityEngine.Object.FindObjectOfType<ModHook>();
            return hook;
        }

        internal static string Probe()
        {
            ModHook hook = ResolveHook();
            if (hook == null) return "hook=null";
            int present = 0;
            for (int i = 0; i < HookNames.Length; i++)
            {
                if (ModReflect.Has(hook, HookNames[i])) present++;
            }
            return "hook=yes members=" + present + "/" + HookNames.Length
                   + " type=" + typeof(ModHook).FullName;
        }
    }
}
