using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Fields;
using Storehand.Providers;
using System.Globalization;
using Storehand.Game;
using Storehand.Scripts;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using System.Linq;

namespace Storehand.Menu
{
    internal sealed class InsertPreview : MonoBehaviour, IPointerClickHandler
    {
        internal Action<int> Remove;
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Right) return;
            var label = GetComponent<TMP_Text>();
            int i = TMP_TextUtilities.FindIntersectingCharacter(label, e.position, e.pressEventCamera, true);
            if (i >= 0) Remove?.Invoke(label.textInfo.characterInfo[i].index);
        }
    }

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

        private static string FeatureName(string text) =>
            Lexer.IsIdentifier(text) && !text.Equals("true", StringComparison.OrdinalIgnoreCase) &&
            !text.Equals("false", StringComparison.OrdinalIgnoreCase) ? text : QuoteName(text);

        internal static IEnumerable<string> FeatureOptions(GameItem item, IEnumerable<ItemFeature> features,
            ScriptLanguage language, bool internalNames = false)
        {
            if (features == null) yield break;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            bool native = language.Primary == ScriptTranslations.Code(ModHelper.GetCurrentLocale());
            foreach (var feature in features)
            {
                if (!ItemQuery.Visible(item, feature)) continue;
                var key = feature.category;
                string category = internalNames ? key : language.Display("featureCategory", key);
                if (language.Resolve("featureCategory", category) != key) category = key;
                string value;
                if (feature.useCondition)
                {
                    var condition = feature.GetCurrentItemCondition();
                    string id = ItemQuery.ConditionId(language, condition);
                    value = internalNames ? id : language.Display("condition/" + key, id);
                    if (!internalNames && native && value == id && !string.IsNullOrWhiteSpace(condition.display))
                        value = condition.display;
                }
                else
                {
                    // Free-form feature text is only available in the game's locale.
                    if (internalNames || !native) continue;
                    value = feature.GetBaseCurrentDisplay();
                }
                if (string.IsNullOrWhiteSpace(value)) continue;
                string expression = "feature." + FeatureName(category) + "=" + FeatureName(value);
                if (seen.Add(expression)) yield return expression;
            }
        }

        internal static string InsertToken(string core, List<string> parts, List<string> filters)
        {
            string token = core + string.Concat(parts);
            string predicates = string.Join(",", filters.FindAll(s => !string.IsNullOrEmpty(s)));
            return predicates.Length == 0 ? token : token + "[" + predicates + "]";
        }

        internal static IEnumerable<string> EnabledTagKeys(IEnumerable<KeyValuePair<string, TagState>> tags)
        {
            if (tags == null) yield break;
            foreach (var pair in tags)
                if (pair.Value != null && pair.Value.valueEnabled) yield return pair.Key;
        }

        internal sealed class InsertChoice
        {
            internal int Page;
            internal string Token;
            internal bool Filter;
            internal bool Selected;
            internal CustomUIElement Element;
        }

        internal sealed class InsertSelection
        {
            internal readonly List<InsertChoice> Options = new List<InsertChoice>();
            internal string Core;
            internal int Count(int page) => Options.Count(o => o.Page == page && o.Selected);

            internal string Render() => InsertToken(Core ?? "",
                Options.Where(o => o.Selected && !o.Filter).Select(o => o.Token).ToList(),
                Options.Where(o => o.Selected && o.Filter).Select(o => o.Token).ToList());

            internal void RemoveAt(int position)
            {
                int offset = Core?.Length ?? 0;
                if (position < offset) { Core = null; return; }
                foreach (var option in Options.Where(o => o.Selected).OrderBy(o => o.Filter))
                {
                    if (option.Filter) offset++; // opening bracket or comma
                    if (position >= offset && position < offset + option.Token.Length)
                    {
                        option.Selected = false;
                        return;
                    }
                    offset += option.Token.Length;
                }
            }
        }

        private void ShowItemOptions(GameItem item)
        {
            var file = Parser.Parse(_editor.input.text, CurrentName());
            var fields = ScriptRuntime.Fields;
            ShowItemOptions(item, new ScriptTranslations(fields).For(file), fields);
        }

        private static string CatalogValue(ScriptLanguage language, string catalog, string id, bool raw)
        {
            if (raw || catalog == null) return id;
            string label = language.Display(catalog, id);
            return language.Resolve(catalog, label) == id ? label : id;
        }

        private static IEnumerable<string> MapOptions(FieldRegistry registry, Provider map, IKeyEnumerable keys,
            FieldValue value, string path, ScriptLanguage language, bool raw)
        {
            foreach (var id in keys.Keys(value))
            {
                var step = map.Get(id);
                if (step == null || !(step.Read(value) is FieldValue entry)) continue;
                string key = QuoteName(CatalogValue(language, map.KeyCatalog, id, raw));
                yield return path + " has " + key;
                string memberPath = path + "." + key;
                var provider = registry.Kind(entry.Kind);
                if (provider.AsNumber?.Invoke(entry) is Number number)
                    yield return memberPath + "=" + number.Integer.ToString(CultureInfo.InvariantCulture);
                if (!(provider is IEntryMembers members)) continue;
                foreach (var name in members.AdditionalMembers)
                {
                    var member = provider.Get(name)?.Read(entry);
                    if (member is FieldValue result && result.Kind == FieldKind.Bool)
                        yield return memberPath + "." + name + (result.NumberValue.Integer == 0 ? "=false" : "=true");
                }
            }
        }

        internal static IEnumerable<string> DomainOptions(GameItem item, FieldRegistry registry,
            ScriptLanguage lang, bool raw)
        {
            var receiver = FieldValue.Reference(FieldKind.Item, item);
            foreach (var group in registry.Providers.OfType<ItemGroupProvider>())
            {
                if (!group.Supports(receiver, default)) continue;
                foreach (var field in group.Fields)
                {
                    if (!(field.Reader.Read(receiver, default) is FieldValue v)) continue;
                    string key = field.Key;
                    if (!raw)
                    {
                        string label = lang.Display("field/Item/" + group.ProviderId, key);
                        if (label == key || !Lexer.IsIdentifier(label) ||
                            lang.FieldNames(FieldKind.Item, group.ProviderId, label).Count != 1) continue;
                        key = label;
                    }
                    string path = group.ProviderId + ":" + key;
                    string Value(string id) => QuoteName(CatalogValue(lang, field.ValueCatalog, id, raw));
                    var kind = registry.Kind(v.Kind);
                    if (kind is IKeyEnumerable keys)
                    {
                        foreach (var option in MapOptions(registry, kind, keys, v, path, lang, raw))
                            yield return option;
                        continue;
                    }
                    if (kind is CompositeProvider composite)
                    {
                        foreach (string name in composite.Members)
                        {
                            if (!(composite.Get(name).Read(v) is FieldValue member)) continue;
                            string label = CatalogValue(lang, composite.KeyCatalog, name, raw);
                            string suffix = name == composite.DefaultKey ? "" : "." + (Lexer.IsIdentifier(label) ? label : name);
                            foreach (var option in ScalarOptions(member, path + suffix, QuoteName, true))
                                yield return option;
                        }
                        continue;
                    }
                    foreach (var option in ScalarOptions(v, path, Value)) yield return option;
                }
            }
        }

        private static IEnumerable<string> ScalarOptions(FieldValue v, string path, Func<string, string> Value, bool composite = false)
        {
            switch (v.Kind)
            {
                case FieldKind.Set:
                    foreach (var id in (IReadOnlyCollection<string>)v.Receiver)
                        yield return path + " has " + Value(id);
                    break;
                case FieldKind.String:
                    yield return path + "=" + Value((string)v.Receiver);
                    break;
                case FieldKind.Bool:
                    yield return path + (v.NumberValue.Integer == 0 ? "=false" : "=true");
                    break;
                case FieldKind.Int: case FieldKind.Long: case FieldKind.Float: case FieldKind.Percent:
                    var n = v.Kind == FieldKind.Percent ? ((PercentValue)v.Receiver).Amount : v.NumberValue;
                    string text = n.Floating ? n.Real.ToString("R", CultureInfo.InvariantCulture)
                        : n.Integer.ToString(CultureInfo.InvariantCulture);
                    if (composite && text.Contains("E"))
                    {
                        // Script numbers have no exponent syntax. Preserve round-trip digits.
                        int exponent = text.IndexOf('E');
                        int shift = int.Parse(text.Substring(exponent + 1), CultureInfo.InvariantCulture);
                        string digits = text.Substring(0, exponent).TrimStart('-').Replace(".", "");
                        text = (n.Real < 0 ? "-" : "") + (shift < 0
                            ? "0." + new string('0', -shift - 1) + digits
                            : digits.PadRight(shift + 1, '0') + ".0");
                    }
                    if (composite || (!text.Contains("E") && n.Real >= 0)) yield return path + "=" + text;
                    break;
            }
        }

        private void ShowItemOptions(GameItem item, ScriptLanguage language, FieldRegistry fields = null)
        {
            fields ??= ScriptRuntime.Fields;
            bool zh = MenuText.Chinese;
            var pages = language.Pages().ToList();
            var names = new List<string> { zh ? "内部名" : "Internal IDs" };
            names.AddRange(pages.Select(p => p.Primary == "zh" ? "中文" : p.Primary == "en" ? "English" : p.Primary == "ja" ? "日本語" : p.Primary));
            var b = NewWindow(DialogId + ".item", zh ? "插入物品" : "Insert item", 700, 590);
            if (b == null) return;
            b.OnClose(CloseDialog);
            var selection = new InsertSelection();
            var cores = new List<string> { "`" + item.uniqueId + "`", "`" + item.identifier + "`" };
            // A custom name overrides all localized names in Selector.DisplayMatches.
            if (GeneralHelper.HasCustomName(item)) cores.Add(QuoteName(item.GetDisplayName(true)));
            else
            {
                foreach (var page in pages)
                {
                    string name = page.Display("item", item.identifier);
                    if (name != item.identifier && !cores.Contains(QuoteName(name))) cores.Add(QuoteName(name));
                }
            }
            selection.Core = cores[0];
            cores.Add(null);
            int active = 1;
            string none = zh ? "（无）" : "(none)";
            const float coreWidth = 425, languageWidth = 195;
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleLeft);
            b.AddLabel(zh ? "核心名（单选）" : "Core name (single choice)", "coreTitle");
            b.Last.SetFixedWidth(coreWidth);
            b.AddLabel(zh ? "附加名语言" : "Modifier language", "languageTitle");
            b.Last.SetFixedWidth(languageWidth);
            b.End();
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleLeft);
            b.AddDropdown(cores.Select(c => c ?? none).ToList(), 0, null, "core");
            var corePicker = b.Last.dropdown;
            b.Last.SetFixedWidth(coreWidth);
            b.AddDropdown(names, active, null, "language");
            var picker = b.Last.dropdown;
            b.Last.SetFixedWidth(languageWidth);
            b.End();
            b.AddLabel(zh ? "附加名（多选）" : "Modifiers (optional)", "mods");
            b.BeginScroll(240);
            var state = item.modifiedState ?? item.state;
            var enabled = EnabledTagKeys(state?.dict).ToList();
            for (int page = 0; page < names.Count; page++)
            {
                var lang = page == 0 ? language : pages[page - 1];
                void Add(string prefix, string domain, string id)
                {
                    string value = page == 0 ? id : lang.Display(domain, id);
                    if (page != 0 && value == id) return;
                    selection.Options.Add(new InsertChoice { Page = page,
                        Token = prefix + (Lexer.IsIdentifier(value) ? value : QuoteName(value)) });
                }
                if (item.itemTypes != null)
                    foreach (string type in item.itemTypes) Add("@", "item/type", type);
                foreach (string key in enabled) Add("#", "item/tag", key);
                foreach (string expr in FeatureOptions(item, item.itemFeatures, lang, page == 0)
                    .Concat(DomainOptions(item, fields, lang, page == 0)))
                    selection.Options.Add(new InsertChoice { Page = page, Filter = true, Token = expr });
            }
            int index = 0;
            foreach (var option in selection.Options)
            {
                b.AddToggle(option.Filter ? "[" + option.Token + "]" : option.Token, false, null, "option" + index++);
                option.Element = b.Last;
            }
            b.End();
            b.AddLabel(zh ? "插入预览（右键点击取消选择）" : "Preview (right-click a term to remove it)", "previewTitle");
            b.BeginScroll(92);
            var preview = b.AddLabel("", "preview").Last;
            preview.text.richText = false;
            preview.text.raycastTarget = true;
            preview.text.enableWordWrapping = true;
            preview.text.enableAutoSizing = false;
            preview.text.alignment = TextAlignmentOptions.TopLeft;
            preview.text.overflowMode = TextOverflowModes.Overflow;
            preview.SetFlexible(1f, 0f);
            EnsureLayout(preview.root).preferredWidth = 0;
            b.End();

            void Refresh()
            {
                for (int i = 0; i < names.Count; i++)
                    picker.options[i].text = names[i] + " (" + selection.Count(i) + ")";
                picker.RefreshShownValue();
                corePicker.SetValueWithoutNotify(cores.IndexOf(selection.Core));
                foreach (var o in selection.Options)
                {
                    o.Element.root.SetActive(o.Page == active);
                    o.Element.toggle.SetIsOnWithoutNotify(o.Selected);
                }
                preview.text.text = selection.Render();
            }

            picker.onValueChanged.AddListener(i => { active = i; Refresh(); });
            corePicker.onValueChanged.AddListener(i => { selection.Core = cores[i]; Refresh(); });
            foreach (var o in selection.Options)
                o.Element.toggle.onValueChanged.AddListener(on => { o.Selected = on; Refresh(); });
            preview.text.gameObject.AddComponent<InsertPreview>().Remove = i => { selection.RemoveAt(i); Refresh(); };
            b.BeginRow(DialogButtonSpacing, TextAnchor.MiddleRight);
            b.AddFlexibleSpace();
            b.AddButton(zh ? "插入" : "Insert", () =>
            {
                CloseDialog();
                var input = _editor.input;
                string token = selection.Render();
                if (token.Length == 0) return;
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
            Refresh();
        }
    }
}
