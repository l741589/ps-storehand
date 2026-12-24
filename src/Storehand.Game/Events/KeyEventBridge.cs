using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Menu;
using Storehand.Scripts;
using UnityEngine;

namespace Storehand.Events
{
    // Owned by one script generation. Reload discards all pending releases.
    internal sealed class KeyEventBridge
    {
        private sealed class Binding
        {
            public KeyCode Code;
            public KeyPress Press;
        }

        private readonly List<Binding> bindings = new List<Binding>();

        public KeyEventBridge(ICollection<string> hooks)
        {
            foreach (var press in KeyPress.Bind(hooks))
            {
                string key = press.Chord.Key;
                if (char.IsDigit(key[0])) key = "Alpha" + key;
                else if (key.StartsWith("Num", StringComparison.Ordinal)) key = "Keypad" + key.Substring(3);
                bindings.Add(new Binding
                {
                    Code = (KeyCode)Enum.Parse(typeof(KeyCode), key),
                    Press = press
                });
            }
        }

        public void Reset()
        {
            foreach (var binding in bindings) binding.Press.Reset();
        }

        private static void Dispatch(string hook)
        {
            if (hook != null) ScriptRuntime.HandleEvent(hook);
        }

        public void Tick(bool blocked)
        {
            if (bindings.Count == 0) return;
            if (blocked || !Application.isFocused || EmporiumEntry.Instance == null ||
                PlayerStore.Instance == null || PlayerStore.Instance.IsLoadingSave ||
                KeyBindHelper.SuppressHotkeys || KeyBindHook.TextFocused() ||
                AutosaveHelper.GetPauseMenuReason() != null)
            {
                Reset();
                return;
            }

            var mods = KeyModifiers.None;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) mods |= KeyModifiers.Ctrl;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) mods |= KeyModifiers.Shift;
            if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) mods |= KeyModifiers.Alt;
            foreach (var binding in bindings)
            {
                if (Input.GetKeyDown(binding.Code)) Dispatch(binding.Press.Down(mods));
                if (Input.GetKeyUp(binding.Code)) Dispatch(binding.Press.Up());
            }
        }
    }
}
