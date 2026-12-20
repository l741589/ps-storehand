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
    public sealed partial class ScriptMenuWindow
    {
        private const string WindowId = "storehand.script_manager";
        private const string DialogId = "storehand.script_manager.dialog";

        // ---------------------------------------------------------- layout metrics
        // Chosen 980x600 window on the meta frame; its content root is 964x548
        // (8px side padding, 52px title bar + 8px content margin), so the 540px
        // panels leave 4px above/below. The content root's VerticalLayoutGroup also
        // has 4px horizontal padding, so the main row's usable width is 956:
        // left panel + gap + right panel == MainRowWidth.
        private const float WindowWidth = 980f;
        private const float WindowChromeHeight = 60f;
        private const float PanelHeight = 540f;
        private const float WindowHeight = PanelHeight + WindowChromeHeight;
        private const float WindowSidePadding = 8f;
        private const float WindowContentWidth = WindowWidth - WindowSidePadding * 2f;
        private const float WindowContentPadding = 4f;
        private const float MainRowWidth = WindowContentWidth - WindowContentPadding * 2f;
        private const float ColumnSpacing = 12f;
        private const float PanelPadding = 8f;
        private const float LeftPanelWidth = 272f;
        private const float RightPanelWidth = MainRowWidth - LeftPanelWidth - ColumnSpacing;
        private const float LeftPanelSpacing = 6f;
        private const float RightPanelSpacing = 8f;
        private const float PanelInnerHeight = PanelHeight - PanelPadding * 2f;
        private const float RightPanelInnerWidth = RightPanelWidth - PanelPadding * 2f;

        // Shared button/text metrics.
        private const float ButtonHeight = 40f;
        private const float ToolbarButtonWidth = 110f;
        private const float TextPaddingHorizontal = 8f;
        private const float TextPaddingVertical = 6f;
        private const float ButtonFontSize = 18f;

        // Left column: one action row and a flexible script list.
        private const int ScriptGridColumns = 3;
        private const float ScriptGridCellWidth =
            (LeftPanelWidth - 2f * PanelPadding - (ScriptGridColumns - 1) * ScriptGridSpacing) / ScriptGridColumns;
        private const float ScriptGridCellHeight = ButtonHeight;
        private const float ScriptGridSpacing = 8f;
        private const float ScriptListButtonWidth = 200f;
        private const float ScriptListButtonHeight = ButtonHeight;
        private const float ScriptListTextMaxWidth = 208f;
        private const float ScriptListBottomSpace = 10f;
        private const float NameEllipsisPadding = 8f;
        private const float ScriptListMinHeight =
            PanelInnerHeight - ScriptGridCellHeight - LeftPanelSpacing;

        // Right column: title row, editor, toolbar, status.
        private const float TitleRowSpacing = 16f;
        private const float TitleLabelWidth = 460f;
        private const float TitleRowHeight = 26f;
        private const float EditorMinHeight = 160f;
        private const float EditorPreferredHeight = 360f;
        private const float EditorToToolbarSpace = 6f;
        private const float ToolbarSpacing = 8f;
        private const float ToolbarToStatusSpace = 4f;
        private const float StatusHeight = 44f;
        // TMP_InputField is also an ILayoutElement with priority 1.
        private const int LayoutPriorityAboveTmp = 2;

        // Dialogs: fixed sizes chosen for the meta dialog frame.
        private const float DialogHeight = 220f;
        private const float NewScriptDialogWidth = 480f;
        private const float DeleteDialogWidth = 500f;
        private const float MessageDialogWidth = 620f;
        private const float MessageDialogHeight = 300f;
        private const float DialogInputWidth = 400f;
        private const float DialogInputHeight = 30f;
        private const float DialogContentSpacing = 10f;
        private const float DialogButtonSpacing = 8f;
        private const float DialogButtonWidth = 120f;
        private const float DialogPrimaryButtonWidth = 140f;
        private const float MessageViewportHeight = 150f;

        // Interaction/typography constants.
        private const float RuntimeWriteDelay = 0.25f;
        private const int ScrollFixFrames = 8;
        private const string Indent = "    ";
        private const string Ellipsis = "…";
        private static readonly Color StatusOkColor = new Color(0.7f, 0.9f, 0.7f);
        private static readonly Color StatusErrorColor = new Color(1f, 0.5f, 0.5f);
        private static readonly Color SelectedScriptColor = new Color(1f, 1f, 0.5f, 1f);

        private bool _open;
        private bool _rebuilding;
        private CustomUIWindow _window;
        private CustomUIElement _editor;
        private CustomUIElement _toggleDisabled;
        private CustomUIElement _status;
        private CustomUIElement _selectionLabel;
        private CustomUIWindow _dialog;
        private CustomUIElement _nameInput;

        private List<string> _names = new List<string>();
        private int _selected = -1;
        private string _draft;
        private bool _pendingRuntimeWrite;
        private float _lastEditAt;
        private int _scrollFixFrames;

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
            FitWindow(_window);
            FitWindow(_dialog);
            if (TickInsertion()) return;
            if (_scrollFixFrames > 0 && _editor != null && _editor.input != null && !_editor.input.isFocused)
            {
                ScrollEditorToTop();
                _scrollFixFrames--;
            }
            if (_editor != null && _editor.input != null && _editor.input.isFocused && Input.GetKeyDown(KeyCode.Tab))
            {
                InsertTab();
            }
            if (_pendingRuntimeWrite && Time.realtimeSinceStartup - _lastEditAt >= RuntimeWriteDelay)
            {
                FlushDraft();
            }
            if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
        }

        private void HandleEscape()
        {
            if (_dialog != null) CloseDialog();
            else CloseNow();
        }

        public void AttemptClose()
        {
            if (!_open) return;
            CloseNow();
        }

        private void CloseNow()
        {
            FlushDraft();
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
            _selectionLabel = null;
            _rebuilding = false;
            ScriptRuntime.Load();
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
            // Share native paper-window focus ordering while keeping the Meta controls.
            bool inStore = StoreUIManager.Instance != null;
            string layer = inStore ? CustomUIManager.LAYER_PAPER : CustomUIManager.LAYER_MENU;
            var style = inStore ? CustomUIManager.Style.Meta : CustomUIManager.Style.Auto;
            CustomUIBuilder builder = manager.CreateWindow(id, title, layer, null, style);
            builder.SetSize(width, height);
            builder.Center();
            builder.SetDraggable(true);
            builder.SetCloseOnEscape(false);
            return builder;
        }

        private void BuildWindow()
        {
            CustomUIBuilder b = NewWindow(WindowId, MenuText.Title + "  [" + KeyBindHook.CurrentKeyName() + "]", WindowWidth, WindowHeight);
            if (b == null)
            {
                _open = false;
                return;
            }
            b.OnClose(OnNativeClosed);

            b.BeginRow(ColumnSpacing, TextAnchor.UpperLeft);
            BuildLeftColumn(b);
            BuildRightColumn(b);
            b.End();

            _window = b.Show();
            _window.SetSize(WindowWidth, WindowHeight);
            _window.BringToFront();
            InstallCloseGuard();
            RestorePlacement();
            FitWindow(_window);
            _scrollFixFrames = ScrollFixFrames;
            ScrollEditorToTop();
        }

        private void InsertTab()
        {
            TMP_InputField input = _editor.input;
            string text = input.text ?? "";
            int position = Mathf.Clamp(input.caretPosition, 0, text.Length);
            input.text = text.Insert(position, Indent);
            input.caretPosition = position + Indent.Length;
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
                if (text.GetPreferredValues(trimmed + Ellipsis).x <= maxWidth - NameEllipsisPadding) break;
            }
            return trimmed + Ellipsis;
        }

        private static void PadText(CustomUIElement element)
        {
            if (element == null || element.text == null) return;
            element.text.margin = new Vector4(
                TextPaddingHorizontal, TextPaddingVertical,
                TextPaddingHorizontal, TextPaddingVertical);
            element.text.alignment = TextAlignmentOptions.Center;
            element.text.fontSize = ButtonFontSize;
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
            b.BeginPanel(LeftPanelWidth, PanelHeight, TextAnchor.UpperLeft,
                PanelPadding, LeftPanelSpacing, "leftPanel");
            b.BeginGrid(ScriptGridColumns, ScriptGridCellWidth,
                ScriptGridCellHeight, ScriptGridSpacing);
            AddScriptAction(b, "new", MenuText.New, ScriptIcons.New, StartNew);
            AddScriptAction(b, "refresh", MenuText.Refresh, ScriptIcons.Refresh, RequestRefresh);
            AddScriptAction(b, "diagnostics", MenuText.LoadStatus, ScriptIcons.Status, ShowDiagnostics);
            b.End();

            b.BeginScrollFlexible(ScriptListMinHeight);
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
                    SizeButton(button, ScriptListButtonWidth, ScriptListButtonHeight);
                    if (button.text != null) button.text.text = FitName(_names[i], button.text, ScriptListTextMaxWidth);
                    if (button.button != null)
                    {
                        Graphic graphic = button.button.targetGraphic;
                        if (graphic != null)
                        {
                            if (i == _selected)
                                graphic.color = SelectedScriptColor;
                            else if (Storehand.Core.Lang.Lexer.IsDisabled(ScriptStore.Read(_names[i])))
                                graphic.color = Color.gray;
                            else
                                graphic.color = Color.white;
                        }
                    }
                }
            }
            b.AddSpace(ScriptListBottomSpace);
            b.End();
            b.End();
        }

        private void BuildRightColumn(CustomUIBuilder b)
        {

            b.BeginPanel(RightPanelWidth, PanelHeight, TextAnchor.UpperLeft,
                PanelPadding, RightPanelSpacing, "rightPanel");
            b.BeginRow(TitleRowSpacing, TextAnchor.MiddleLeft);
            _selectionLabel = b.AddLabel(CurrentName() ?? "", "selectedName").Last;
            if (_selectionLabel != null) {
                _selectionLabel.SetPreferredSize(TitleLabelWidth, TitleRowHeight);
                PinHeight(_selectionLabel, TitleRowHeight);
            }
            b.AddFlexibleSpace();
            b.End();

            b.AddInput("", _draft ?? "", null, "editor", OnEditorChanged);
            _caret = -1;
            _restoreCaret = false;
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
                    editorLayout.minHeight = EditorMinHeight;
                    editorLayout.preferredWidth = RightPanelInnerWidth;
                    editorLayout.preferredHeight = EditorPreferredHeight;
                    editorLayout.flexibleWidth = 1f;
                    editorLayout.flexibleHeight = 1f;
                    editorLayout.layoutPriority = LayoutPriorityAboveTmp;
                }
                Scrollbar[] bars = _editor.root.GetComponentsInChildren<Scrollbar>(true);
                ShLog.Info("editor scrollbars=" + bars.Length);
                //if (bars.Length > 0) _editor.input.verticalScrollbar = bars[0];
                //_editor.input.caretPosition = 0;
                //_editor.input.selectionAnchorPosition = 0;
            }

            b.AddSpace(EditorToToolbarSpace);
            b.BeginRow(ToolbarSpacing, TextAnchor.MiddleLeft);
            b.AddButton(MenuText.Test, TestCurrent, "test");
            SizeButton(b.Last, ToolbarButtonWidth, ButtonHeight);
            b.AddButton(MenuText.Chinese ? "插入物品" : "Insert item", BeginInsertion, "insert_item");
            SizeButton(b.Last, ToolbarButtonWidth, ButtonHeight);
            b.AddFlexibleSpace();
            b.AddButton(ToggleLabel(), ToggleCurrent, "toggle_disabled");
            _toggleDisabled = b.Last;
            SizeButton(_toggleDisabled, ToolbarButtonWidth, ButtonHeight);
            if (_toggleDisabled?.button != null) _toggleDisabled.button.interactable = CurrentName() != null;
            b.AddButton(MenuText.Delete, RequestDelete, "delete");
            SizeButton(b.Last, ToolbarButtonWidth, ButtonHeight);
