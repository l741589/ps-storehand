using System;
using UnityEngine;
using Storehand.Game;

namespace Storehand.Menu
{
    /// <summary>
    /// Registers the script-manager key with the game's own KeyBindHelper so it appears in the
    /// native key settings. Read path uses KeyBindHelper.GetKeyDown, which falls back to the
    /// binding default even when the helper was already loaded before this mod.
    /// </summary>
    internal static class KeyBindHook
    {
        public const string Id = "storehand.script_manager";
        private static bool _added;
        private static KeyCode _fallback = KeyCode.I;

        public static void EnsureRegistered()
        {
            if (_added) return;
            _added = true;
            try
            {
                if (KeyBindHelper.Find(Id) != null) return;

                KeyCode key = KeyCode.I;
                if (KeyBindHelper.IsReserved(key))
                {
                    KeyCode[] candidates = { KeyCode.F9, KeyCode.F10, KeyCode.F11, KeyCode.F7, KeyCode.J };
                    for (int i = 0; i < candidates.Length; i++)
                    {
                        if (!KeyBindHelper.IsReserved(candidates[i])) { key = candidates[i]; break; }
                    }
                }
                _fallback = key;

                KeyBindHelper.Bindings.Add(new KeyBindHelper.Binding
                {
                    id = Id,
                    defaultKey = key,
                    label = delegate { return MenuText.OpenScriptManager; }
                });
                ShLog.Info("[menu] 注册快捷键 " + Id + " = " + key);
            }
            catch (Exception e)
            {
                ShLog.Warn("注册快捷键失败: " + e.Message);
            }
        }

        internal static bool TextFocused()
        {
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            return selected != null && (selected.GetComponentInParent<TMPro.TMP_InputField>()?.isFocused == true ||
                selected.GetComponentInParent<UnityEngine.UI.InputField>()?.isFocused == true);
        }

        public static bool OpenPressed()
        {
            if (TextFocused()) return false;
            EnsureRegistered();
            try
            {
                if (KeyBindHelper.SuppressHotkeys) return false;
                return KeyBindHelper.GetKeyDown(Id);
            }
            catch (Exception)
            {
                return Input.GetKeyDown(_fallback);
            }
        }

        public static string CurrentKeyName()
        {
            EnsureRegistered();
            try
            {
                return KeyBindHelper.KeyName(KeyBindHelper.Get(Id));
            }
            catch (Exception)
            {
                return _fallback.ToString();
            }
        }
    }
}
