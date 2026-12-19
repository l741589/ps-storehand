# Provider 字段定义与本地化设计草案

已实现脚本绑定与内置资源。下文 C# 片段为设计示意，实际签名见 [IFieldProviderV2](../src/Storehand.Game/Providers/IFieldProvider.cs) 和 [FieldDefinition](../src/Storehand.Core/Fields/FieldDefinition.cs)。配套阅读 [脚本语言规则](SCRIPT_LOCALIZATION.md) 与 [Provider 注册规范](PROVIDER_SPEC.md)。本稿细化字段定义、资源格式和名称绑定，示例均为拟议格式。

内置字段是否翻译以[游戏译名探测报告](FIELD_I18N_AUDIT.md)为准。下文的 containerKind 演示共享词表的结构，当前不会启用此映射。

## 1. 结论与边界

建议将 Fields 升级为只读字段定义集合。字段定义描述可查询的键、返回类型、排序能力，以及到哪里查找名字。TryGet 继续接收稳定字段键，返回当前原始值。语言资源由脚本加载器解析，provider 不需要为每种语言预先计算值。

例如 `where 类型 = "医疗品"` 有两次独立查询。先在物品字段中将“类型”绑定为 type，再在类型词表中将“医疗品”绑定为 MEDICAL。运行时只检查集合是否含 MEDICAL。对于 `where 物品价值 >= 100`，第二步完全省略。字段名可以翻译，并不意味着所有取值都需要翻译。

旧版 [IFieldProvider](../src/Storehand.Game/Providers/IFieldProvider.cs) 保留字符串字段枚举。[ProviderRuntime](../src/Storehand.Game/Providers/ProviderRuntime.cs) 注册五个 V2 内置实现。[FieldRegistry](../src/Storehand.Game/Providers/FieldRegistry.cs) 支持作用域和模组限定键。

### 现有接口

IFieldProviderV2 继承原接口，公开只读定义列表并显式实现旧版字段键枚举。FieldRegistry.Register(owner, provider) 指定来源。自定义值词表先调用 RegisterCatalog(owner, id, keys)，再用 owner/id 引用。内置词表由 ScriptTranslations 读取游戏表和 properties；itemFeature.keys.properties 记录 ID 到游戏键的映射。外部 JSON Provider 自动发现不在本次实现范围内。

## 2. 字段定义

建议字段定义放在 Core，保持与 Unity 解耦。以下为接口形状示意，构造函数和校验省略。

```csharp
public sealed class FieldDefinition
{
    public string Key { get; }              // 稳定默认名，例如 base_value
    public FieldKind Kind { get; }          // 复用现有 FieldKind
    public bool Sortable { get; }           // 默认 false
    public TextRef Label { get; }           // 默认 Resource(Key)
    public string ValueCatalog { get; }     // 默认 null，原始值
}

public interface IFieldProviderV2
{
    string ProviderId { get; }
    FieldScope Scope { get; }
    IReadOnlyList<FieldDefinition> Fields { get; }
    bool Supports(in FieldContext ctx);
    bool TryGet(in FieldContext ctx, string field, out FieldValue value);
}
```

- Key 兼作无翻译时的脚本拼写。原始键不随语言变化。ProviderId 为稳定资源名，例如 item、container，禁止以类名或翻译名推导。模组 ID 从注册来源取得。ProviderId 在同一模组内唯一，不增加脚本限定名层级。
- Label 可取 Resource（本 provider 资源文件中的字段键）、Game（游戏表名与完整键）或 None（仅原始键）。Game 必须同时给出表和键。不要猜测所有 UI 文案都具有可复用的字段含义。
- ValueCatalog 引用独立词表，名称使用 `modId/catalogId`。基础设计只对 String 标识符或 Set 的成员生效。数值、布尔、自由文本、玩家输入默认不转换。违禁品等级已确认存在整数枚举，若要支持其译名，需单独增加带类型的 ID 编解码，避免把数值比较变成文本比较。
- Sortable 为显式能力。首版允许 Int、Long、Float、String，拒绝 Set、Object；Bool 暂不开放。允许运行时缺值，TryGet 返回 false 与返回 0 或空串必须区分。成功返回时检查 FieldValue.Kind 与声明一致。
- 字段定义在注册时复制并校验。字段身份为 (modId, scope, key)，同一模组同作用域重名拒绝注册。跨模组限定名沿用 `modId:key`。同一字段转发到不同作用域时可复用定义；例如 ItemLiquidFieldProvider 与 LiquidFieldProvider 共用同一组定义和语言资源，注册项显式指定资源所属 provider。

## 3. 两类语言文件

所有自定义 i18n 资源使用 UTF-8 properties。每个模组以自己的资源目录为根，集中代管时按 modId 分目录。locale 使用游戏语言代码。文件名中的 ID 必须是稳定标识符，禁止路径分隔符和目录跳转。

