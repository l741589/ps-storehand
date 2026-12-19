using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Game;
using Storehand.Scripts;
using UnityEngine;

namespace Storehand.Menu
{
    // The hint is destroyed at frame end, after the selection click has been dispatched.
    internal sealed class ItemPickInputGuard : MonoBehaviour
    {
        private InputActionManager _actions;

        private void Awake()
        {
            var actions = InputActionManager.current;
            if (actions == null || !actions.enabled) return;
            _actions = actions;
            actions.enabled = false;
        }

        private void OnDestroy()
        {
            if (_actions != null) _actions.enabled = true;
        }
    }

    public sealed partial class ScriptMenuWindow
    {
        private int _caret = -1;
        private bool _restoreCaret, _inserting, _picking;

        private void BeginInsertion()
        {
            if (_dialog != null) return;
            bool zh = MenuText.Chinese;
            if (CurrentName() == null || _caret < 0 || _caret > _editor.input.text.Length)
            {
                SetStatus(zh ? "请先在代码框中放置光标。" : "Place the cursor in the code editor first.", StatusErrorColor);
                return;
            }
            var b = NewWindow(DialogId + ".pick", zh ? "选择物品" : "Select item", 460, 118);
            if (b == null) return;
            b.AddLabel(zh ? "左键选择物品，右键或 Esc 取消" : "Click an item. Right-click or Esc to cancel.", "hint");
            b.OnClose(CloseDialog);
            _dialog = b.Show();
            _dialog.Rect.gameObject.AddComponent<ItemPickInputGuard>();
            _dialog.SetPosition(new Vector2(0, 250));
            _inserting = _picking = true;
            _window.Hide();
        }

        private bool TickInsertion()
        {
            if (!_inserting)
            {
                if (IsInputFocused)
                {
                    var input = _editor.input;
                    _scrollFixFrames = 0;
                    if (_restoreCaret)
                    {
                        input.stringPosition = _caret;
                        _restoreCaret = false;
                    }
                    _caret = input.stringPosition;
                }
                return false;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || (_picking && Input.GetMouseButtonDown(1)))
            {
                CloseDialog();
                return true;
            }
            if (!_picking || !Input.GetMouseButtonDown(0)) return true;
            var store = StoreUIManager.Instance;
            if (store != null && store.hoveringStoreUI) return true;
            if (RectTransformUtility.RectangleContainsScreenPoint(_dialog.Rect, Input.mousePosition,
                _dialog.Rect.GetComponentInParent<Canvas>().worldCamera)) return true;
            var item = RenderHandler.RaycastElement<GameItem>(Input.mousePosition, null);
            if (item == null) return true;
            CloseDialog();
            try { ShowItemOptions(item); }
            catch (Exception ex)
            {
                SetStatus(ex.Message, StatusErrorColor);
                ShLog.Warn("insert item: " + ex);
            }
            return true;
        }

        private static string QuoteName(string value) =>
            "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                .Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";

        private void ShowItemOptions(GameItem item)
        {
            bool zh = MenuText.Chinese;
            var file = Parser.Parse(_editor.input.text, CurrentName());
            var language = new ScriptTranslations(ProviderRuntime.Registry).For(file);
            var b = NewWindow(DialogId + ".item", zh ? "插入物品" : "Insert item", 600, 540);
            if (b == null) return;
            b.OnClose(CloseDialog);
            var cores = new List<string> { "`" + item.uniqueId + "`", "`" + item.identifier + "`" };
            var labels = new List<string> { "UID  " + cores[0], (zh ? "内部名  " : "Internal  ") + cores[1] };
            bool renamed = GeneralHelper.HasCustomName(item);
            string name = renamed ? item.GetDisplayName(true) : language.Display("item", item.identifier);
            if (renamed || name != item.identifier)
            {
                cores.Add(QuoteName(name));
                labels.Add((renamed ? (zh ? "用户改名  " : "Custom  ") : (zh ? "本地化名  " : "Localized  ")) + name);
            }
            int core = 0;
            b.AddLabel(zh ? "核心名（单选）" : "Core name", "core_label");
            b.AddDropdown(labels, 0, i => core = i, "core");
            b.AddLabel(zh ? "附加名（多选）" : "Modifiers (optional)", "mods");
            b.BeginScroll(282);
            var parts = new List<string>();
            void Option(string prefix, string value, bool localized)
            {
                int index = parts.Count;
                parts.Add("");
                string token = prefix + (localized ? QuoteName(value) : value);
                b.AddToggle((localized ? (zh ? "本地化名  " : "Localized  ") : (zh ? "原名  " : "Original  ")) + token,
                    false, on => parts[index] = on ? token : "", "part" + index);
            }
            void Add(string prefix, string domain, string id)
            {
                Option(prefix, id, false);
                string translated = language.Display(domain, id);
                if (translated != id) Option(prefix, translated, true);
            }
            if (item.itemTypes != null)
                foreach (string type in item.itemTypes) Add("@", "storehand/itemType", type);
            var state = item.modifiedState ?? item.state;
            if (state?.dict != null)
                foreach (var pair in state.dict)
                    if (pair.Value != null && pair.Value.valueEnabled) Add("#", "storehand/itemTag", pair.Key);
            b.End();
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(zh ? "插入" : "Insert", () =>
            {
                CloseDialog();
                var input = _editor.input;
                string token = cores[core] + string.Concat(parts);
                input.text = input.text.Insert(_caret, token);
                _caret += token.Length;
                _restoreCaret = true;
                input.ActivateInputField();
            }, "insert");
            b.Last.SetFixedWidth(DialogButtonWidth);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(DialogButtonWidth);
            b.End();
            _dialog = b.Show();
            _inserting = true;
            _window.Hide();
        }
    }
}
