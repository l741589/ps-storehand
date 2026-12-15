using System;
using System.Collections.Generic;
using Storehand.Game;

namespace Storehand.Events
{
    /// <summary>
    /// Subscribes to the v0.41 hook set through the game's own ModReflect API. Raw
    /// System.Reflection was rejected by the MOD scanner ("新版本未通过模组扫描检查"), so
    /// every member access goes through ModReflect.
    ///
    /// Only the ten script-facing native hooks of SCRIPT_SPEC appendix A are dispatched to
    /// ScriptRuntime. Three extra hooks are subscribed internally for ScriptStore's load and
    /// save lifecycle (OnGameLoadedInit / OnNewGameStarted / OnGoingSleepLate); they are never
    /// passed to the script engine. OnWakingUpLate is both a script hook and a storage hook.
    /// </summary>
    internal sealed class EventBridge
    {
        /// <summary>Script-facing whitelist: 10 native ModHook names (appendix A).</summary>
        internal static readonly string[] ScriptHookNames =
        {
            "OnShutterOpenedEarly", "OnShutterOpenedLate",
            "OnShutterClosedEarly", "OnShutterClosedLate",
            "OnAfterhourArriveEarly", "OnAfterhourArriveLate",
            "OnAfterhourLeaveEarly", "OnAfterhourLeaveLate",
            "OnGoingSleepEarly", "OnWakingUpLate"
        };

        /// <summary>Script raw names of the same ten hooks, aligned with ScriptHookNames.</summary>
        internal static readonly string[] ScriptRawHookNames =
        {
            "shutter_opened_early", "shutter_opened_late",
            "shutter_closed_early", "shutter_closed_late",
            "afterhour_arrive_early", "afterhour_arrive_late",
            "afterhour_leave_early", "afterhour_leave_late",
            "going_sleep_early", "waking_up_late"
        };

        /// <summary>Internal lifecycle hooks: subscribed, but never dispatched to scripts.</summary>
        internal static readonly string[] InternalHookNames =
        {
            "OnGameLoadedInit", "OnNewGameStarted", "OnGoingSleepLate"
        };

        /// <summary>Actual subscription union: 10 script hooks + 3 internal hooks = 13.</summary>
        internal static readonly string[] HookNames = BuildHookNames();

        private static readonly string[] LocationHooks =
        {
            "OnAfterhourArriveEarly", "OnAfterhourArriveLate",
            "OnAfterhourLeaveEarly", "OnAfterhourLeaveLate"
        };

        private static readonly string[] StringArgHooks = { "OnNewGameStarted" };

        private static readonly HashSet<string> ScriptHookSet =
            new HashSet<string>(ScriptHookNames, StringComparer.Ordinal);

        private static string[] BuildHookNames()
        {
            var names = new List<string>(ScriptHookNames.Length + InternalHookNames.Length);
            names.AddRange(ScriptHookNames);
            names.AddRange(InternalHookNames);
            return names.ToArray();
        }

        internal static bool IsScriptHook(string nativeHookName)
        {
            return !string.IsNullOrEmpty(nativeHookName) && ScriptHookSet.Contains(nativeHookName);
        }

        internal static bool CarriesLocation(string nativeHookName)
        {
            for (int i = 0; i < LocationHooks.Length; i++)
            {
                if (string.Equals(LocationHooks[i], nativeHookName, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>
        /// Resolves a raw script name (`shutter_closed_late`) or a native ModHook name
        /// (`OnShutterClosedLate`) to the native name. Only whitelisted script hooks resolve.
        /// </summary>
        internal static bool TryResolveScriptHook(string name, out string nativeHookName)
        {
            nativeHookName = null;
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < ScriptRawHookNames.Length; i++)
            {
                if (string.Equals(ScriptRawHookNames[i], name, StringComparison.Ordinal))
                {
                    nativeHookName = ScriptHookNames[i];
                    return true;
                }
            }
            for (int i = 0; i < ScriptHookNames.Length; i++)
            {
                if (string.Equals(ScriptHookNames[i], name, StringComparison.Ordinal))
                {
                    nativeHookName = ScriptHookNames[i];
                    return true;
                }
            }
            return false;
        }

        private readonly Dictionary<string, Delegate> _subscribed = new Dictionary<string, Delegate>();
        private ModHook _hook;

        public int SubscribedCount
        {
            get { return _subscribed.Count; }
        }

        /// <summary>
        /// Subscribes all 13 hooks. The callback receives the native hook name and the
        /// location id for afterhour arrive/leave hooks (null for every other hook).
        /// </summary>
        public int Subscribe(Action<string, string> onEvent)
        {
            Unsubscribe();
            _hook = ResolveHook();
            if (_hook == null)
            {
                ShLog.Warn("ModHook 实例不存在，稍后重试");
                return 0;
            }
            if (onEvent == null) return 0;

            for (int i = 0; i < HookNames.Length; i++)
            {
                string name = HookNames[i];
                if (!TryGet(name, out Delegate current)) continue;
                string captured = name;
                Delegate handler;
                if (CarriesLocation(captured))
                {
                    Action<string> located = locationId => onEvent(captured, locationId);
                    handler = located;
                }
                else if (Array.IndexOf(StringArgHooks, captured) >= 0)
                {
                    // OnNewGameStarted(string scenarioId) carries no script field.
                    Action<string> ignored = ignoredArg => onEvent(captured, null);
                    handler = ignored;
                }
                else
                {
                    Action zero = () => onEvent(captured, null);
                    handler = zero;
                }
                Combine(name, current, handler);
            }

            return _subscribed.Count;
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
                   + " script=" + ScriptHookNames.Length + " internal=" + InternalHookNames.Length
                   + " type=" + typeof(ModHook).FullName;
        }
    }
}
