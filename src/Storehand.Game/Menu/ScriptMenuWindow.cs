using System;
using System.Collections.Generic;
using Storehand.Game;
using Storehand.Scripts;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;

namespace Storehand.Menu
{
    /// <summary>
    /// Script manager built on the game's own CustomUI framework (CustomUIManager /
    /// CustomUIBuilder), so the window uses the native paper/meta style.
    /// </summary>
    public sealed class ScriptMenuWindow
    {
        private const string WindowId = "storehand.script_manager";
        private const string DialogId = "storehand.script_manager.dialog";

        private bool _open;
        private bool _rebuilding;
        private CustomUIWindow _window;
        private CustomUIElement _editor;
        private CustomUIElement _status;
        private CustomUIElement _dirtyLabel;
        private CustomUIElement _selectionLabel;
        private CustomUIWindow _dialog;
        private CustomUIElement _nameInput;

        private List<string> _names = new List<string>();
        private int _selected = -1;
        private string _draft;
        private string _savedText;
        private bool _dirty;
        private float _nextEscapeCheck;
        private int _scrollFixFrames;

        private enum Pending { None, Switch, Close, Refresh }
        private Pending _pending = Pending.None;
        private int _pendingSelect = -1;

        public bool IsOpen { get { return _open; } }
        public bool HasDialog { get { return _dialog != null; } }

        public bool IsInputFocused
        {
            get { return _editor != null && _editor.input != null && _editor.input.isFocused; }
        }

        // Native UI is not immediate mode; Draw remains as the driver hook.
        public void Draw() { }

        public void Toggle()
        {
            if (_open) AttemptClose();
            else Open();
        }

        public void Open()
        {
            if (_open)
            {
                if (_window != null) _window.BringToFront();
                return;
            }
            _open = true;
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
            MenuText.Invalidate();
            RefreshList();
            LoadSelectedDraft();
            BuildWindow();
            ShLog.Info("[menu] open slot=" + ScriptStore.CurrentSlot() + " scripts=" + _names.Count);
        }

        public void Tick()
        {
            if (!_open) return;
            if (_scrollFixFrames > 0 && _editor != null && _editor.input != null && !_editor.input.isFocused)
            {
                ScrollEditorToTop();
                _scrollFixFrames--;
            }
            if (_editor != null && _editor.input != null && _editor.input.isFocused && Input.GetKeyDown(KeyCode.Tab))
            {
                InsertTab();
            }
            if (_dialog != null) return;
            if (Time.realtimeSinceStartup < _nextEscapeCheck) return;
            _nextEscapeCheck = Time.realtimeSinceStartup + 0.1f;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                AttemptClose();
            }
        }

        public void AttemptClose()
        {
            if (!_open) return;
            if (_dirty)
            {
                _pending = Pending.Close;
                ShowUnsavedDialog();
                return;
            }
            CloseNow();
        }

        private void CloseNow()
        {
            SavePlacement();
            CloseDialog();
            _open = false;
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
            _rebuilding = true;
            if (_window != null)
            {
                _window.Close();
                _window = null;
            }
            _editor = null;
            _status = null;
            _dirtyLabel = null;
            _selectionLabel = null;
            _rebuilding = false;
            ShLog.Info("[menu] close");
        }

        // ------------------------------------------------------------- build

        private CustomUIBuilder NewWindow(string id, string title, float width, float height)
        {
            CustomUIManager manager = CustomUIManager.Instance;
            if (manager == null)
            {
                ShLog.Warn("script menu: CustomUIManager missing");
                return null;
            }
            if (manager.IsOpen(id)) manager.CloseWindow(id);
            string layer = StoreUIManager.Instance != null ? CustomUIManager.LAYER_META : CustomUIManager.LAYER_MENU;
            CustomUIBuilder builder = manager.CreateWindow(id, title, layer, null, CustomUIManager.Style.Auto);
            builder.SetSize(width, height);
            builder.Center();
            builder.SetDraggable(true);
            builder.SetCloseOnEscape(false);
            return builder;
        }

        private void BuildWindow()
        {
            CustomUIBuilder b = NewWindow(WindowId, MenuText.Title, 980f, 700f);
            if (b == null)
            {
                _open = false;
                return;
            }
            b.OnClose(OnNativeClosed);

            b.BeginRow(12f, TextAnchor.UpperLeft);
            BuildLeftColumn(b);
            BuildRightColumn(b);
            b.End();

            _window = b.Show();
            _window.SetSize(980f, 600f);
            _window.BringToFront();
            InstallCloseGuard();
            RestorePlacement();
            _scrollFixFrames = 8;
            ScrollEditorToTop();
        }

