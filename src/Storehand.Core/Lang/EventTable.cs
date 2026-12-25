using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    /// <summary>One canonical public event word with at most two native boundaries.</summary>
    public sealed class EventDef
    {
        private string _beforeHook;
        private string _afterHook;

        public EventDef(string baseName)
        {
            BaseName = baseName ?? string.Empty;
        }

        public string BaseName { get; private set; }

        public bool IsSelfDispatched { get; private set; }

        public EventDef Before(string hook)
        {
            _beforeHook = hook;
            return this;
        }

        public EventDef After(string hook)
        {
            _afterHook = hook;
            return this;
        }

        /// <summary>The MOD-owned test event accepts on as well and still runs exactly once.</summary>
        public EventDef SelfDispatched()
        {
            IsSelfDispatched = true;
            return this;
        }

        public string[] HooksFor(TimingWord word)
        {
            var hooks = new List<string>();
            switch (word)
            {
                case TimingWord.Before:
                    Append(hooks, _beforeHook);
                    break;
                case TimingWord.After:
                    Append(hooks, _afterHook);
                    break;
                case TimingWord.On:
                    if (IsSelfDispatched) Append(hooks, _beforeHook);
                    break;
            }
            return hooks.ToArray();
        }

        public bool Supports(TimingWord word)
        {
            return HooksFor(word).Length > 0;
        }

        /// <summary>Available trigger words, e.g. `before / after` or `before / after / on` for test.</summary>
        public string[] AvailableTimingWords()
        {
            var words = new List<string>();
            if (!string.IsNullOrEmpty(_beforeHook)) words.Add("before");
            if (!string.IsNullOrEmpty(_afterHook)) words.Add("after");
            if (IsSelfDispatched) words.Add("on");
            return words.ToArray();
        }

        public string AvailableTimingsText()
        {
            return Candidates.Join(AvailableTimingWords());
        }

        private static void Append(List<string> hooks, string hook)
        {
            if (!string.IsNullOrEmpty(hook)) hooks.Add(hook);
        }

        public override string ToString()
        {
            return BaseName;
        }
    }

    /// <summary>
    /// The event table of SCRIPT_SPEC v0.41 appendix A: five public semantic events,
    /// ten exact native hooks usable only with on, and test. Localized aliases are loaded
    /// from the shared root/event alias configuration, never hardcoded here.
    /// </summary>
    public sealed class EventTable
    {
        private static readonly string[] CanonicalNames =
        {
            "open_store", "close_store", "travel", "return", "sleep", "test"
        };

        private static readonly string[] RawNames =
        {
            "shutter_opened_early", "shutter_opened_late",
            "shutter_closed_early", "shutter_closed_late",
            "afterhour_arrive_early", "afterhour_arrive_late",
            "afterhour_leave_early", "afterhour_leave_late",
            "going_sleep_early", "waking_up_late"
        };

        public static IEnumerable<string> CatalogIds => CanonicalNames;
        private static readonly AliasDomain Aliases =
            new AliasDomain("event", "Event", CanonicalNames, RawNames, IsScriptIdentifier);

        private readonly List<EventDef> _definitions = new List<EventDef>();
        private readonly Dictionary<string, EventDef> _byName =
            new Dictionary<string, EventDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _rawHooks =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _legacy =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<EventDef> Definitions
        {
            get { return _definitions; }
        }

        public void Add(EventDef definition)
        {
            if (definition == null) return;
            _definitions.Add(definition);
            _byName[definition.BaseName] = definition;
        }

        internal static void ReloadAliases(IEnumerable<AliasEntry> entries, Action<string> warn)
        {
            Aliases.Reload(entries, warn);
        }

        private static bool IsScriptIdentifier(string text)
        {
            if (string.IsNullOrEmpty(text) || !(text[0] == '_' || char.IsLetter(text[0]))) return false;
            for (int i = 1; i < text.Length; i++)
            {
                if (text[i] != '_' && !char.IsLetterOrDigit(text[i])) return false;
            }
            return true;
        }

        /// <summary>Registers an exact native hook script name; raw hooks never accept before/after.</summary>
        public void AddRawHook(string scriptName, string nativeHookName)
        {
            if (string.IsNullOrEmpty(scriptName) || string.IsNullOrEmpty(nativeHookName)) return;
            _rawHooks[scriptName] = nativeHookName;
        }

        /// <summary>
        /// Registers an old public event name. A non-empty replacement is only a migration hint;
        /// removed events map to null.
        /// </summary>
        public void AddLegacy(string oldName, string replacement)
        {
            if (string.IsNullOrEmpty(oldName)) return;
            _legacy[oldName] = replacement;
        }

        public bool TryGetLegacy(string name, out string replacement)
        {
            replacement = null;
            return !string.IsNullOrEmpty(name) && _legacy.TryGetValue(name, out replacement);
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
        /// Resolves a script event token. Public English/Chinese names return the definition with
        /// hookName == null. A whitelisted native script name returns hookName set to the ModHook
        /// member and definition == null.
        /// </summary>
        public bool TryResolve(string name, out EventDef definition, out string hookName, bool aliases = true)
        {
            definition = null;
            hookName = null;
            if (string.IsNullOrEmpty(name)) return false;

            EventDef publicDef;
            if (_byName.TryGetValue(name, out publicDef))
            {
                definition = publicDef;
                return true;
            }

            string canonical;
            if (aliases && Aliases.TryResolve(name, out canonical) && _byName.TryGetValue(canonical, out publicDef))
            {
                definition = publicDef;
                return true;
            }

            string native;
            if (_rawHooks.TryGetValue(name, out native))
            {
                hookName = native;
                return true;
            }
            return false;
        }

        public static EventTable CreateDefault()
        {
            var table = new EventTable();

            table.Add(new EventDef("open_store")
                .Before("OnShutterOpenedEarly")
                .After("OnShutterOpenedLate"));
            table.Add(new EventDef("close_store")
                .Before("OnShutterClosedEarly")
                .After("OnShutterClosedLate"));
            table.Add(new EventDef("travel")
                .Before("OnAfterhourArriveEarly")
                .After("OnAfterhourArriveLate"));
            table.Add(new EventDef("return")
                .Before("OnAfterhourLeaveEarly")
                .After("OnAfterhourLeaveLate"));
            table.Add(new EventDef("sleep")
                .Before("OnGoingSleepEarly")
                .After("OnWakingUpLate"));
            table.Add(new EventDef("test")
                .Before("test")
                .After("test")
                .SelfDispatched());

            // The only native hooks a script may name directly with `on`.
            table.AddRawHook("shutter_opened_early", "OnShutterOpenedEarly");
            table.AddRawHook("shutter_opened_late", "OnShutterOpenedLate");
            table.AddRawHook("shutter_closed_early", "OnShutterClosedEarly");
            table.AddRawHook("shutter_closed_late", "OnShutterClosedLate");
            table.AddRawHook("afterhour_arrive_early", "OnAfterhourArriveEarly");
            table.AddRawHook("afterhour_arrive_late", "OnAfterhourArriveLate");
            table.AddRawHook("afterhour_leave_early", "OnAfterhourLeaveEarly");
            table.AddRawHook("afterhour_leave_late", "OnAfterhourLeaveLate");
            table.AddRawHook("going_sleep_early", "OnGoingSleepEarly");
            table.AddRawHook("waking_up_late", "OnWakingUpLate");

            // v0.40 public names: keep migration hints, never accept them as events.
            table.AddLegacy("shutter_opened", "open_store");
            table.AddLegacy("shutter_closed", "close_store");
            table.AddLegacy("afterhour_arrive", "travel");
            table.AddLegacy("afterhour_leave", "return");
            table.AddLegacy("going_sleep", "sleep");
            table.AddLegacy("waking_up", "sleep");
            table.AddLegacy("game_loaded", null);
            table.AddLegacy("new_game_started", null);
            table.AddLegacy("leaving_store", null);
            table.AddLegacy("returning_store", "return");
            table.AddLegacy("nightly_services", null);
            table.AddLegacy("customer_generate", null);
            table.AddLegacy("inventor_place_item", null);
            table.AddLegacy("afterhour_event_started", null);
            table.AddLegacy("afterhour_event_ended", null);

            return table;
        }
    }
}
