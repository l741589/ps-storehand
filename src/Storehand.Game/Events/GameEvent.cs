using System;

namespace Storehand.Events
{
    /// <summary>
    /// One dispatched event snapshot: the native ModHook name plus the optional afterhour
    /// location id captured at dispatch time (SCRIPT_SPEC v0.41 §8.5). A new instance is
    /// created for each native callback, so conditions never read mutable global state later.
    /// </summary>
    public sealed class GameEvent
    {
        public const string TestHook = "test";

        /// <summary>The MOD-dispatched `test` event: not a game hook and carries no fields.</summary>
        public static readonly GameEvent Test = new GameEvent(TestHook, null);

        public GameEvent(string hook, string locationId = null)
        {
            Hook = hook ?? string.Empty;
            Location = string.IsNullOrEmpty(locationId) ? null : locationId;
        }

        /// <summary>Native ModHook name (e.g. OnAfterhourArriveLate), or `test`.</summary>
        public string Hook { get; private set; }

        /// <summary>Internal afterhour location id, or null when the event carries no location.</summary>
        public string Location { get; private set; }

        public bool HasLocation
        {
            get { return Location != null; }
        }

        public bool IsTest
        {
            get { return string.Equals(Hook, TestHook, StringComparison.Ordinal); }
        }

        public override string ToString()
        {
            return Location == null ? Hook : Hook + " location=" + Location;
        }
    }
}
