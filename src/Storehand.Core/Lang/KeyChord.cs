using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    [Flags]
    public enum KeyModifiers { None = 0, Ctrl = 1, Shift = 2, Alt = 4 }

    public sealed class KeyChord
    {
        private static readonly Dictionary<string, string> Names = BuildNames();
        public readonly string Key;
        public readonly KeyModifiers Modifiers;
        public readonly string DownHook;
        public readonly string UpHook;

        private KeyChord(string key, KeyModifiers mods)
        {
            Key = key;
            Modifiers = mods;
            string name = ((mods & KeyModifiers.Ctrl) != 0 ? "Ctrl+" : "") +
                          ((mods & KeyModifiers.Shift) != 0 ? "Shift+" : "") +
                          ((mods & KeyModifiers.Alt) != 0 ? "Alt+" : "") + key;
            DownHook = "key_down:" + name;
            UpHook = "key_up:" + name;
        }

        private static Dictionary<string, string> BuildNames()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (char c = 'A'; c <= 'Z'; c++) names.Add(c.ToString(), c.ToString());
            for (int i = 0; i <= 9; i++)
            {
                names.Add(i.ToString(), i.ToString());
                names.Add("Num" + i, "Num" + i);
            }
            for (int i = 1; i <= 12; i++) names.Add("F" + i, "F" + i);
            foreach (string name in new[] { "Space", "Tab", "Home", "End" }) names.Add(name, name);
            return names;
        }

        public static KeyChord Parse(string text)
        {
            var parts = text.Split('+');
            KeyModifiers mods = KeyModifiers.None;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                KeyModifiers flag;
                switch (parts[i].Trim().ToUpperInvariant())
                {
                    case "CTRL": flag = KeyModifiers.Ctrl; break;
                    case "SHIFT": flag = KeyModifiers.Shift; break;
                    case "ALT": flag = KeyModifiers.Alt; break;
                    default: return null;
                }
                if ((mods & flag) != 0) return null;
                mods |= flag;
            }
            return Names.TryGetValue(parts[parts.Length - 1].Trim(), out var key)
                ? new KeyChord(key, mods) : null;
        }
    }

    // A release belongs to the chord matched at press time, even for release-only bindings.
    public sealed class KeyPress
    {
        public readonly KeyChord Chord;
        private readonly string downHook, upHook;
        private bool armed;

        private KeyPress(KeyChord chord, bool down, bool up)
        {
            Chord = chord;
            downHook = down ? chord.DownHook : null;
            upHook = up ? chord.UpHook : null;
        }

        public static IEnumerable<KeyPress> Bind(ICollection<string> hooks)
        {
            foreach (string hook in hooks)
            {
                bool down = hook.StartsWith("key_down:", StringComparison.Ordinal);
                if (!down && !hook.StartsWith("key_up:", StringComparison.Ordinal)) continue;
                var chord = KeyChord.Parse(hook.Substring(hook.IndexOf(':') + 1));
                if (chord == null || (!down && hooks.Contains(chord.DownHook))) continue;
                yield return new KeyPress(chord, down, hooks.Contains(chord.UpHook));
            }
        }

        public void Reset() { armed = false; }

        public string Down(KeyModifiers actual)
        {
            armed = actual == Chord.Modifiers;
            return armed ? downHook : null;
        }

        public string Up()
        {
            bool matched = armed;
            Reset();
            return matched ? upHook : null;
        }
    }
}
