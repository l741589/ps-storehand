# 字段 Provider 与本地化（现行实现）

> **状态**：现行实现参考，2026-12-20 按 17:18 回归版本更新，合并并取代归档中的 `PROVIDER_SPEC.md`、`PROVIDER_I18N.md`、
> `SCRIPT_LOCALIZATION.md`、`FIELD_I18N_AUDIT.md`、`FIELD_I18N_TABLES.md` 中仍有效的内容。
> 源码入口：`src/Storehand.Game/Providers/*.cs`、`src/Storehand.Game/Scripts/{ScriptBinder,ScriptTranslations}.cs`、
> `src/Storehand.Core/{Fields/*,Lang/TranslationIndex,Select/NameSpec}.cs`、`mod/config/i18n/`。
> 语法见 [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)；游戏侧事实见 [GAME_FACTS.md](GAME_FACTS.md)。

## 1. 已实现的架构

- 字段的声明、类型与可翻译目录由 provider（或条件求值器直接实现）提供。脚本编译前由 `ScriptBinder` 通过 `FieldRegistry` 校验/绑定字段名、可翻译的值、根/事件别名、栏名等，再交给编译器校验比较符和排序能力。**绑定发生在编译前**，未知字段/不可排序键是加载期错误。旧稿“所有字段包括 tag.X/event.location/free 都走 provider”的说法不准确：`tag`/`feature` 的属性与状态查询由 `ItemQuery` 直接实现；`event.location`、容器 `free`/`locked`/`kind` 以及任何非 World 的 `depth` 在 `CondEvaluator.TryRead` 中直接读取；其余标量/集合字段经 `FieldRegistry`。字段的声明仍用于校验与排序；脚本运行中实际主要走 World/Item provider，Liquid provider 仅自检直接查询（见下）。
- `IFieldProvider`（V1）成员：`Scope`、`Fields`（`IEnumerable<string>`，注册后不变）、`Supports(in FieldContext)`、`TryGet(in FieldContext, string, out FieldValue)`。
- `IFieldProviderV2 : IFieldProvider` 只新增 `ProviderId` 和 `new Fields`（`IReadOnlyList<FieldDefinition>`）；Scope/Supports/TryGet 继承自 V1。`FieldDefinition` 实际属性是 `Key`、`Kind`、`Sortable`、`ValueCatalog`、`Translate`、`LabelTable`、`LabelKey`，没有旧稿中的 `TextRef Label`/来源枚举。只有 `Int`/`String`/`Set` 可带 `ValueCatalog`；`Sortable` 仅数值或字符串；`LabelKey` 与 `LabelTable` 必须成对，且 `Translate=false` 时不能指定标签。
- `FieldRegistry.Register(owner, provider)` / `Register(provider)`（owner 默认 `storehand`）建立 `(scope, field) → providers` 索引；`owner:field` 支持限定名。对 `IFieldProviderV2`，同一 owner 同作用域重复字段、V1/V2 声明键不一致、未知非内置目录会在注册时抛错（V1 注册路径较宽松，只追加列表）。不同 provider 裸名冲突按注册顺序取首个成功者，注册表不发告警；Container 未命中时回退 Item。`RegisterCatalog(owner,id,keys)` 可登记只读值键集合，运行时约定读 `owner/<id>.values.<code>.properties`。现有 `ProviderRuntime` 只注册内置 provider，**没有面向第三方 MOD 的公开注册 API 或 JSON provider 加载器**；旧稿的 `Storehand.Api`、`providers/*.json`、`Catalog(...)` DSL 未实现，不能当作可用扩展点。
- 当前注册 **5 个 V2 provider 实例**：World、Item、Container、Liquid、ItemLiquid（把 `liquid`/`capacity` 转发到 Item 作用域）。`LiquidFieldProvider` 与 `ItemLiquidFieldProvider` 的 `ProviderId` 都为 `liquid`，用于共用 `liquid.fields.*` 资源；注册表不强制 ProviderId 全局唯一。去重后共 **26 个字段名**：3 World + 18 Item + 4 Container（其中 `depth` 与 Item 同名）+ 两液体字段。`FieldScope.Liquid` provider 实际只在自检中直接查询，脚本文本不构造 Liquid 作用域，只经 Item 转发读液体容器；`Event` 作用域枚举存在，但 `event.location` 由条件求值器直接处理，不来自 provider 注册。
- `FieldValue` 是闭集值类型：`Int`、`Long`、`Float`、`Bool`、`String`、`Set`、`Object`。普通标量遵循第 5 节的比较规则。字段读取失败时谓词为假。

