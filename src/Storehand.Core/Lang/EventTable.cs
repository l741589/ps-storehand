using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// One timing slot of one event. The slot tells which concrete ModHook a trigger word binds
    /// to: `very_before` → VeryEarly, `before` → Early, `on` → all slots, `after` → Late,
    /// `very_after` → VeryLate, `init` → Init (spec v0.30, section 8.4).
    /// </summary>
    public enum HookSlot
    {
        Init = 0,
        VeryEarly = 1,
        Early = 2,
        Normal = 3,
        Late = 4,
        VeryLate = 5
    }

    /// <summary>One event of appendix A: base name plus its concrete hook names.</summary>
    public sealed class EventDef
    {
        private static readonly HookSlot[] SlotOrder =
        {
            HookSlot.Init, HookSlot.VeryEarly, HookSlot.Early,
            HookSlot.Normal, HookSlot.Late, HookSlot.VeryLate
        };

        private readonly string[] _slots = new string[6];

        public EventDef(string baseName)
        {
            BaseName = baseName ?? string.Empty;
        }

        public string BaseName { get; private set; }

        public EventDef At(HookSlot slot, string hookName)
        {
            _slots[(int)slot] = hookName;
            return this;
        }

        public string HookAt(HookSlot slot)
        {
            return _slots[(int)slot];
        }

        public bool Has(HookSlot slot)
        {
            return _slots[(int)slot] != null;
        }

        public string[] HooksFor(TimingWord word)
        {
            var hooks = new List<string>();
            switch (word)
            {
                case TimingWord.VeryBefore:
                    Append(hooks, HookSlot.VeryEarly);
                    break;
                case TimingWord.Before:
                    Append(hooks, HookSlot.Early);
                    break;
                case TimingWord.On:
                    for (int i = 0; i < SlotOrder.Length; i++) Append(hooks, SlotOrder[i]);
                    break;
                case TimingWord.After:
                    Append(hooks, HookSlot.Late);
                    break;
                case TimingWord.VeryAfter:
                    Append(hooks, HookSlot.VeryLate);
                    break;
                case TimingWord.Init:
                    Append(hooks, HookSlot.Init);
                    break;
            }
            return hooks.ToArray();
        }

        public bool Supports(TimingWord word)
        {
            return HooksFor(word).Length > 0;
        }

        /// <summary>Available trigger words, ordered like appendix A, e.g. `before / on / after`.</summary>
        public string[] AvailableTimingWords()
        {
            var words = new List<string>();
            if (Has(HookSlot.Init)) words.Add("init");
            if (Has(HookSlot.VeryEarly)) words.Add("very_before");
            if (Has(HookSlot.Early)) words.Add("before");
            words.Add("on");
            if (Has(HookSlot.Late)) words.Add("after");
            if (Has(HookSlot.VeryLate)) words.Add("very_after");
            return words.ToArray();
        }

        public string AvailableTimingsText()
        {
            return Candidates.Join(AvailableTimingWords());
        }

        private void Append(List<string> hooks, HookSlot slot)
        {
            string hook = _slots[(int)slot];
            if (!string.IsNullOrEmpty(hook)) hooks.Add(hook);
        }

        public override string ToString()
        {
            return BaseName;
        }
    }

    /// <summary>
    /// The event table of appendix A (15 groups / 32 hooks). Event names are matched case
    /// sensitively; hook full names may only be used with `on`.
    /// </summary>
    public sealed class EventTable
    {
        private sealed class HookRef
        {
            public EventDef Event;
            public string HookName;
        }

        private readonly List<EventDef> _definitions = new List<EventDef>();
        private readonly Dictionary<string, EventDef> _byBaseName =
            new Dictionary<string, EventDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, HookRef> _byHookName =
            new Dictionary<string, HookRef>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _byChineseName =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<EventDef> Definitions
        {
            get { return _definitions; }
        }

        public void Add(EventDef definition)
        {
            if (definition == null) return;
            _definitions.Add(definition);
            _byBaseName[definition.BaseName] = definition;

            for (int slot = 0; slot < 6; slot++)
            {
                string hook = definition.HookAt((HookSlot)slot);
                if (string.IsNullOrEmpty(hook)) continue;

                var reference = new HookRef { Event = definition, HookName = hook };
                _byHookName[hook] = reference;

                // Script side full name, e.g. `shutter_closed_late` for OnShutterClosedLate.
                string scriptName = ScriptFullName(definition.BaseName, (HookSlot)slot, hook);
                if (!string.IsNullOrEmpty(scriptName)) _byHookName[scriptName] = reference;
            }
        }

        private static string ScriptFullName(string baseName, HookSlot slot, string hookName)
        {
            string suffix;
            switch (slot)
            {
                case HookSlot.Init: suffix = "Init"; break;
                case HookSlot.VeryEarly: suffix = "VeryEarly"; break;
                case HookSlot.Early: suffix = "Early"; break;
                case HookSlot.Normal: suffix = "Normal"; break;
                case HookSlot.Late: suffix = "Late"; break;
                default: suffix = "VeryLate"; break;
            }

            // Only register a suffix alias when the hook really carries that suffix, so that
            // `on new_game_started` (no Normal suffix) keeps working as a base name.
            if (!hookName.EndsWith(suffix, StringComparison.Ordinal)) return null;

            string snake = suffix;
            switch (slot)
            {
                case HookSlot.VeryEarly: snake = "very_early"; break;
                case HookSlot.VeryLate: snake = "very_late"; break;
                case HookSlot.Init:
                case HookSlot.Early:
                case HookSlot.Normal:
                case HookSlot.Late: snake = suffix.ToLowerInvariant(); break;
            }
            return baseName + "_" + snake;
        }

        public void AddChineseName(string chinese, string baseName)
        {
            if (string.IsNullOrEmpty(chinese) || string.IsNullOrEmpty(baseName)) return;
            _byChineseName[chinese] = baseName;
        }

        public string[] BaseNames()
        {
            var names = new string[_definitions.Count];
            for (int i = 0; i < _definitions.Count; i++) names[i] = _definitions[i].BaseName;
            return names;
        }

        public string BaseNamesText()
        {
            return Candidates.Join(BaseNames());
        }

        /// <summary>
        /// Resolves an event token. `hookName` is non-null when the token was a full hook name
        /// (e.g. `shutter_closed_late`) rather than a base name.
        /// </summary>
        public bool TryResolve(string name, out EventDef definition, out string hookName)
        {
            definition = null;
            hookName = null;
            if (string.IsNullOrEmpty(name)) return false;

            EventDef baseDef;
            if (_byBaseName.TryGetValue(name, out baseDef))
            {
                definition = baseDef;
                return true;
            }

            HookRef hook;
            if (_byHookName.TryGetValue(name, out hook))
            {
                definition = hook.Event;
                hookName = hook.HookName;
                return true;
            }

            string chineseBase;
            if (_byChineseName.TryGetValue(name, out chineseBase) &&
                _byBaseName.TryGetValue(chineseBase, out baseDef))
            {
                definition = baseDef;
                return true;
            }

            return false;
        }

        public static EventTable CreateDefault()
        {
            var table = new EventTable();

            table.Add(new EventDef("customer_generate")
                .At(HookSlot.VeryEarly, "OnGenerateCustomerVeryEarly")
                .At(HookSlot.Early, "OnGenerateCustomerEarly")
                .At(HookSlot.Normal, "OnGenerateCustomerNormal")
                .At(HookSlot.Late, "OnGenerateCustomerLate")
                .At(HookSlot.VeryLate, "OnGenerateCustomerVeryLate"));

            table.Add(new EventDef("game_loaded")
                .At(HookSlot.Init, "OnGameLoadedInit")
                .At(HookSlot.Early, "OnGameLoadedEarly")
                .At(HookSlot.Normal, "OnGameLoadedNormal")
                .At(HookSlot.Late, "OnGameLoadedLate"));

            table.Add(new EventDef("shutter_opened")
                .At(HookSlot.Early, "OnShutterOpenedEarly")
                .At(HookSlot.Late, "OnShutterOpenedLate"));

            table.Add(new EventDef("shutter_closed")
                .At(HookSlot.Early, "OnShutterClosedEarly")
                .At(HookSlot.Late, "OnShutterClosedLate"));

            table.Add(new EventDef("going_sleep")
                .At(HookSlot.Early, "OnGoingSleepEarly")
                .At(HookSlot.Late, "OnGoingSleepLate"));

            table.Add(new EventDef("waking_up")
                .At(HookSlot.Early, "OnWakingUpEarly")
                .At(HookSlot.Late, "OnWakingUpLate"));

            table.Add(new EventDef("leaving_store")
                .At(HookSlot.Early, "OnLeavingStoreEarly")
                .At(HookSlot.Late, "OnLeavingStoreLate"));

            table.Add(new EventDef("returning_store")
                .At(HookSlot.Early, "OnReturningStoreEarly")
                .At(HookSlot.Late, "OnReturningStoreLate"));

            table.Add(new EventDef("nightly_services")
                .At(HookSlot.Early, "OnHandlingNightlyServicesEarly")
                .At(HookSlot.Late, "OnHandlingNightlyServicesLate"));

            table.Add(new EventDef("inventor_place_item")
                .At(HookSlot.Early, "OnPlaceInventorInventoryItemEarly")
                .At(HookSlot.Late, "OnPlaceInventorInventoryItemLate"));

            table.Add(new EventDef("new_game_started")
                .At(HookSlot.Normal, "OnNewGameStarted"));

            table.Add(new EventDef("afterhour_arrive")
                .At(HookSlot.Early, "OnAfterhourArriveEarly")
                .At(HookSlot.Late, "OnAfterhourArriveLate"));

            table.Add(new EventDef("afterhour_leave")
                .At(HookSlot.Early, "OnAfterhourLeaveEarly")
                .At(HookSlot.Late, "OnAfterhourLeaveLate"));

            table.Add(new EventDef("afterhour_event_started")
                .At(HookSlot.Normal, "OnAfterhourEventStarted"));

            table.Add(new EventDef("afterhour_event_ended")
                .At(HookSlot.Normal, "OnAfterhourEventEnded"));

            // Appendix F: Chinese event names are aliases, case has no effect on them.
            table.AddChineseName("关店", "shutter_closed");
            table.AddChineseName("开店", "shutter_opened");
            table.AddChineseName("睡觉", "going_sleep");
            table.AddChineseName("起床", "waking_up");
            table.AddChineseName("离店", "leaving_store");
            table.AddChineseName("回店", "returning_store");
            table.AddChineseName("顾客生成", "customer_generate");
            table.AddChineseName("游戏载入", "game_loaded");
            table.AddChineseName("夜间服务", "nightly_services");
            table.AddChineseName("博士生成物品", "inventor_place_item");
            table.AddChineseName("外出到场", "afterhour_arrive");
            table.AddChineseName("外出离场", "afterhour_leave");
            table.AddChineseName("外出事件开始", "afterhour_event_started");
            table.AddChineseName("外出事件结束", "afterhour_event_ended");
            table.AddChineseName("新游戏开始", "new_game_started");

            return table;
        }
    }

}
