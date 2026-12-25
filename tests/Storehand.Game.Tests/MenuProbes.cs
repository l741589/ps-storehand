using System;
using System.Linq;
using Storehand.Core.Lang;
using Storehand.Scripts;
using Storehand.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

namespace Storehand.Menu
{
    public sealed partial class ScriptMenuWindow
    {
        internal bool ProbeOptions(GameItem item, ScriptLanguage language)
        {
            Open();
            try
            {
                var original = _window.Rect.anchoredPosition;
                _window.SetPosition(new Vector2(5000f, -5000f));
                FitWindow(_window);
                var corrected = _window.Rect.anchoredPosition;
                _window.SetPosition(original);
                if (Mathf.Abs(corrected.x) >= 5000 || Mathf.Abs(corrected.y) >= 5000) return false;
                ShowDiagnostics();
                if (_dialog == null) return false;
                CloseDialog();
                ShowItemOptions(item, language);
                var picker = _dialog.Get("language").dropdown;
                var preview = _dialog.Get("preview").text;
                var core = _dialog.Get("core").dropdown;
                var labels = core.options.Select(o => o.text).ToArray();
                if (picker.value != 1 || picker.options.Count != 4 || !picker.options[0].text.EndsWith("(0)")) return false;
                foreach (var page in language.Pages())
                {
                    string name = page.Display("items/name", item.identifier);
                    if (name == item.identifier || !labels.Contains(QuoteName(name))) return false;
                }
                core.value = 2;
                picker.value = 0;
                var first = _dialog.Get("option0").toggle;
                first.isOn = true;
                string selected = preview.text;
                picker.value = 2;
                if (first.gameObject.activeInHierarchy || preview.text != selected ||
                    !picker.options[0].text.EndsWith("(1)") || core.value != 2 ||
                    !labels.SequenceEqual(core.options.Select(o => o.text))) return false;
                Canvas.ForceUpdateCanvases();
                preview.ForceMeshUpdate();
                var last = preview.textInfo.characterInfo[preview.textInfo.characterCount - 1];
                var click = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(null,
                        preview.transform.TransformPoint((last.bottomLeft + last.topRight) * 0.5f)),
                    button = PointerEventData.InputButton.Left
                };
                var handler = preview.GetComponent<InsertPreview>();
                handler.OnPointerClick(click);
                if (preview.text != selected) return false;
                click.button = PointerEventData.InputButton.Right;
                handler.OnPointerClick(click);
                picker.value = 0;
                return !first.isOn && preview.text == labels[2] && picker.options.All(o => o.text.EndsWith("(0)"));
            }
            finally { AttemptClose(); }
        }

        internal bool ProbeDialogs(string valid, string invalid)
        {
            _selected = _names.IndexOf(valid);
            if (_selected < 0) return false;
            LoadSelectedDraft();
            TestCurrent();
            if (HasDialog || ScriptRuntime.LastTestBlockCount != 2) return false;
            _selected = _names.IndexOf(invalid);
            if (_selected < 0) return false;
            LoadSelectedDraft();
            TestCurrent();
            if (!HasDialog) return false;
            HandleEscape();
            foreach (Action show in new Action[] { StartNew, RequestDelete, ShowDiagnostics })
            {
                show();
                if (!HasDialog) return false;
                HandleEscape();
                if (!IsOpen || HasDialog) return false;
            }
            return true;
        }
    }
}