## 2. 内置字段清单

“译名”列是随附 `zh` 资源实际提供的标签；`—` 表示 `Translate=false`，用原始键。`Sortable` 指可作 `max/min by` 的 Item 排序键。

| 作用域 | 字段 | Kind | Sortable | 中文资源 | 语义/来源 |
|---|---|---|---|---|---|
| World | `day` | Int | — | 天数 | `StoreStation.GetDayCounter()` |
| World | `cash` | Int | — | 信用点 | `PlayerStore.playerCash` |
| World | `open` | Bool | — | 营业中 | 卷闸 `!isClosed`；`before open_store` 时已为真 |
| Item | `id` | String | 是 | — | `GameItem.identifier` 内部资产 ID，区分大小写 |
| Item | `name` | String | 是 | 名称 | `GetDisplayName(true)`，含玩家改名 |
| Item | `uid` | Int | 是 | — | `uniqueId` 运行期实例编号，重载不保证稳定，勿写进长期规则 |
| Item | `value` | Long | 是 | 物品价值 | `GetCurrentValue(false,false,false,false,0)` 当前计算值 |
| Item | `base_value` | Long | 是 | 基础价值 | `GetBaseValue()`；旧拼写 `basevalue` 仍映射到它 |
| Item | `size` | Int | 是 | 占用格数 | `GetItemSize()` |
| Item | `depth` | Int | 否 | — | 当前搜索深度；Container 同名也读深度 |
| Item | `tag` | Set | 否 | — | `modifiedState ?? state` 中 `valueEnabled` 的标签键；值目录 `itemTag` |
| Item | `type` | Set | 否 | 类型 | `item.itemTypes`；值目录 `itemType` |
| Item | `feature` | Set | 否 | — | 当前**可见**特性的 `category`；值目录 `itemFeature`，输出内部类别 ID；可再按类别读状态/属性 |
| Item | `stolen` | Bool | 否 | 赃物 | `STOLEN_TAG` |
| Item | `contraband` | Bool | 否 | 违禁品 | `CONTRABAND_ITEM_TAG`（注意游戏另有 `CONTRABAND` 类型标签） |
| Item | `owned` | Bool | 否 | 已拥有 | `IS_OWNED_TAG` |
| Item | `is_container` | Bool | 否 | 是容器 | `CONTAINER_TAG` |
| Item | `is_machine` | Bool | 否 | 是机器 | `IsTag("MACHINE") || HasType("MACHINE")`，不只类型 |
| Item | `broken` | Bool | 否 | 已报废 | `BROKEN_MACHINE_TAG` |
| Item | `powered` | Bool | 否 | — | 仅 `is_machinery_powered` 标签启用状态，不是完整供电仿真 |
| Item | `contraband_level` | Int | 是 | 违禁品等级 | `CONTRABAND_LEVEL` 的 `valueInt`，缺省 0；值目录 `contrabandLevel` 标 1–4 |
| Item（液体转发） | `liquid` | Long | 是 | 液体量 | 汇总 `CURRENT_PART_*` 的 `valueInt` |
| Item（液体转发） | `capacity` | Long | 是 | 容量 | `LIQUID_CONTAINER_CAPACITY`；仅带 `LIQUID_CONTAINER_TAG` 的物品支持 |
| Container | `locked` | Bool | 否 | 禁止放入 | `GameInventory.IsInsertLocked()` |
| Container | `kind` | String | 否 | — | 仅 `grid` / `slot` 两值 |
| Container | `free` | Int | 否 | 空余格数 | 网格为面积减已占 `GetItemSize` 之和（下限 0）；单格 0/1 |
| Container | `depth` | Int | 否 | — | 同 Item 搜索深度 |
| Event | `event.location` | String | 否 | 地点 | 条件求值器直接读只读事件参数；仅旅行/返回四钩子有值 |

合计：5 个 provider 实例、26 个字段名；**19 个内置字段名可翻译**（上表有中文标签的字段，液体两键只算一份），另加事件字段标签 `location=地点`，实际中文标签资源共 20 项。`id/uid/depth/tag/feature/powered/kind` 保留原键；其中 `tag/feature` 的**值**有各自的类别/状态词表，不等于翻译字段名。

补充：