#if STOREHAND_DEV_BUILD
            b.AddButton(MenuText.Chinese ? "导出运行时图" : "Export graph", DumpGraph, "graphdump");
            SizeButton(b.Last, 150f, ButtonHeight);
#endif
            b.End();

            b.AddSpace(ToolbarToStatusSpace);
            _status = b.AddLabel("", "status").Last;
            if (_status != null)
            {
                _status.SetPreferredSize(RightPanelInnerWidth, StatusHeight);
                PinHeight(_status, StatusHeight);
                LayoutElement statusLayout = EnsureLayout(_status.root);
                if (statusLayout != null)
                {
                    // Same reason as the editor: a long status line must not grow the
                    // row and push the panels around.
                    statusLayout.layoutPriority = LayoutPriorityAboveTmp;
                    statusLayout.preferredWidth = RightPanelInnerWidth;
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
            FlushDraft();
            _open = false;
            _window = null;
            _editor = null;
            _status = null;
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
            if (_selected < 0 || _selected >= _names.Count)
            {
                _draft = "";
                _pendingRuntimeWrite = false;
                return;
            }
            _draft = ScriptStore.Read(_names[_selected]) ?? "";
            _pendingRuntimeWrite = false;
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
            FlushDraft();
            SelectNow(index);
        }

        private void SelectNow(int index)
        {
            if (index < 0 || index >= _names.Count) return;
            _selected = index;
            _draft = ScriptStore.Read(_names[index]) ?? "";
            _pendingRuntimeWrite = false;
            Rebuild();
            SetStatus(MenuText.StatusReady, StatusOkColor);
        }

        private void OnEditorChanged(string text)
        {
            _draft = text;
            string name = CurrentName();
            if (name != null) ScriptStore.SetDraft(name, text);
            _pendingRuntimeWrite = true;
            _lastEditAt = Time.realtimeSinceStartup;
        }

        private string ToggleLabel() =>
            Storehand.Core.Lang.Lexer.IsDisabled(_draft) ? MenuText.Enable : MenuText.Disable;

        private void ToggleCurrent()
        {
            string name = CurrentName();
            if (name == null) return;
            string updated = Storehand.Core.Lang.Lexer.ToggleDisabled(_draft);
            if (!ScriptStore.Write(name, updated))
            {
                ScriptStore.SetDraft(name, _draft ?? "");
                SetStatus(MenuText.Errors(1), StatusErrorColor);
                return;
            }
            _draft = updated;
            _pendingRuntimeWrite = false;
            ScriptRuntime.Load();
            Rebuild();
            SetStatus(MenuText.StatusReady, StatusOkColor);
        }

        private void FlushDraft()
        {
            if (!_pendingRuntimeWrite) return;
            if (_toggleDisabled?.text != null) _toggleDisabled.text.text = ToggleLabel();
            _pendingRuntimeWrite = false;
            string name = CurrentName();
            if (name == null) return;
            if (!ScriptStore.Write(name, _draft ?? ""))
            {
                _pendingRuntimeWrite = true;
                SetStatus(MenuText.Errors(1), StatusErrorColor);
            }
        }

        private void ShowDiagnostics()
        {
            var lines = new List<string>();
            int errors = 0;
            foreach (var result in ScriptRuntime.LastResults)
            {
                if (result.File == null) continue;
                string state = !result.Success ? (MenuText.Chinese ? "加载失败" : "Failed") :
                    result.File.Disabled ? (MenuText.Chinese ? "已禁用" : "Disabled") :
                    ScriptRuntime.BlockCounts(result.File.Path);
                lines.Add(result.File.Path + " — " + state);
                foreach (var d in result.Diagnostics)
                    if (d.Severity == Storehand.Core.Lang.DiagnosticSeverity.Error)
                    {
                        errors++;
                        lines.Add($"  L{d.Line}:{d.Column}  {d.Message}");
                    }
            }
            ShowMessageDialog(MenuText.Chinese ? $"上次加载 · {ScriptRuntime.LastResults.Count} 个脚本 · {errors} 个错误" :
                $"Last load · {ScriptRuntime.LastResults.Count} scripts · {errors} errors", string.Join("\n", lines));
        }

        private void TestCurrent()
        {
            string name = CurrentName();
            if (name == null) return;
            FlushDraft();
            if (_pendingRuntimeWrite) return;
            ScriptRuntime.Reload(out List<Storehand.Core.Lang.CompileResult> results);
            List<string> errors = new List<string>();
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].File == null || results[i].File.Path == null) continue;
                if (!ScriptRuntime.MatchesFile(results[i], name)) continue;
                for (int d = 0; d < results[i].Diagnostics.Count; d++)
                {
                    if (results[i].Diagnostics[d].Severity == Storehand.Core.Lang.DiagnosticSeverity.Error)
                        errors.Add("L" + results[i].Diagnostics[d].Line + ":" + results[i].Diagnostics[d].Column + " " + results[i].Diagnostics[d].Message);
                }
            }
            if (errors.Count > 0)
            {
                ShowMessageDialog(MenuText.TestErrorTitle, string.Join("\n", errors.ToArray()));
                return;
            }
            int moved = ScriptRuntime.TriggerTestEvent(name);
            int blocks = ScriptRuntime.LastTestBlockCount;
            SetStatus(MenuText.TestResult(blocks, moved), StatusOkColor);
        }