| 文件 | 左侧 | 右侧 | 谁引用 |
|---|---|---|---|
| `i18n/<providerId>.fields.<locale>.properties` | 字段 Key | 一个字段译名 | 该 provider 的字段定义 |
| `i18n/<catalogId>.values.<locale>.properties` | 稳定值 ID | 一个值译名 | 所有引用该词表的字段和选择器 |

两类文件可以分别缺省。字段定义、类型、排序能力、游戏翻译键引用和词表关联都留在注册元数据中。语言文件只放译文，不重复声明结构。提供哪些语言不会改变可用字段和合法值集合。

### 3.1 字段键

`i18n/item.fields.zh.properties`：

```properties
value=物品价值
base_value=基础价值
type=类型
name=名称
is_container=是容器
is_machine=是机器
```

每个字段每种语言最多一个译名，暂不支持 alias。原始键始终可用。若字段 Label 指向游戏表，例如 UI 的 book_ribwich_base_value_title，则应从上例删除 base_value 这一行。每个字段只选一个来源，重复配置应给出诊断。缺译时仍可使用原始键。

### 3.2 共享值词表

`i18n/containerKind.values.zh.properties`：

```properties
grid=网格
slot=槽位
```

`i18n/containerKind.values.en.properties`：

```properties
grid=Grid
slot=Slot
```

`i18n/itemTag.values.zh.properties`：

```properties
STOLEN_TAG=赃物
CONTRABAND_ITEM_TAG=违禁品
IS_OWNED_TAG=已拥有
BROKEN_MACHINE_TAG=已报废
```

### 3.3 读取规则

实际资源根为 `mod/config/i18n/`。采用简单的 properties 子集。忽略空行及首个非空白字符为 # 或 ! 的注释行，按第一个等号分隔，去掉两端空白。逗号和后续等号是文本的一部分，不拆成别名。首版不支持续行和转义，直接写 UTF-8 字符。空键、空译文、缺少等号或同一文件键重复均报告文件和行号。字段译名必须能作为脚本中的单个合法字段标识符使用，保留词冲突应提示改用原始键。值译名可在条件中用引号包裹。

已有 AliasConfig.ParseEntries 要求带点的命名空间，并按逗号拆分别名，不能直接复用。事件和根容器的别名配置维持原行为。

## 4. 词表定义与复用

词表按 `modId/catalogId` 独立注册，生命周期不依赖具体 provider。文件定位使用词表所属模组和 catalogId。字段只持有可空引用 ValueCatalog。未指定时不加载任何值资源，直接比较原始值。不得按 FieldKind 或字段同名推测词表。

| 使用方 | 返回类型 | ValueCatalog |
|---|---|---|
| 拟议 container.kind | String | storehand/containerKind |
| 扩展示例 item.target_kind | String | storehand/containerKind |
| 扩展示例 item.allowed_kinds | Set | storehand/containerKind |
| 内置 item.type 与选择器 @ | Set / 选择器 | storehand/itemType |
| 内置 item.tag 与选择器 # | Set / 选择器 | storehand/itemTag |
| 内置 item.value | Long | 无 |

前三行共享同一份 grid 和 slot 译文。String 比较单个 ID，Set 检查成员。扩展字段仅用于说明复用方式。即使两个字段都是 Set，只要值的含义不同，也应引用不同词表。

### 4.1 词表来源

在代码或现有的非语言注册配置中声明词表。以下为注册示意，不新增词表翻译清单文件。

```csharp
Catalog("storehand/containerKind")
    .Resources("grid", "slot");

Catalog("storehand/itemType")
    .GamePrefix("Mechanic", "type_", IdCase.UpperInvariant);

Catalog("storehand/itemTag")
    .Game("MEDICAL", "Mechanic", "type_medical")
    .Game("NARCOTIC", "Mechanic", "type_narcotic")
    .Resources("STOLEN_TAG", "CONTRABAND_ITEM_TAG",
               "IS_OWNED_TAG", "BROKEN_MACHINE_TAG");
```

- Resources 从本词表的 values 文件取译文。稳定 ID 由注册时提供的清单或可枚举的数据源确定。不能从某个语言文件倒推 ID 集合。
- Game 指定值 ID 与游戏表、键的对应关系。GamePrefix 枚举游戏表中符合前缀的键，剥离前缀并按约定转换成 ID。只有正向模板无法支持译名反查。
- 同一词表可以混用来源，但同一个 ID 只能有一个来源。仅依赖游戏表的词表无需 values 文件。未登记的动态值仍可按原始 ID 使用。
- 词表按所属模组、词表 ID、语言和资源版本缓存。多个 provider 复用同一份正反向索引。缺少某种翻译只影响该语言；引用不存在的词表属于注册错误。

## 5. 内置字段建议