- **`category` 属于已移除能力，不再作为现行/待实现字段。** 它不在当前 `BuiltinProviders.cs` 注册表中，旧文引用会加载期报未知字段；分类请用游戏的 `type`。
- **按成分名查询（`WATER`/`HEAVY_METAL` 等）是计划中但尚未实现的需求。** 当前只注册总量/容量 `liquid`、`capacity`，`FieldScope.Liquid` 也不从脚本派发，引用成分名会报未知字段；`pour` 的液体转移仍会按比例搬运容器内的成分。需求实现前不得在脚本/测试中当作可用字段。未知字段诊断只给字段名，不列候选；`FieldRegistry.Candidates` 目前仅自检使用。
- `Item` 的 `type` 是无附加值集合，`feature` 也是集合；两者用 `has`/`has any/all/none`。`feature = 状态` 是允许的简写；`type = …`、`tag = …`、`type in (…)`、`tag in (…)`、`type.X` 都会被加载期拒绝。
- `tag` 的六字段有效值/多值比较和 `tag.X.valueInt` 等显式属性、`feature.<类别>[.<属性>]` 的可见状态读取由 `ItemQuery`/`CondEvaluator` 实现；语法摘要见 [SCRIPT_LANGUAGE.md §5.1](SCRIPT_LANGUAGE.md#51-typetagfeature-成员)。功能类别/状态可写内部 ID 或译名，属性名固定英文。

## 3. 脚本语言的本地化行为

### 3.1 语言来源与优先级

- 固定支持 11 个语言代码：`en, zh, ja, de, ru, es, pl, fr, ptBR, ko, it`。文件可声明 `-- lang: zh, en`；未声明只取加载时玩家语言并给 `compile.default_language` 警告；**重复的 `-- lang` 声明或非法代码是加载期错误**，但同一列表里重复写同一代码（如 `zh, zh`）当前被接受并保留重复项。声明后按书写顺序，不读后续玩家语言切换。`disabled` 标头见语言文档。
- `ScriptTranslations` 为每个加载/检查建立缓存，每种语言加载字段标签、目录、游戏表/属性。`ScriptLanguage.Resolve(domain,text)` 的顺序：① 任一有序语言中它是该域已知原始 ID → 直接返回（**原始 ID 永远最优先**）；② 按声明语言顺序找第一个反查命中的译名；否则保留文本，后续自然匹配不到。
- 同一域内译名冲突：先登记的映射生效，后续被忽略并告警；每个显示文本/域只告警首次冲突。正向显示与 provider 派发不受反查冲突影响。没有字段别名、没有逐物品语言回退。
- 显示/排序只用**首选语言**（声明列表第一项）；缺译退回 ID。`name` 排序用首选语言的游戏物品名（玩家改名保留自定义原文）；其他可排序的字符串字段若带 `ValueCatalog`，排序值显示为首选语言标签、缺译退回 ID，再按序数比较。运行期取不到排序字段的候选排在后面，键相等保持原稳定顺序。数值按原始值，不受译名影响。
- 普通 `name` 条件、`like`、`regexp` 针对**实际显示文本**（玩家改名优先）；声明语言含游戏物品名时，引号/裸显示名也可通过游戏 `Item` 表跨语言匹配非自定义名。排序的“首选语言译名”不改变条件对实际文本的语义。

### 3.2 哪些名称/值会绑定

| 对象 | 绑定方式 | 范围与边界 |
|---|---|---|
| 根、事件 | `alias/root`、`alias/event`；根域只允许公开根名 | 运行时 `RootRegistry.Reload` 总是读基础 `aliases.properties` + 当前玩家 locale 的 `.properties`/`.extra.properties`；`ScriptTranslations` 的脚本绑定仅在 `zh` 读含中文的基表，其余读声明 locale 文件 + `.extra`。当前仓库只有基表，没有各 locale 文件。 |
| 字段名 | `<providerId>.fields.<code>.properties`；或 `FieldDefinition.LabelTable/LabelKey` 指向游戏表 | 只对 `Translate=true` 的字段。随附仅 `zh` 字段文件；英文等用原始键。`tag`/`feature` 等原始键名不翻译。 |
| 类型 `@TYPE`、`type has …` | 游戏 `Mechanic` 表 `type_*`；排除 `ALL_TYPE`、`ALL_TYPE_EXCEPT_CONTRABAND` 两个客户端规则 | 当前 1.0.1.5 中文表给出 62 个候选；内部值是大写类型名。原始 ID 总可用。 |
| 标签 `#TAG`、`tag has …` | `itemTag.values.<code>.properties` 显式六键 + `Mechanic` `type_*` 中间的共享类型名（45 个） | 显式六键：`STOLEN_TAG`、`CONTRABAND_ITEM_TAG`、`IS_OWNED_TAG`、`BROKEN_MACHINE_TAG`、`CONTAINER_TAG`、`LIQUID_CONTAINER_TAG`，中英各 6 条。共享集合不含 `CONTRABAND` 与 `NOT_FOR_RESALE`；后者仍是可用类型名，但当前没有 `#非卖品` 标签译名。 |
| 特性类别/状态 | 正常匹配/菜单用 `featureCategory.keys.properties`（15 类）+ `condition.keys.properties`（58 条类别.状态 → Mechanic 键）及原生显示文本 | 只用于当前可见的 `ItemFeature`/Condition；`featureCategory`/`condition` 另有内部名可写。水质等原生文本只在文件语言包含玩家当前语言时参与；揭露前后取对应状态。 |
| `itemFeature` 目录资源 | `itemFeature.keys.properties`（32 个 ID → Mechanic 键），加载到 `storehand/itemFeature` 索引 | 32 条覆盖 29 个单一候选 + `free`/`shabby`/`second_hand`；33 个同名歧义、2 个多键、`replica` 未映射。**但当前生产路径的 `feature` 条件绑定/菜单匹配并不消费该索引**（仅单测直接查询它），不能据此认为 `feature = 冰镇` 等跨语言靠这 32 键解析；实际按上一行类别/状态映射与原生文本。 |
| 违禁等级 | Int 目录 `storehand/contrabandLevel`，ID `"1".."4"` 映射 `mech_contraband_low/mid/high/critical` | 支持 `contraband_level in ("高级违禁品", …)`：精确的字符串/标识符被编译成整数再比较；`0` 无确认标签，用数字。这是已实现的整数目录，不再是“待扩展”。 |
| 物品名/类型名/特性文本 | 游戏 `Item` 表 `item_<id>_name`、`Mechanic` 类型/特性/条件文本 | 优先用声明语言表，缺项规则见上；玩家改名的自定义名保留原文。 |
| 栏名 | `Mechanic`：`mech_fridge_label_chill/freeze`、`mech_vending_label_power` → role `chill`/`freeze`/`power` | 静态角色可用 `::role` 或对应声明语言显示名，也可 `::序号`（0 起）。没有静态映射的动态栏位可回退原生 `panel.label` 文本，但**仅当文件语言列表包含玩家当前语言**；否则只可用 role/序号/已映射名。 |
| 地点值 `event.location` | `eventField` 标签来自 `event.fields.zh.properties` 的 `location=地点`；值目录 `location` 取 `ClientName/name_dr._jackson`、`UI/commissary_title`、`UI/ui_transit_dumping_ground` | 触发参数内部值仍是 `dr_jackson/commissary/dumping_ground`；`event.地点 = "配给站"` 等会绑定到内部 ID。`event.` 是语法前缀，不写入资源键。 |

本地化是**加载期绑定**，已编译块保留有序语言索引；重新加载/切换语言后重新 `ScriptBinder.Compile` 即重新建立缓存。当前没有跨重载的资源版本缓存或热更新。属性资源解析是简单子集：按首个 `=` 分割、trim、空行/`#`/`!` 注释，不支持续行或转义；非法/重复行告警跳过，同一文件键先出现者生效。

## 4. 资源与证据边界

- 当前随附 `mod/config/i18n/`：5 个 `*.fields.zh.properties`（world 3、item 12、container 2、liquid 2、event 1）、`itemTag.values.{zh,en}.properties` 各 6 行、3 个键映射文件（featureCategory 15、condition 58、itemFeature 32）。其余语言的字段名通常用英文原始键，类型/物品等仍可从游戏各语言表读取。
- 归档的 `FIELD_I18N_TABLES.md` 是 1.0.1.5、11 份语言导出、样本 1671 件/46 种物品/579 启用标签的**探测证据附录**，列出游戏表 64 个 `type_*` 键、64 个特性 ID 等；它不等于 Storehand 实际随附的映射子集（62 类型候选、32 个 `itemFeature` 键、51 个可译标签 ID）。旧审计按样本曾命中 47 个同名标签、排除冲突后主张 46 个；当前代码实际共用 45 个（另排除 `NOT_FOR_RESALE`），差异见上。原表随档保存以供复查，不把整份导出或样本隐私数据提交入库。
- 旧导出中 it/ko/ptBR 缺少部分 Mechanic 条目是**导出覆盖限制**，不能据此断言游戏永久缺译；当前代码遇到缺译回退 ID/原文。具体标签/候选数量随游戏语言表变化，以运行时表和源码为准。
- 原生标签仍只把 `valueEnabled` 的键算入 `tag`；`CONTRABAND_LEVEL` 可同时带整数/字符串，`itemFeature` 只收可见状态（禁用/隐藏/伪装处理见 `ItemQuery.Visible`）。`#损坏/#自有` 不是现行标签译名；裸标志词 `损坏/自有/赃物/违禁品/机器` 在 `Selector.MatchesFlag` 中仍有兼容匹配（并有 `已报废`→`broken`、`已拥有`→`owned` 的语言化映射），新脚本优先用原始英文标志或 `stolen`/`owned`/`broken` 字段。
- 内置字段中文标签如“物品价值/空余格数”是随附资源里已采用的名称（部分为项目拟名，不全是游戏界面逐字原文）；实现状态以 `BuiltinProviders.cs` 与 `mod/config/i18n/` 为准。`free`、`locked` 已有真实读取并通过 F06/F12 自检，不再处于“未定”状态。

## 5. 标量比较

采用统一的 **标量宽容比较**，但明确排除空串自动变 0、十六进制/Infinity 等怪癖。类型转换只由两侧的值和类型决定，不取决于谁是字段、谁是字面量；`=`、`!=` 和四个大小比较使用同一套类型判定。

- 数值：Int/Long/Float/小数/容量/百分数按数值处理；Bool 在数值上下文为 `false=0`、`true=1`。
- 字符串只有在**整串是合法十进制数值**（可带正负号、小数）时才转成数值；空串、纯空白、`"abc"`、`"true"`/`"false"`、带单位的字符串、十六进制等都不算数值，不转成 0。
- 两边都是字符串时按序数比较，区分大小写；只要一边是数字或布尔，就走数值比较（合法数值字符串先转数值）。
- 混合比较无法转成数值时，视为不可数值比较：`=` 为假，`!=` 为真，`>`、`>=`、`<`、`<=` 都为假，`in` 中该候选不匹配；不因此报错或中止脚本。
- 引号决定语义域：例如 `id = "09"` 是字符串比较；`id = 9` 是数值比较。因此 `"09" = 9` 为真，而 `"09" = "9"` 为假；引号只决定字面量类型，双方都是字符串时才按序数比较。
- 结果表：

| 左侧字段 | 右侧字符串/标识符 | 右侧数字 | 右侧布尔 |
|---|---|---|---|
| String | 字符串序数比较 | 字符串能完整解析为数值时按数值比，否则不可比 | 字符串转数值，布尔转 0/1，按数值比 |
| 数字 | 字符串能完整解析为数值时按数值比，否则不可比 | 按数值比 | 布尔转 0/1：`field = true` 即 `field = 1` |
| Bool | Bool 转 0/1，字符串按数值解析：`broken = "1"` 匹配 true，`"true"` 不匹配 | Bool 转 0/1 按数值比：`broken = 1`、`broken > 0` 表示 true | 按 0/1 比较：`false < true` |

- 典型期望结果：`value=9` 时 `value > "50"` 为假（数值 9>50 不成立）；`id="10"` 时 `id < 2` 为假而 `id < "2"` 为真；`broken` 为 true 时 `broken > 1` 为假、`broken > 0` 为真；`broken = "false"` 为假。
- `in (...)` 对每个候选按同样的等值规则判断；逻辑 `and/or/not` 不变。
- 裸字段真值：Bool 取自身；数字非零即真（`0.5` 为真），只有 0 为假；字符串非空为真；集合非空为真。字段读取失败仍为假，`!=` 不会把读取失败变成真，不引入第三值逻辑。
- `like`/`regexp` 只做字符串匹配：字段为字符串或字符串集合时正常处理，数字/布尔字段一律不匹配（不按空串、也不自动转成文本）；`like` 支持 `\%`、`\_` 的字面量含义，非法正则或超时返回不匹配。
- 带值目录的字段先按目录把可识别标签解析为对应值，再进行上述比较；例如 `contraband_level > "高级违禁品"` 应按等级数值比较，而不是数字字符串和中文原文比字典序。无法识别的标签按不可比较处理。
- 整数及可解析为 Int64 的整数字符串之间精确比较。小数与超出 Int64 的十进制字符串使用有限双精度浮点数。字符串不允许空白、指数或单位。