#if STOREHAND_DEV_BUILD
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
#endif

        private void RequestRefresh()
        {
            _pendingRuntimeWrite = false;
            ScriptStore.RefreshFromRuntime();
            RefreshList();
            LoadSelectedDraft();
            Rebuild();
            ScriptRuntime.Load();
            SetStatus(MenuText.Refreshed, StatusOkColor);
        }

        private void StartNew()
        {
            FlushDraft();
            CustomUIBuilder b = NewWindow(DialogId + ".new", MenuText.NewTitle,
                NewScriptDialogWidth, DialogHeight);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(MenuText.NameLabel, "label");
            b.AddInput("daily", "", null, "nameInput", null);
            _nameInput = b.Last;
            if (_nameInput != null)
            {
                _nameInput.SetPreferredSize(DialogInputWidth, DialogInputHeight);
                if (_nameInput.input != null) _nameInput.input.ActivateInputField();
            }
            b.AddSpace(DialogContentSpacing);
            b.AddFlexibleSpace();
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Create, CreateNew, "create");
            b.Last.SetFixedWidth(DialogButtonWidth);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(DialogButtonWidth);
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
                SetDialogError(MenuText.Chinese ? "已存在同名脚本" : "Script already exists");
                return;
            }
            string header = "-- lang: " + (MenuText.Chinese ? "zh" : "en") + "\n\n";
            if (!ScriptStore.Write(name, header))
            {
                SetDialogError(MenuText.Chinese ? "写入失败" : "Write failed");
                return;
            }
            CloseDialog();
            RefreshList();
            _selected = Mathf.Max(0, _names.IndexOf(name));
            _draft = header;
            _pendingRuntimeWrite = false;
            ScriptRuntime.Load();
            Rebuild();
            SetStatus(MenuText.StatusReady, StatusOkColor);
        }

        private void RequestDelete()
        {
            string name = CurrentName();
            if (name == null) return;
            CustomUIBuilder b = NewWindow(DialogId + ".delete", MenuText.DeleteTitle,
                DeleteDialogWidth, DialogHeight);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.AddLabel(MenuText.DeleteBody(name), "body");
            b.AddSpace(DialogContentSpacing);
            b.AddFlexibleSpace();
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(MenuText.Delete, DeleteCurrent, "confirm");
            b.Last.SetFixedWidth(DialogButtonWidth);
            b.AddButton(MenuText.Cancel, CloseDialog, "cancel");
            b.Last.SetFixedWidth(DialogButtonWidth);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();
        }

        private void DeleteCurrent()
        {
            string name = CurrentName();
            if (name == null) return;
            _pendingRuntimeWrite = false;
            ScriptStore.Delete(name);
            CloseDialog();
            RefreshList();
            _draft = null;
            ScriptRuntime.Load();
            Rebuild();
            SetStatus(MenuText.Deleted, StatusOkColor);
        }

        private void ShowMessageDialog(string title, string message)
        {
            CloseDialog();
            CustomUIBuilder b = NewWindow(DialogId + ".message", title,
                MessageDialogWidth, MessageDialogHeight);
            if (b == null) return;
            b.OnClose(CloseDialog);
            b.BeginScroll(MessageViewportHeight);
            var body = b.AddLabel("", "body").Last;
            TMP_Text text = body.text;
            // Diagnostics can contain literal script fragments, including TMP tags.
            text.richText = false;
            text.enableAutoSizing = false;
            text.enableWordWrapping = true;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.overflowMode = TextOverflowModes.Overflow;
            text.text = message;
            body.SetFlexible(1f, 0f);
            var layout = EnsureLayout(body.root);
            layout.minWidth = 0f;
            layout.preferredWidth = 0f;
            b.End();
            b.AddSpace(DialogContentSpacing);
            b.AddFlexibleSpace();
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            CustomUIElement copyButton = null;
            b.AddButton(MenuText.CopyErrors, () =>
            {
                try
                {
                    GUIUtility.systemCopyBuffer = message;
                    copyButton.SetText(MenuText.ErrorsCopied);
                }
                catch (Exception e)
                {
                    ShLog.Warn("Copy diagnostics: " + e.Message);
                    copyButton.SetText(MenuText.CopyFailed);
                }
            }, "copyErrors");
            copyButton = b.Last;
            copyButton.SetFixedWidth(180f);
            b.AddButton(MenuText.Ok, CloseDialog, "ok");
            b.Last.SetFixedWidth(DialogPrimaryButtonWidth);
            b.End();
            _dialog = b.Show();
            _dialog.BringToFront();

            // Measure after layout so the scroll bar and frame padding are excluded.
            Canvas.ForceUpdateCanvases();
            var scroll = text.GetComponentInParent<ScrollRect>();
            if (scroll != null)
            {
                scroll.horizontal = false;
                scroll.vertical = true;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
                if (viewport.GetComponent<Mask>() == null && viewport.GetComponent<RectMask2D>() == null)
                    viewport.gameObject.AddComponent<RectMask2D>();
            }
            // A long message can make the scrollbar appear and narrow the viewport.
            for (int pass = 0; pass < 2; pass++)
            {
                if (scroll != null && scroll.content != null)
                {
                    var group = scroll.content.GetComponent<VerticalLayoutGroup>();
                    int padding = group != null ? group.padding.horizontal : 0;
                    float available = scroll.viewport != null ? scroll.viewport.rect.width : scroll.content.rect.width;
                    layout.preferredWidth = Mathf.Max(1f, available - padding);
                    Canvas.ForceUpdateCanvases();
                }
                float width = Mathf.Max(1f, text.rectTransform.rect.width);
                float height = text.GetPreferredValues(message, width, Mathf.Infinity).y;
                PinHeight(body, Mathf.Ceil(height) + 4f);
                Canvas.ForceUpdateCanvases();
            }
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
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
            if (_inserting)
            {
                _inserting = _picking = false;
                _window?.Show();
            }
            _nameInput = null;
            try { dialog.Close(); }
            catch (Exception e) { ShLog.Warn("menu dialog close: " + e.Message); }
        }

        private void DumpGraph()
        {
#if STOREHAND_DEV_BUILD
            string result = GraphDump.Run();
            ShLog.Info("[graph] menu: " + result);
            SetStatus(result, result.StartsWith("failed") ? StatusErrorColor : StatusOkColor);
#endif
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

        private const float VisibleCornerPixels = 16f;

        private void FitWindow(CustomUIWindow window)
        {
            var rect = window?.Rect;
            if (rect == null || !(rect.parent is RectTransform parent)) return;
            Rect area = parent.rect;
            if (area.width <= 0 || area.height <= 0 || rect.rect.width <= 0 || rect.rect.height <= 0) return;
            float scale = Mathf.Min(1f, Mathf.Min(area.width / rect.rect.width, area.height / rect.rect.height));
            if (rect.localScale.x != scale) rect.localScale = new Vector3(scale, scale, 1f);
            var pos = rect.localPosition;
            var bounds = rect.rect;
            float visibleWidth = bounds.width * scale;
            float visibleHeight = bounds.height * scale;
            // Only the manager may extend offscreen. Keep dialogs fully visible.
            if (window == _window)
            {
                var canvas = parent.GetComponentInParent<Canvas>();
                float corner = canvas != null && canvas.scaleFactor > 0f
                    ? VisibleCornerPixels / canvas.scaleFactor : VisibleCornerPixels;
                visibleWidth = Mathf.Min(visibleWidth, corner);
                visibleHeight = Mathf.Min(visibleHeight, corner);
            }
            float x = Mathf.Clamp(pos.x, area.xMin + visibleWidth - bounds.xMax * scale,
                area.xMax - visibleWidth - bounds.xMin * scale);
            float y = Mathf.Clamp(pos.y, area.yMin + visibleHeight - bounds.yMax * scale,
                area.yMax - visibleHeight - bounds.yMin * scale);
            if (x != pos.x || y != pos.y) rect.localPosition = new Vector3(x, y, pos.z);
        }

        private void RestorePlacement()
        {
            if (_window == null || _window.Rect == null) return;
            float x;
            float y;
            if (WindowPlacement.TryLoadNative(out x, out y) && !float.IsNaN(x) && !float.IsNaN(y) &&
                !float.IsInfinity(x) && !float.IsInfinity(y))
            {
                _window.SetPosition(new Vector2(x, y));
            }
        }
    }
}