完整字段决策及证据见[探测报告](FIELD_I18N_AUDIT.md)和[译名附表](FIELD_I18N_TABLES.md)。字段名与成员名分别判定。tag、feature 作为内部集合保留原键，已核实的玩家可见成员可以翻译。type 词表排除客户收购规则，tag 词表排除同名冲突。纯数值不翻译；contraband_level 是有明确原文的整数枚举，应按声明的 Int 类型将精确译名编译成数值。kind、powered 先核对运行时语义。

## 6. 加载、匹配与排序

1. 先注册 provider、字段和词表，再读取脚本标头。解析 `-- lang: zh, en` 时按顺序加载这两种语言，未声明则取加载时的玩家语言。禁用额外语言回退。维持既有标头识别方式和未来指令注册机制。
2. 建立每语言的正向索引 ID → 译名和反向索引译名 → ID 集合。缓存按资源版本、所属模组、词表或字段作用域、语言隔离。配置重载时重建索引并重新绑定脚本。
3. 先解析限定来源和原始键，再依次查语言。在首个命中的语言内，译名冲突时绑定先定义的目标并告警，不跳到下一语言。原始 ID 始终优先。缺翻译只影响该语言的译名，缺词表定义、非法类型组合、重复 ID 属于配置错误。无法枚举的动态 ID 原样透传，检查工具可提示未识别的文字。
4. 仅对支持相应操作的字段转换精确字面量，包括等值、不等值和 in 成员。保持原有集合比较语义。正则、通配符、自由字符串不做 ID 替换。@ 与 # 复用词表，各自保留独立的运行时判定。
5. 排序键与条件键使用同一绑定逻辑。排序前每个候选取值一次。数值保持数值比较；普通字符串按原文序数比较；可排序的词表型 String 使用第一顺位语言的译名，缺译用 ID，禁止逐项回退到第二语言。name 可通过内置排序键函数按物品 ID 取第一语言译名，玩家改名保留原文。缺值置后，平局保留原序。
6. 脚本排序已改用已绑定字段读取。未知字段和不可排序字段在编译时报告，不再退回 UID。容器回退、物品液体转发、事件和深度等特殊路径都应使用同一套字段键绑定。

### 6.1 译名反查冲突

- **定义阶段**：自带资源按每种语言检查唯一性。字段在同一模组、同一作用域内检查，值在同一限定词表内检查。不同 ID 共用译名时优先在定义中消歧，必要时只开放其中一项的译名，其余仍可用原始 ID。检查也要发现译名被其他原始键遮蔽的情况。
- **解析阶段**：先应用显式模组限定、原始键优先和文件语言顺序。若同一优先级仍有多个目标，即使来自同一模组，也保留首个定义，不覆盖、不合并、不使脚本失败。相同 ID 重复命中只计一次。每次建立索引时对每组冲突警告一次，列出语言、作用域或词表、译名、选中的 ID 和其他候选来源。
- **顺序**：沿用 Provider 注册顺序（内置、JSON、代码），同一 Provider 取 Fields 声明顺序，显式词表取条目声明顺序。翻译文件只提供文本，调整译文行序不改变优先级。对没有声明顺序的游戏前缀生成项，建议按完整游戏键的序数升序生成。重载相同输入时必须得到同一结果。
- **边界**：同一模组同一作用域重复声明原始字段键仍按注册规范处理。译名冲突只影响反查，不改变 ID 的正向显示，也不改变运行时 Supports 和 TryGet 的派发。

例如同一词表按顺序声明 retailMarkUp、retailMarkupBuy，外部中文资源把两者都译作「零售加价」。反查该译名取 retailMarkUp，并报告冲突；直接写 retailMarkupBuy 仍取第二项。若优先语言存在冲突，后一语言的唯一命中也不能抢占。

## 7. 接口迁移与验收

直接改变已发布接口 Fields 的返回类型会破坏源代码及二进制兼容性。若确认没有外部实现，可直接升级 IFieldProvider；否则建议保留旧接口，新增独立 V2 接口，二者统一适配到内部注册表。旧实现只知道键名，内部用可空 Kind 表示未知，沿用运行时条件读取，默认不开放排序和译名。不要用 Object 冒充未知类型。

- 迁移五个内置实现、注册表、编译器字段检查和自检 provider。当前 F11 测试注册顺序，需另测同模组重复与跨模组限定名。不得在尚无所有者信息时把所有旧 provider 都判作同一模组。
- 用示例资源验证从译名反查 ID、用 ID 取译名、缺译、译名冲突、跨语言顺序、跨 provider 共享词表、重复文件键及重载后缓存失效。覆盖同模组重名、调换定义顺序、只调整译文行序、原始 ID 直达和警告去重。
- 对照 @、# 和字段条件，验证相同的译名解析、各自的匹配行为及原始 ID 兼容性。覆盖动态未登记 ID、玩家改名和正则原文。
- 验证第三方数值排序、条件与排序键一致、首语言缺译、相同主键、集合拒绝排序、错误返回类型以及旧 provider 兼容路径。
