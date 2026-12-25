using System;
using System.Collections.Generic;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// Stable message keys with built-in English (default) and Chinese tables. Other locales can
    /// be registered by third parties; unknown keys or locales fall back to English, then to the
    /// diagnostic's own fallback text.
    /// </summary>
    public static class MessageCatalog
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "compile.unknown_event", "Unknown event '{0}'. Available: {1}" },
            { "compile.hook_requires_on", "Native hook '{0}' can only be used with 'on', not {1}" },
            { "compile.timing_unsupported", "Event '{0}' has no timing '{1}'. Available: {2}" },
            { "compile.event_renamed", "Event '{0}' was replaced by '{1}'. Check its before/after meaning. Available: {2}" },
            { "compile.event_removed", "Event '{0}' is no longer supported. Available: {1}" },
            { "compile.pour_operands", "'pour' needs a source and a target" },
            { "compile.drain_target_only", "'drain' can only be used as the pour target" },
            { "compile.faucet_source_only", "'faucet' can only be used as the pour source" },
            { "compile.faucet_drain_forbidden", "'pour faucet into drain' is not allowed" },
            { "compile.pour_same_container", "pour source and target must be different containers" },
            { "compile.put_memory_target", "'put' cannot target memory (memory is staging)" },
            { "compile.cell_source_only", "cell {0} is for target addresses only" },
            { "compile.root_pane", "Root container '{0}' has no panes; remove the pane suffix" },
            { "compile.faucet_special", "faucet can only be used as the pour source special word" },
            { "compile.drain_special", "drain can only be used as the pour target special word" },
            { "compile.default_source_only", "default can only be used as a source" },

            { "lex.semicolon", "Semicolons are not part of this language; statements are self-delimited and blocks use do / end (spec 4.5)" },
            { "lex.bang", "Unexpected character '!' (use '!=' for inequality)" },
            { "lex.unknown_char", "Unexpected character '{0}'" },
            { "lex.lang_empty", "Empty language code in the 'lang' declaration (format: -- lang: zh, en)" },
            { "lex.lang_unknown", "Unknown language code '{0}'. {1}" },
            { "lex.bad_escape", "Unknown escape sequence '\\{0}' (supported: \\\" \\' \\\\ \\n \\t \\r)" },
            { "lex.unclosed_string", "String literal is missing its closing quote" },
            { "lex.unclosed_backtick", "Backtick literal is missing its closing '`'" },
            { "parse.expected_trigger", "Expected a trigger word (on/before/after), got {0}" },
            { "parse.unknown_timing", "Unknown timing word {0}" },
            { "parse.timing_deprecated", "Timing word '{0}' is no longer supported; use before/after for public events, or on for native hooks/test" },
            { "parse.statement_expected", "Expected a statement (take/put/forget/pour/within/activate/toggle/unload/pin/use), got {0}" },
            { "parse.within_missing_end", "'within' is missing its 'end'" },
            { "parse.key_string", "Expected a quoted key after key, e.g. key 'Ctrl+F6'" },
            { "compile.key_before", "Use on key for press or after key for release" },
            { "compile.key_invalid", "Invalid shortcut '{0}'. Use optional Ctrl, Shift, Alt once each followed by one supported key" },
            { "parse.event_name_required", "'{0}' must be followed by an event name" },
            { "parse.pin_state_required", "'pin' must explicitly use on or off" },
            { "parse.repeat_limit", "repeat limit must be an integer from 1 to 2147483647" },
            { "parse.overflow_required", "'overflow' must be followed by skip, stop or repeat" },
            { "parse.overflow_invalid", "'overflow' only accepts skip, stop or repeat" },
            { "parse.sort_key_required", "'{0}' must be followed by 'by <key>'" },
            { "parse.sort_key_scope", "Expected a sort key after ':'" },
            { "parse.sort_key_value", "Expected a sort key (e.g. value, name)" },
            { "parse.address_required", "Expected an address (root / container / * / #tag ...)" },
            { "parse.has_count_required", "Expected an integer after the 'has' comparison" },
            { "parse.has_argument_required", "'has' needs a count or a selector" },
            { "parse.cell_required", "'cell' must be followed by auto / keep / X Y" },
            { "parse.cell_xy_required", "'cell X Y' needs two integers" },
            { "parse.rot_required", "Expected 0/90/180/270 after 'rot'" },
            { "parse.rot_invalid", "'rot' only accepts 0/90/180/270" },
            { "compile.default_language", "No -- lang: header. Using player language {0}." },
            { "compile.unsortable", "Unknown or unsortable item field: {0}" },
            { "compile.item_query", "Invalid member, operator or value for {0}. Use has for set membership." },
            { "compile.ambiguous_field", "Ambiguous field {0}. Use one of {1}" },
            { "compile.selector_field", "Unknown selector field: {0}" },
            { "parse.memory_path", "Memory references cannot traverse paths" },
            { "parse.unknown_pseudo", "Unknown pseudo-class: {0}" },
            { "parse.deep_pane_name", "Expected a panel or tab name after ::: (quote numeric names, wildcard not supported)" },
            { "parse.selection_count", "Selection count exceeds Int32 range" },
            { "parse.selector_required", "Expected a selector (item name / * / #tag ...)" },
            { "parse.name_required", "Expected a name here" },
            { "parse.modifier_name_required", "Expected a name after '{0}'" },
            { "parse.category_removed", "Category selectors were removed. Use @type or #tag." },
            { "parse.has_not_allowed", "'has' can only be written inside an address, not in when/where/with" },
            { "parse.in_values_required", "The list needs at least one value" },
            { "parse.field_name_required", "Expected a field name, got {0}" },
            { "parse.event_field_required", "Expected a field name after 'event.'" },
            { "parse.reserved_field", "Reserved word '{0}' cannot be used as a field name" },
            { "parse.path_scope_required", "Expected a field name after ':'" },
            { "parse.value_required", "{0}" },
            { "parse.compare_value", "Expected a value after comparison operator {0}" },
            { "parse.in_value", "Missing condition value" },
            { "parse.rparen_expected", "Missing matching ')'" },
            { "parse.lang_before_block", "The 'lang' declaration must appear before the first block" },
            { "parse.lang_duplicate", "Duplicate 'lang' declaration (already declared on line {0})" },
            { "parse.expected_token", "{0}" },
            { "parse.expected_keyword", "{0}" },
            { "parse.block_needs_do", "A block needs 'do' after the trigger line and 'end' to close" },
            { "parse.block_missing_end", "Block starting on line {0} is missing 'end'" },
            { "parse.pour_needs_into", "'pour' needs 'into' between source and target" },
            { "parse.per_unsupported", "Unsupported per. Remove per to apply a global limit." },
            { "parse.put_needs_to", "'put' needs 'to <address>'" },
            { "parse.within_needs_do", "'within' needs 'do'" },
            { "parse.use_needs_on", "'use' needs 'on <target item>'" },
            { "parse.like_string", "'like' needs a string (e.g. name like \"%backpack%\")" },
            { "parse.regexp_string", "'regexp' needs a string" },
            { "parse.in_list", "'in' must be followed by a parenthesised list" },
            { "parse.in_close", "Missing ')' in value list" },
        };

        private static readonly Dictionary<string, string> Chinese = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "compile.unknown_event", "未知事件 '{0}'，可用：{1}" },
            { "compile.hook_requires_on", "原生钩子名 '{0}' 只能配 on，不能配 {1}" },
            { "compile.timing_unsupported", "事件 '{0}' 没有时机 '{1}'；可用：{2}" },
            { "compile.event_renamed", "事件 '{0}' 已由 '{1}' 取代，请按新事件的 before/after 含义迁移；可用：{2}" },
            { "compile.event_removed", "事件 '{0}' 不再支持；可用：{1}" },
            { "compile.pour_operands", "'pour' 需要源和目标" },
            { "compile.drain_target_only", "'drain' 只能作 pour 的目标" },
            { "compile.faucet_source_only", "'faucet' 只能作 pour 的来源" },
            { "compile.faucet_drain_forbidden", "禁止 'pour faucet into drain'" },
            { "compile.pour_same_container", "pour 的源和目标不能是同一个容器" },
            { "compile.put_memory_target", "'put' 不能以 memory 为目标（memory 是暂存）" },
            { "compile.cell_source_only", "cell {0} 只用于目标地址，不能写在来源上" },
            { "compile.root_pane", "根容器 '{0}' 没有栏，不能写栏后缀" },
            { "compile.faucet_special", "faucet 只能作为 pour 的来源特判词" },
            { "compile.drain_special", "drain 只能作为 pour 的目标特判词" },
            { "compile.default_source_only", "默认/default 只能作为来源" },

            { "lex.semicolon", "本语言不需要分号：语句由首关键字自界定，块由 do / end 界定（见说明书 4.5）" },
            { "lex.bang", "无法识别的字符 '!'（不等号请写 '!='）" },
            { "lex.unknown_char", "无法识别的字符 '{0}'" },
            { "lex.lang_empty", "'lang' 声明里出现空的语言代码（声明格式：-- lang: zh, en）" },
            { "lex.lang_unknown", "未知语言代码 '{0}'；{1}" },
            { "lex.bad_escape", "未知的转义序列 '\\{0}'（支持 \\\" \\' \\\\ \\n \\t \\r）" },
            { "lex.unclosed_string", "字符串缺少结束引号" },
            { "lex.unclosed_backtick", "反引号缺少结束的 '`'" },
            { "parse.expected_trigger", "这里应该是触发词（on/before/after），实际是 {0}" },
            { "parse.unknown_timing", "未知时机词 {0}" },
            { "parse.timing_deprecated", "时机词 '{0}' 已废弃；公开事件请用 before/after，原生钩子或 test 请用 on" },
            { "parse.statement_expected", "这里应该是一条语句（take/put/forget/pour/within/activate/toggle/unload/pin/use），实际是 {0}" },
            { "parse.within_missing_end", "'within' 缺少 'end'" },
            { "parse.key_string", "key 后需要引号包裹的键名，例如 key 'Ctrl+F6'" },
            { "compile.key_before", "按下请用 on key，松开请用 after key" },
            { "compile.key_invalid", "快捷键 '{0}' 无效。Ctrl、Shift、Alt 各最多一次，末尾需要一个支持的主键" },
            { "parse.event_name_required", "'{0}' 后面需要事件名" },
            { "parse.pin_state_required", "'pin' 必须显式写 on 或 off" },
            { "parse.repeat_limit", "repeat 上限必须是 1 到 2147483647 的整数" },
            { "parse.overflow_required", "'overflow' 后面需要 skip、stop 或 repeat" },
            { "parse.overflow_invalid", "'overflow' 只能是 skip、stop 或 repeat" },
            { "parse.sort_key_required", "'{0}' 后面需要 'by <排序键>'" },
            { "parse.sort_key_scope", "':' 后面缺少排序键" },
            { "parse.sort_key_value", "需要排序键（如 value、name）" },
            { "parse.address_required", "这里需要一个地址（根名 / 容器名 / * / #标签…）" },
            { "parse.has_count_required", "'has' 比较符后面需要整数（例：has >= 3 违禁品）" },
            { "parse.has_argument_required", "'has' 后面需要数量或选择器" },
            { "parse.cell_required", "'cell' 后面需要 auto / keep / X Y" },
            { "parse.cell_xy_required", "'cell X Y' 需要两个整数" },
            { "parse.rot_required", "'rot' 后面需要 0/90/180/270" },
            { "parse.rot_invalid", "'rot' 只能是 0/90/180/270" },
            { "compile.default_language", "未声明 -- lang:，使用玩家语言 {0}。" },
            { "compile.unsortable", "未知或不可排序的物品字段：{0}" },
            { "compile.item_query", "字段 {0} 的属性、运算符或值类型不适用。判断集合成员请用 has。" },
            { "compile.ambiguous_field", "字段 {0} 有歧义，请使用 {1}" },
            { "compile.selector_field", "未知选择器字段：{0}" },
            { "parse.memory_path", "暂存引用不能下钻路径" },
            { "parse.unknown_pseudo", "未知伪类：{0}" },
            { "parse.deep_pane_name", "::: 后需要面板或分页名称，数字名称请加引号，不支持通配符" },
            { "parse.selection_count", "选择数量超出整数范围" },
            { "parse.selector_required", "这里需要一个选择器（物品名 / * / #标签…）" },
            { "parse.name_required", "这里需要一个名字" },
            { "parse.modifier_name_required", "'{0}' 后面需要名字" },
            { "parse.category_removed", "已移除 .分类，请改用 @类型 或 #标签。" },
            { "parse.has_not_allowed", "'has' 只能写在地址里（例：from front has 违禁品），不能出现在 when/where/with" },
            { "parse.in_values_required", "列表里至少需要一个值" },
            { "parse.field_name_required", "这里需要一个字段名，实际是 {0}" },
            { "parse.event_field_required", "'event.' 后面缺少字段名" },
            { "parse.reserved_field", "保留字 '{0}' 不能作为字段名（需要时用 event.xxx 或 provider 前缀）" },
            { "parse.path_scope_required", "':' 后面缺少字段名" },
            { "parse.value_required", "{0}" },
            { "parse.compare_value", "比较符 {0} 后面缺少值" },
            { "parse.in_value", "条件缺少值" },
            { "parse.rparen_expected", "缺少匹配的 ')'" },
            { "parse.lang_before_block", "'lang' 声明必须写在第一个块之前" },
            { "parse.lang_duplicate", "重复的 'lang' 声明（第 {0} 行已经声明过）" },
            { "parse.expected_token", "{0}" },
            { "parse.expected_keyword", "{0}" },
            { "parse.block_needs_do", "块缺少 'do'（触发行后面必须是 do，块以 end 结束）" },
            { "parse.block_missing_end", "块缺少 'end'（块开始于第 {0} 行）" },
            { "parse.pour_needs_into", "'pour' 需要 'into' 分隔源和目标（例：pour 瓶装水 from back into #BOTTLE_TAG）" },
            { "parse.per_unsupported", "暂不支持 per，请删除 per（数量将按全局限额计算）" },
            { "parse.put_needs_to", "'put' 需要 'to <地址>'" },
            { "parse.within_needs_do", "'within' 需要 'do'" },
            { "parse.use_needs_on", "'use' 需要 'on <目标物品>'" },
            { "parse.like_string", "'like' 后面需要一个字符串（例：name like \"%背包\"）" },
            { "parse.regexp_string", "'regexp' 后面需要一个字符串" },
            { "parse.in_list", "'in' 后面必须是括号列表" },
            { "parse.in_close", "值列表缺少 ')'" },
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Extra =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Current locale for diagnostics; default English.</summary>
        public static string Locale = "en";

        public static void RegisterLocale(string locale, IDictionary<string, string> table)
        {
            if (string.IsNullOrEmpty(locale) || table == null) return;
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in table) map[pair.Key] = pair.Value;
            Extra[locale] = map;
        }

        public static string Format(string code, object[] args, string locale, string fallback)
        {
            string text = Lookup(code, locale) ?? Lookup(code, "en") ?? fallback;
            if (text == null) return "";
            if (args == null || args.Length == 0) return text;
            try { return string.Format(text, args); }
            catch (FormatException) { return text; }
        }

        public static string Format(string code, object[] args)
        {
            return Format(code, args, Locale, null);
        }

        private static string Lookup(string code, string locale)
        {
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(locale)) return null;
            if (locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                string zh;
                return Chinese.TryGetValue(code, out zh) ? zh : null;
            }
            if (string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase))
            {
                string en;
                return English.TryGetValue(code, out en) ? en : null;
            }
            Dictionary<string, string> table;
            if (Extra.TryGetValue(locale, out table))
            {
                string custom;
                if (table.TryGetValue(code, out custom)) return custom;
            }
            return null;
        }
    }
}
