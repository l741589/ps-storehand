# 脚本语言声明与字段本地化

本文记录当前实现和改造建议。目标规则见 [脚本规范 §5.5](SCRIPT_SPEC.md#55-文件语言声明跨语言分享)，字段扩展接口见 [Provider 规范](PROVIDER_SPEC.md)。第 3、4 节保留改造前的行为记录，实际入口为 ScriptLoader 和 ScriptBinder。

内置字段译名与值词表的实际范围见[游戏译名探测报告](FIELD_I18N_AUDIT.md)。本文示例用来说明绑定流程。

## 1. 当前行为

脚本检查和加载通过 [ScriptBinder](../src/Storehand.Game/Scripts/ScriptBinder.cs) 绑定字段、事件、根容器和条件值。每个执行块持有一份有序语言索引。未声明时只取加载时的玩家语言，检查结果带警告。标头后的说明要单独写一行。

```text
-- lang: zh, en
on 测试 when 天数 >= 1 do
    take 1 max by 物品价值 @医疗品#赃物 where not 是机器 from 后台
    put to 展示柜
end
```

- 中文字段名使用「是容器」「是机器」。`tag`、`feature` 仍用内部键，精确值可译，如 `feature = "冰镇"`。违禁品等级可写 `违禁品等级 in ("高级违禁品", "高危级违禁品")`。范围比较用数字。
- 类型、物品名、特性、地点和冰箱栏位来自游戏表。例：`fridge::冷藏区`、`fridge::冷冻区`。没有静态映射的动态栏位和物品显示文本只在玩家语言属于文件语言列表时补查。玩家改名保留原文。
- 同一语言同一优先级的译名冲突取首定义并告警。排序使用 Provider 标量值，未知键或集合键编译失败。名称排序只使用首语言，缺译用 ID。普通 `where name`、正则和通配模式仍针对实际显示文本。
- 自带资源在 `mod/config/i18n/`。字段文件提供中文译名，英文可使用原始字段键。额外标签词表提供中英文。没有资源的语言仍可用原始 ID。

## 2. 哪些注释会成为声明

[Lexer.ScanComment / TryReadLangDirective](../src/Storehand.Core/Lang/Lexer.cs#L231) 读取双连字符之后的整行，去掉首尾空白。开头必须是 `lang`（忽略大小写），随后允许空格或制表符，再接半角冒号。满足此前缀就按声明解析，冒号后全部内容按半角逗号拆分。不会再次剥离行尾注释。

以下结果使用仓库 Release 版 Storehand.Core 的 Parser.Parse 实测。除注明位置的案例外，均置于 `on test do take * end` 之前。

| 输入 | 当前结果 |
|---|---|
| `--lang`、`-- lang zh`、`-- language: zh`、`--lang：zh`（全角冒号）、`--x --lang: zh` | 普通注释，不声明语言，也不报错 |
| `--lang:zh`、`-- lang: zh` | 声明 zh |
| `-- LANG : ZH, en` | 按顺序保存 zh、en |
| `--lang: zh,zh` | 保留两个 zh，不报重复声明 |
| `--lang:`、`--lang: zh,` | 空项，`lex.lang_empty` |
| `--lang: xx`、`--lang: zh -- note` | 未知代码，`lex.lang_unknown` |
| 连续两行分别声明 en 和 zh | `parse.lang_duplicate` |
| 首个块之后单独写 `--lang: zh`，或写在块内语句尾部 | `parse.lang_before_block` |

[Parser.ApplyLangDirectives](../src/Storehand.Core/Lang/Parser.cs#L70) 以首个触发词的位置为界，不要求声明位于第一行。语言代码对照 Lexer.KnownLocales 的固定列表，未动态查询游戏。指令出错时即使部分块仍有效，[ScriptRuntime](../src/Storehand.Game/Scripts/ScriptRuntime.cs#L50) 也会跳过编译失败的整个文件。实测空值、未知代码和尾随说明均使 Compiler.Compile 的 Success 为 false。

建议保留前缀识别边界，避免误伤普通注释。说明文字请另起一行。规范 §5.5 的行尾说明示例应拆开写。

```text
-- 先按中文查找，再按英文查找
-- lang: zh, en
on test do
    take 1 max by value @医疗品#赃物
end
```

## 3. 改造前的名称解析覆盖情况

| 入口 | 当前来源 | 需要做的事 |
|---|---|---|
| 文件语言 | ScriptFile.LanguageDeclared 和 Languages，仅解析期写入 | 加载时确定有效语言，随块传递 |
| 事件、根容器 | EventTable、RootNames 共享全局配置别名 | 区分语言别名和通用别名，编译和运行时使用同一规则 |
| 裸词、引号物品名 | Selector 使用当前显示名和 AliasIndex 的英文补充 | 按指定语言读取 Item 表，玩家改名独立处理 |
| 类型、标签、标志词 | ModifierNames 混合当前语言、中英文，部分别名写死；标志词由 Selector 固定匹配 | 按语言分开建索引，保留类型与标签各自的判定 |
| 容器栏位 | MatchesPane 检查索引或角色 ID | 保留索引和 ID，确认有可靠译名来源后再增加别名 |
| 条件与排序中的 name | 两条路径分别读取当前显示名 | 明确区分运行时原文和按语言生成的物品名排序键 |
| 条件中的 type、tag、feature | 返回内部 ID 集合 | 精确比较时按字段语义解析字面量，保留原始 ID |

出处见 [Selector](../src/Storehand.Game/Select/Selector.cs)、[AliasIndex](../src/Storehand.Game/Select/AliasIndex.cs)、[当前的 ScriptTranslations](../src/Storehand.Game/Scripts/ScriptTranslations.cs) 和 [内置字段](../src/Storehand.Game/Providers/BuiltinProviders.cs#L113)。

## 4. 改造前的 Provider 能力与缺口

### 条件

[接口](../src/Storehand.Game/Providers/IFieldProvider.cs) 提供 Scope、Fields、Supports、TryGet。FieldContext 只有作用域、物品、容器和深度。provider 能返回字符串、集合和数值等字段值，但拿不到文件语言，也没有字段本地化语义或可排序性声明。

[CondEvaluator.TryRead](../src/Storehand.Game/Exec/CondEvaluator.cs#L145) 对事件字段、深度和部分库存字段有专门处理。其余交给 [FieldRegistry](../src/Storehand.Game/Providers/FieldRegistry.cs#L44)，按作用域和字段查找，取首个成功结果。容器回退到物品时会重新创建上下文。现有 name 调用 GetDisplayName(true)，type 和 tag 分别提供类型 ID 和已启用标签 ID。引号内的字符串不会自动通过 @ 或 # 的译名索引。

### 排序

[ParseSort](../src/Storehand.Core/Lang/Parser.cs#L483) 接受标识符和带冒号的键。实测 `max by whatever *`、`max by mod:key *` 都能通过语法解析。`where by name = "a"` 则报 `parse.reserved_field`。

[BlockExecutor.MapSort](../src/Storehand.Game/Exec/BlockExecutor.cs#L318) 只映射 value、base_value（兼容 basevalue）、size、id、name，其他键走 UID，包括 uid 本身。[Selector.Compare](../src/Storehand.Game/Select/Selector.cs#L600) 做实际比较，平局保留输入顺序。即使 provider 已注册新字段，也不会自动成为可用排序键。当前脚本加载器的 KnownSelectorField 回调没有校验排序键。

## 5. 设计建议：字段键在加载时绑定

上版方案把语言传进所有 FieldContext，出发点是解决 name 依赖客户端显示语言的问题。这样会让每个 provider 都承担传递语言的成本，也没有解决脚本用中文书写字段键的需求。建议先把语言处理放在脚本绑定层，保留现有 IFieldProvider 和 FieldContext。

下表展示字段绑定与运行期取值。

| 脚本片段 | 加载时 | 执行时 |
|---|---|---|
| `max by 物品价值` | 将“物品价值”绑定到物品字段 value | provider 读取当前数值 |
| `where 物品价值 >= 100` | 使用同一字段键，保留数值 100 | 比较运行时数值 |
| `where 类型 = "医疗品"` | “类型”绑定到 type；按类型词表把“医疗品”解析成 MEDICAL | 检查 ID 集合 |
| `@医疗品#赃物` | 按类型、标签两个词表分别绑定 MEDICAL 和 STOLEN_TAG | 分别判断类型和标签 |
| `where 名称 = "甲箱"` | “名称”绑定到 name；保留字符串原文 | 读取实际名称，与原文比较 |
| `max by 名称` | 绑定 name，固定排序语言 | 为每件物品生成一次排序键 |

### 5.1 文件语言与字段译名

字段键使用 `<providerId>.fields.<locale>.properties`，每个键每种语言只有一个译名，暂不支持字段别名。值译文单独存放在 `<catalogId>.values.<locale>.properties`，可跨字段和 provider 共享。详见 [Provider 字段定义与本地化设计草案](PROVIDER_I18N.md)。

1. 加载文件时保存有序语言列表。有声明只用声明语言，无声明捕获玩家当前语言并在检查时提示。按文件传给编译和执行块。事件、根、物品、栏位、字段和选择器共用语言策略，各自维护词表。缓存按语言、作用域和名称类别隔离。
2. 从 provider.Fields 收集稳定字段键。内置字段可用独立配置，扩展字段可提供可选的语言资源。索引至少区分作用域、语言和译名。显式指定模组时先限定来源，模组 ID 不翻译。原始字段键始终优先；译名按语言顺序查找，同一优先级命中多个键时保留先定义的键并告警，详见 [译名反查冲突](PROVIDER_I18N.md#61-译名反查冲突)。无翻译的字段仍可用原始键。关键字 where、max、by 不参与翻译。
3. 在字段校验之前绑定所有条件和排序字段，包括 when、where、选择器过滤、容器条件及特殊字段。保留源拼写和位置用于诊断。加载期确定字段键和候选 provider，实际由哪个 provider 返回值仍由运行时 Supports 和 TryGet 决定。不要提前读取物品或要求 provider 枚举所有可能值。

### 5.2 独立的名称词表

可复用的特征是有稳定 ID、可枚举或可查找的译名来源、以及明确的 ID 对应规则。仅凭值是字符串或集合无法推断它能翻译。

按仓库 2026-12-15 的中文导出 `tools/exports/game-i18n/json/zh.json` 和 6 号存档采样核对，统计的是资源键数量，不代表完整的运行时 ID 数量。

| 类别 | 游戏证据 | 建议 |
|---|---|---|
| 物品 | 578 个 `item_*_name` 键；玩家可改名 | 按物品 ID 查询原生名称；自定义名称保留原文 |
| 类型 | Mechanic 中有 64 个 `type_*` 键，如 type_medical | 建立独立类型词表，供 @ 和 type 精确条件复用 |
| 标签 | 全表没有 `tag_*` 键。注射器同时有 MEDICAL 类型、MEDICAL 标签和 ITEM_MEDICAL_TAG 标签。mech_stolen_tooltip 是带热度占位符的整句 | 只对确认共用 ID 的标签复用类型译名；状态标签按语言显式维护译名；其他保留 ID。不要从提示文案截词或通过去掉后缀猜测 |
| 特性 | Mechanic 中有 53 个 `item_feature_*` 键，含 `item_feature_category_*` | 按探测附表区分唯一、重名和多键情况，类别名不能直接当特性 ID |

词表独立于字段注册表。字段只需声明可选的值类别，例如内置 type 对应类型词表，tag 对应标签词表。由绑定层转换等值、不等值和 in 的精确字面量。provider 继续返回原始 ID 集合。不要翻译任意字符串、正则、通配模式、玩家输入或数值。集合来源仍由各自的 provider 决定，词表复用不保证 @ 和 # 命中相同物品。

name 的普通条件建议保留运行时显示文本语义，玩家改名可直接匹配。这样跨客户端的原生显示名条件仍可能不同。若要求该条件也跨语言稳定，可单独为内置 name 按物品 ID 生成脚本语言文本，或使用物品 ID 判断。该取舍待确认，不影响字段键本地化。

### 5.3 排序规则

- 语言敏感的排序统一使用文件生效列表的第一种语言。`-- lang: zh, en` 允许用英文译名找到字段，但整批物品按中文生成名称排序键。无声明则使用加载时的玩家语言。禁止每件物品各自回退到第二语言。建议第一语言缺译时用稳定 ID，玩家改名使用原文。
- 数值按数值比较。一般字符串保留原文，沿用序数比较即可，不要求拼音或地域排序。第一语言控制取哪份译文。若第三方只提供当前客户端字符串且无稳定 ID，无法还原第一语言译文，按原文比较。
- 第一阶段可让 MapSort 接收已绑定的键，给 name 单独提供排序键生成函数。若要支持第三方字段，后续改用 FieldRegistry 读取，并补充可排序性和标量类型描述。未知键、集合键和不支持的限定键应诊断，避免静默回退 UID。
- 每个候选只取一次值，升降序只反转主键。建议缺值置后，平局保持输入顺序。覆盖 take、put、per 及嵌套路径。

### 5.4 可扩展的文件标头

保持第 2 节的现有识别边界。建议将注释前缀识别和各指令的内容校验分离。

1. disabled 仅在文件开头的值为 true 时保留 test 并屏蔽其他事件。仅检查注释正文开头的 `已注册名称 + 可选空格或制表符 + 半角冒号`，忽略名称大小写。保留原始值和源码位置。未注册名称、缺冒号、全角冒号继续作为普通注释，即使出现在块内也不报标头错误。
2. 命中注册项后由该项解析值。lang 仍按逗号处理，有错误就报告，禁止退回注释。未来其他标头可定义布尔、单值或列表等独立格式，不继承语言代码校验。
3. 统一检查文件位置，默认仅允许首块前声明。重复策略按指令名分别检查。不同标头可共存，lang 仍只允许一行。扩展时需评估新名称与旧脚本普通注释冲突的可能性。
4. 解析结果保存在文件配置中。先完成标头解析，再绑定语言和其他选项，避免指令顺序影响结果。目前注册 lang 和 disabled，不预留会吞掉普通注释的通用前缀。

## 6. 验收用例

- 回归第 2 节全部注释边界。用测试专用指令验证不同标头共存、各自重复检查、独立值格式、未知标头维持注释行为。
- 同时加载 en、zh 和无声明脚本。切换玩家语言后已绑定文件不变，重新加载后仅无声明文件跟随新语言。
- 验证原始字段键、中文译名、跨语言优先级、同语言冲突时首项优先和作用域。条件与排序应绑定同一个键。运行时修改数值，确认无需重新编译即可读取新值。
- 验证 @、# 和 type、tag 精确条件共用译名解析，类型和标签独立判断。普通字符串和玩家改名原样保留。
- 用两种语言下顺序相反的物品测试 max/min，交换声明顺序验证排序语言。覆盖首语言缺译、数值、缺值、平局和每个候选只取值一次。
- 若开放第三方排序，验证自定义标量字段、未知键和集合键的诊断。

游戏内自检套件 `i18n` 覆盖本地化、Provider 和选择器，核心测试覆盖 properties、冲突和标头。