using System;
using System.Collections.Generic;
using Storehand.Game;

namespace Storehand.Events
{
    /// <summary>
    /// Subscribes to the zero-argument ModHook delegates through the game's own ModReflect API.
    /// Raw System.Reflection was rejected by the MOD scanner ("新版本未通过模组扫描检查"),
    /// so every member access goes through ModReflect, which is the sanctioned path.
    /// </summary>
    internal sealed class EventBridge
    {
        // Only zero-argument hooks are wired here; arg-carrying hooks (customers, inventor,
        // afterhour) need matching generic delegates and come later.
        internal static readonly string[] HookNames =
        {
            "OnGameLoadedInit", "OnGameLoadedEarly", "OnGameLoadedNormal", "OnGameLoadedLate",
            "OnShutterOpenedEarly", "OnShutterOpenedLate", "OnShutterClosedEarly", "OnShutterClosedLate",
            "OnGoingSleepEarly", "OnGoingSleepLate", "OnWakingUpEarly", "OnWakingUpLate",
            "OnLeavingStoreEarly", "OnLeavingStoreLate", "OnReturningStoreEarly", "OnReturningStoreLate",
            "OnHandlingNightlyServicesEarly", "OnHandlingNightlyServicesLate", "OnLootTablesLoaded"
        };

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

            for (int i = 0; i < HookNames.Length; i++)
            {
                string name = HookNames[i];
                if (!TryGet(name, out Delegate current)) continue;

                string captured = name;
                Action handler = () => onEvent(captured);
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
            return _subscribed.Count;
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