        private void InsertTab()
        {
            TMP_InputField input = _editor.input;
            string text = input.text ?? "";
            int position = Mathf.Clamp(input.caretPosition, 0, text.Length);
            const string indent = "    ";
            input.text = text.Insert(position, indent);
            input.caretPosition = position + indent.Length;
            input.selectionAnchorPosition = input.caretPosition;
            OnEditorChanged(input.text);
        }

        private void InstallCloseGuard()
        {
            if (_window == null || _window.frame == null || _window.frame.closeButton == null) return;
            Button close = _window.frame.closeButton;
            close.onClick.RemoveAllListeners();
            close.onClick.AddListener(AttemptClose);
        }

        private void ScrollEditorToTop()
        {
            if (_editor == null || _editor.input == null) return;
            _editor.input.caretPosition = 0;
            _editor.input.selectionAnchorPosition = 0;
            if (_editor.input.textViewport != null)
            {
                _editor.input.textViewport.anchoredPosition = Vector2.zero;
            }
            _editor.input.ForceLabelUpdate();
            _editor.input.MoveTextStart(false);
            Canvas.ForceUpdateCanvases();
        }

        private static string FitName(string name, TMP_Text text, float maxWidth)
        {
            if (text == null || string.IsNullOrEmpty(name)) return name;
            if (text.GetPreferredValues(name).x <= maxWidth) return name;
            string trimmed = name;
            while (trimmed.Length > 1)
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1);
                if (text.GetPreferredValues(trimmed + "…").x <= maxWidth-8f) break;
            }
            return trimmed + "…";
        }

        private static void PadText(CustomUIElement element)
        {
            if (element == null || element.text == null) return;
            element.text.margin = new Vector4(8f, 6f, 8f, 6f);
            element.text.alignment = TextAlignmentOptions.Center;
            element.text.fontSize=18f;
        }

        private static void SizeButton(CustomUIElement element, float width, float height)
        {
            if (element == null) return;
            PadText(element);
            element.SetPreferredSize(width, height);
            LayoutElement layout = element.root != null ? element.root.GetComponent<LayoutElement>() : null;
            if (layout != null)
            {
                layout.minWidth = width;
                layout.minHeight = height;
                layout.preferredWidth = width;
                layout.preferredHeight = height;
            }
        }

        private static LayoutElement EnsureLayout(GameObject target)
        {
            if (target == null) return null;
            LayoutElement layout = target.GetComponent<LayoutElement>();
            if (layout == null) layout = target.AddComponent<LayoutElement>();
            return layout;
        }

        /// <summary>
        /// VerticalLayoutGroup shrinks every child towards its min height when the sum of
        /// preferred heights exceeds the panel (LayoutGroup.SetChildrenAlongAxis uses
        /// Mathf.Lerp(min, preferred, minMaxLerp)). Giving the row contents
        /// minHeight == preferredHeight makes the row's computed min and preferred height
        /// equal, so a long editor text cannot squeeze the title or button rows.
        /// </summary>
        private static void PinHeight(CustomUIElement element, float height)
        {
            if (element == null) return;
            LayoutElement layout = EnsureLayout(element.root);
            if (layout == null) return;
            layout.minHeight = height;
            layout.preferredHeight = height;
            layout.flexibleHeight = 0f;
        }

        private void BuildLeftColumn(CustomUIBuilder b)
        {
            b.BeginPanel(272f, 540f, TextAnchor.UpperLeft, 8f, 6f, "leftPanel");
            b.BeginGrid(2, 120f, 40f, 8f);
            b.AddButton(MenuText.New, StartNew, "new");
            PadText(b.Last);
            b.AddButton(MenuText.Refresh, RequestRefresh, "refresh");
            PadText(b.Last);
            b.End();
            //b.AddSpace(4f);

            b.BeginScrollFlexible(470f);
            if (_names.Count == 0)
            {
                b.AddLabel(MenuText.NoScripts, "empty");
            }
            else
            {
                for (int i = 0; i < _names.Count; i++)
                {
                    int index = i;
                    b.AddButton(_names[i], () => SelectScript(index), "script_" + i);
                    CustomUIElement button = b.Last;
                    if (button == null) continue;
                    SizeButton(button, 216f-16f, 40f);
                    if (button.text != null) button.text.text = FitName(_names[i], button.text, 208f);
                    if (button.button != null)
                    {
                        Graphic graphic = button.button.targetGraphic;
                        if (graphic != null)
                        {
                            graphic.color = i == _selected
                                ? new Color(1f, 1f, 0.5f, 1f)
                                : Color.white;
                        }
                    }
                }
            }
            b.AddSpace(10f);
            b.End();
            b.End();
        }

        private void BuildRightColumn(CustomUIBuilder b)
        {

            b.BeginPanel(660f, 540f, TextAnchor.UpperLeft, 8f, 8f, "rightPanel");            
            b.BeginRow(16f, TextAnchor.MiddleLeft);
            _selectionLabel = b.AddLabel(CurrentName() ?? "", "selectedName").Last;
            if (_selectionLabel != null) {
                _selectionLabel.SetPreferredSize(500f, 26f);
                PinHeight(_selectionLabel, 26f);
            }
            _dirtyLabel = b.AddLabel(MenuText.Dirty, "dirty").Last;
            if (_dirtyLabel != null)
            {
                _dirtyLabel.SetTextColor(new Color(1f, 0.72f, 0.35f));
                _dirtyLabel.SetVisible(_dirty);
                PinHeight(_dirtyLabel, 26f);
            }
            b.End();

            b.AddInput("", _draft ?? "", null, "editor", OnEditorChanged);
            _editor = b.Last;
            if (_editor != null && _editor.input != null)
            {
                _editor.input.lineType = TMP_InputField.LineType.MultiLineNewline;
                if (_editor.input.textComponent != null)
                {
                    _editor.input.textComponent.alignment = TextAlignmentOptions.TopLeft;
                    _editor.input.textComponent.verticalAlignment = VerticalAlignmentOptions.Top;
                }
                if (_editor.input.textComponent != null)
                {
                    _editor.input.textComponent.enableWordWrapping = false;
                }
                LayoutElement editorLayout = EnsureLayout(_editor.root);
                if (editorLayout != null)
                {
                    // TMP_InputField implements ILayoutElement too: layoutPriority 1 and
                    // preferredHeight = viewport + textComponent.preferredHeight. With equal
                    // priority LayoutUtility picks the larger value, so the text height leaks
                    // into the panel and squeezes its siblings. Priority 2 makes this
                    // LayoutElement the only height source; the input keeps scrolling inside
                    // its fixed rect.
                    editorLayout.minHeight = 160f;
                    editorLayout.preferredWidth = 640f;
                    editorLayout.preferredHeight = 360f;
                    editorLayout.flexibleWidth = 1f;
                    editorLayout.flexibleHeight = 1f;
                    editorLayout.layoutPriority = 2;
                }
                Scrollbar[] bars = _editor.root.GetComponentsInChildren<Scrollbar>(true);
                ShLog.Info("editor scrollbars=" + bars.Length);
                //if (bars.Length > 0) _editor.input.verticalScrollbar = bars[0];
                //_editor.input.caretPosition = 0;
                //_editor.input.selectionAnchorPosition = 0;
            }

            b.AddSpace(6f);
            b.BeginRow(8f, TextAnchor.MiddleLeft);
            b.AddButton(MenuText.Save, () => SaveCurrent(true), "save");
            SizeButton(b.Last, 110f, 40f);
            b.AddButton(MenuText.Test, TestCurrent, "test");
            SizeButton(b.Last, 110f, 40f);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Delete, RequestDelete, "delete");
            SizeButton(b.Last, 110f, 40f);
            b.AddButton(MenuText.Close, AttemptClose, "close");
            SizeButton(b.Last, 90f, 40f);
            b.End();

            b.AddSpace(4f);
            _status = b.AddLabel("", "status").Last;
            if (_status != null)
            {
                _status.SetPreferredSize(660f, 44f);
                PinHeight(_status, 44f);
                LayoutElement statusLayout = EnsureLayout(_status.root);
                if (statusLayout != null)
                {
                    // Same reason as the editor: a long status line must not grow the
                    // row and push the panels around.
                    statusLayout.layoutPriority = 2;
                    statusLayout.preferredWidth = 660f;
                    statusLayout.flexibleWidth = 0f;
                }
            }
            b.End();
        }

        private void Rebuild()
        {
            if (!_open) return;
            Vector2 position = _window != null && _window.Rect != null
                ? _window.Rect.anchoredPosition
                : new Vector2(float.NaN, float.NaN);
            _rebuilding = true;
            CloseDialog();
            if (_window != null)
            {
                _window.Close();
                _window = null;
            }
            _editor = null;
            _status = null;
            _dirtyLabel = null;
            _selectionLabel = null;
            BuildWindow();
            if (!float.IsNaN(position.x) && _window != null && _window.Rect != null)
            {
                _window.SetPosition(position);
            }
            _rebuilding = false;
        }

        private void OnNativeClosed()
        {
            if (_rebuilding) return;
            _open = false;
            _window = null;
            _editor = null;
            _status = null;
            _dirtyLabel = null;
            _selectionLabel = null;
            ShLog.Info("[menu] close (native)");
        }

        // ------------------------------------------------------------ actions

        private string CurrentName()
        {
            return _selected >= 0 && _selected < _names.Count ? _names[_selected] : null;
        }

        private void LoadSelectedDraft()
        {
            if (_selected < 0 || _selected >= _names.Count) { _draft = ""; _savedText = ""; _dirty = false; return; }
            _draft = ScriptStore.Read(_names[_selected]) ?? "";
            _savedText = _draft;
            _dirty = false;
        }

        private void RefreshList()
        {
            _names = ScriptStore.ListScriptNames();
            if (_selected >= _names.Count) _selected = _names.Count - 1;
            if (_selected < 0 && _names.Count > 0) _selected = 0;
        }

        private void SelectScript(int index)
        {
            if (index == _selected) return;
            if (_dirty)
            {
                _pending = Pending.Switch;
                _pendingSelect = index;
                ShowUnsavedDialog();
                return;
            }
            SelectNow(index);
        }

        private void SelectNow(int index)
        {
            if (index < 0 || index >= _names.Count) return;
            _selected = index;
            _draft = ScriptStore.Read(_names[index]) ?? "";
            _savedText = _draft;
            _dirty = false;
            Rebuild();
            SetStatus(MenuText.StatusReady, new Color(0.7f, 0.9f, 0.7f));
        }

        private void OnEditorChanged(string text)
        {
            _draft = text;
            bool dirty = !string.Equals(_draft, _savedText, StringComparison.Ordinal);
            if (dirty != _dirty)
            {
                _dirty = dirty;
                if (_dirtyLabel != null) _dirtyLabel.SetVisible(dirty);
                if (_window != null) _window.SetTitle(MenuText.Title + (dirty ? " *" : ""));
            }
        }

        private void SaveCurrent(bool rebuild)
        {
            string name = CurrentName();
            if (name == null) return;
            if (!ScriptStore.Write(name, _draft ?? ""))
            {
                SetStatus(MenuText.Errors(1), new Color(1f, 0.5f, 0.5f));
                return;
            }
            _savedText = _draft ?? "";
            _dirty = false;
            if (_dirtyLabel != null) _dirtyLabel.SetVisible(false);
            if (_window != null) _window.SetTitle(MenuText.Title);
            SetStatus(MenuText.Saved, new Color(0.7f, 0.9f, 0.7f));
            ScriptRuntime.Load();
            if (rebuild) Rebuild();
        }

        private void TestCurrent()
        {
            string name = CurrentName();
            if (name == null) return;
            if (_dirty) SaveCurrent(false);
            ScriptRuntime.Reload(out List<Storehand.Core.Lang.CompileResult> results);
            List<string> errors = new List<string>();
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].File == null || results[i].File.Path == null) continue;
                if (!results[i].File.Path.StartsWith(name, StringComparison.Ordinal)) continue;
                for (int d = 0; d < results[i].Diagnostics.Count; d++)
                {
                    errors.Add("L" + results[i].Diagnostics[d].Line + ": " + results[i].Diagnostics[d].Message);
                }
            }
            if (errors.Count > 0)
            {
                ShowMessageDialog(MenuText.TestErrorTitle, string.Join("\n", errors.ToArray()));
                return;
            }
            int blocks = ScriptRuntime.TriggerTestEvent(name);
            SetStatus(MenuText.TestResult(blocks, 0), new Color(0.7f, 0.9f, 0.7f));
        }

        private void RequestRefresh()
        {
            if (_dirty)
            {
                _pending = Pending.Refresh;
                ShowUnsavedDialog();
                return;
            }
            RefreshList();
            Rebuild();
            SetStatus(MenuText.Refreshed, new Color(0.7f, 0.9f, 0.7f));
        }

        private void StartNew()
        {
            CustomUIBuilder b = NewWindow(DialogId + ".new", MenuText.NewTitle, 480f, 220f);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(MenuText.NameLabel, "label");
            b.AddInput("daily", "", null, "nameInput", null);
            _nameInput = b.Last;
            if (_nameInput != null)
            {
                _nameInput.SetPreferredSize(400f, 30f);
                if (_nameInput.input != null) _nameInput.input.ActivateInputField();
            }
            b.AddSpace(10f);
            b.BeginRow(8f, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Create, CreateNew, "create");
            b.Last.SetFixedWidth(120f);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(120f);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();
        }

        private void CreateNew()
        {
            string entered = _nameInput != null ? _nameInput.GetString() : "";
            string error;
            if (!ScriptStore.IsValidName(entered, out error))
            {
                SetDialogError(error);
                return;
            }
            string name = ScriptStore.NormalizeName(entered);
            if (ScriptStore.Exists(name))
            {
                SetDialogError("已存在同名脚本");
                return;
            }
            string header = "-- lang: " + (MenuText.Chinese ? "zh" : "en") + "\n\n";
            if (!ScriptStore.Write(name, header))
            {
                SetDialogError("写入失败");
                return;
            }
            CloseDialog();
            RefreshList();
            _selected = Mathf.Max(0, _names.IndexOf(name));
            _draft = header;
            _savedText = header;
            _dirty = false;
            ScriptRuntime.Load();
            Rebuild();
            SetStatus(MenuText.Saved, new Color(0.7f, 0.9f, 0.7f));
        }

        private void RequestDelete()
        {
            string name = CurrentName();
            if (name == null) return;
            CustomUIBuilder b = NewWindow(DialogId + ".delete", MenuText.DeleteTitle, 500f, 220f);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(MenuText.DeleteBody(name), "body");
            b.AddSpace(10f);
            b.BeginRow(8f, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Delete, DeleteCurrent, "confirm");
            b.Last.SetFixedWidth(120f);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(120f);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();
        }

        private void DeleteCurrent()
        {
            string name = CurrentName();
            if (name == null) return;
            ScriptStore.Delete(name);
            _dirty = false;
            CloseDialog();
            RefreshList();
            _draft = null;
            _savedText = null;
            ScriptRuntime.Load();
            Rebuild();
            SetStatus(MenuText.Deleted, new Color(0.7f, 0.9f, 0.7f));
        }

        private void ShowUnsavedDialog()
        {
            CustomUIBuilder b = NewWindow(DialogId + ".unsaved", MenuText.UnsavedTitle, 560f, 240f);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(MenuText.UnsavedBody, "body");
            b.AddSpace(10f);
            b.BeginRow(8f, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Save, () =>
            {
                SaveCurrent(false);
                CloseDialog();
                ProceedPending();
            }, "save");
            b.Last.SetFixedWidth(120f);
            b.AddButton(MenuText.Discard, () =>
            {
                _dirty = false;
                CloseDialog();
                ProceedPending();
            }, "discard");
            b.Last.SetFixedWidth(120f);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(120f);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();
        }

        private void ShowMessageDialog(string title, string message)
        {
            CloseDialog();
            CustomUIBuilder b = NewWindow(DialogId + ".message", title, 620f, 300f);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(message, "body");
            b.Last.SetPreferredSize(580f, 150f);
            b.AddSpace(10f);
            b.BeginRow(8f, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Ok, CloseDialog, "ok");
            b.Last.SetFixedWidth(140f);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();
        }

        private void ProceedPending()
        {
            Pending pending = _pending;
            _pending = Pending.None;
            switch (pending)
            {
                case Pending.Close:
                    _dirty = false;
                    CloseNow();
                    break;
                case Pending.Refresh:
                    RefreshList();
                    Rebuild();
                    break;
                case Pending.Switch:
                    int index = _pendingSelect;
                    _pendingSelect = -1;
                    _selected = index;
                    _draft = index >= 0 && index < _names.Count ? ScriptStore.Read(_names[index]) ?? "" : "";
                    _savedText = _draft;
                    _dirty = false;
                    Rebuild();
                    break;
            }
        }

        private void SetDialogError(string message)
        {
            ShLog.Warn("script menu: " + message);
            if (_dialog != null) _dialog.SetTitle(MenuText.NewTitle + " — " + message);
        }

        private void CloseDialog()
        {
            if (_dialog == null) return;
            CustomUIWindow dialog = _dialog;
            _dialog = null;
            _nameInput = null;
            try { dialog.Close(); }
            catch (Exception e) { ShLog.Warn("menu dialog close: " + e.Message); }
        }

        private void SetStatus(string text, Color color)
        {
            if (_status == null) return;
            _status.SetText(text);
            _status.SetTextColor(color);
        }

        // ------------------------------------------------------------ placement

        private void SavePlacement()
        {
            if (_window == null || _window.Rect == null) return;
            Vector2 position = _window.Rect.anchoredPosition;
            WindowPlacement.SaveNative(position.x, position.y);
        }

        private void RestorePlacement()
        {
            if (_window == null || _window.Rect == null) return;
            float x;
            float y;
            if (WindowPlacement.TryLoadNative(out x, out y))
            {
                _window.SetPosition(new Vector2(x, y));
            }
        }
    }
}
