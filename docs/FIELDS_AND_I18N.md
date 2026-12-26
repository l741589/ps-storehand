# 字段 Provider 与本地化（现行实现）

## 资源清单与语言匹配（重构中）

以 `mod/config/i18n/index.json` 为入口。`languages` 声明标准语言码，`files` 列出资源文件。文件后缀中的语言码忽略大小写并按声明拼写索引，大小写变体不能重复注册同一资源。

游戏语言先匹配完整语言码及 `localeMap`（忽略大小写，连字符与下划线等价），再匹配主语言。例如 `pt-BR`、`PT_br` 和 `ptBR` 都使用 `ptBR`。`localeMap` 的目标和 `displayFallback` 的各项须使用已声明的标准拼写。重复回退项和冲突映射会中止加载。

> **状态**：现行实现参考，2026-12-20 按统一上下文和库存作用域更新，合并并取代归档中的 `PROVIDER_SPEC.md`、`PROVIDER_I18N.md`、
> `SCRIPT_LOCALIZATION.md`、`FIELD_I18N_AUDIT.md`、`FIELD_I18N_TABLES.md` 中仍有效的内容。
> 源码入口：`src/Storehand.Game/Providers/*.cs`、`src/Storehand.Game/Scripts/{ScriptBinder,ScriptTranslations}.cs`、
> `src/Storehand.Core/{Fields/*,Lang/TranslationIndex,Select/NameSpec}.cs`、`mod/config/i18n/`。
> 语法见 [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)；游戏侧事实见 [GAME_FACTS.md](GAME_FACTS.md)。

> 物品专属字段见[库存调查](ITEM_PROVIDER_PLAN.md)。现有及拟议字段的译名依据见[字段译名与计算规则](ITEM_FIELD_I18N.md)。

> [Provider 重构设计](ITEM_MAP_DESIGN.md) 的基础类型与现有字段已接入。[JSON Provider](JSON_PROVIDER_DESIGN.md) 从 `config/index.json` 按序加载。适用性、标签槽、Set 和 Percent 由配置指定。原生计算与领域 Map 由 C# 提供。

## 1. 已实现的架构

- 字段的声明、类型与可翻译目录由 provider（或条件求值器直接实现）提供。脚本编译前由 `ScriptBinder` 通过 `FieldRegistry` 校验/绑定字段名、可翻译的值、根/事件别名、栏名等，再交给编译器校验比较符和排序能力。**绑定发生在编译前**，未知字段/不可排序键是加载期错误。`QueryTarget` 持有一个或多个 `FieldValue`，通过 Kind 选择接收者。`FieldContext` 只携带深度、事件和求值缓存。仅有库存的根也能读取库存字段。`tag` / `feature` 的成员查询通过 Kind 绑定成员。事件位置仍读取事件快照，查询深度来自 ItemFieldProvider。
- 所有类型和字段使用同一基类 `Provider`，由 `Kind` 描述接收者，`ProviderId` 指定命名空间。`Provider<T>` 对引用对象做类型检查，每次读取先检查 `Supports`。静态字段通过 `Field` 创建强类型读取器，注册时直接索引 `FieldDefinition.Reader`。动态成员通过 `Get(key)` 绑定。注册、类型检查和翻译都使用同一份字段定义。字段名默认从 `providers/{ProviderId}/fields` 读取。Provider 可以覆盖 `FieldCatalog`。字段的 `ValueCatalog` 用于比较值，复合成员按绑定路径选择自己的值域。
- 同一 ProviderId 可以在同一接收者 Kind 上注册多组字段。完整字段键必须唯一，跨命名空间裸名按注册顺序选择当前实例首个适用的 Provider。先匹配接收者和 Supports，选中后读值缺失或比较失败均不回退。同一命名空间内译名重名仍报 compile.ambiguous_field，改用原始键。
- `CatalogResources.RegisterEnums` 在领域 Provider 加载前按域名顺序调用 `RegisterCatalog(name, keys)`。所有配置读取自 Storehand 的 `config/i18n/`，没有外部 MOD 加载入口。
- 基础字段由 4 个提供器注册，另有 21 个物品命名空间和 item 扩展。World 有 3 个字段，Item 有 20 个基础字段及原生成分字段，Inventory 有 3 个，游戏 1.0.1.5 的成分目录包含 41 项。`event.location` 由条件求值器直接处理。
- 液体量和容量由 `ItemFieldProvider` 直接读取，中文译名在 `providers/item.fields.zh.properties`。只有带 `LIQUID_CONTAINER_TAG` 且状态可用的物品支持这两个字段。空液体容器可匹配 `liquid = 0`，普通物品不会匹配。缺少容量标签时 `capacity` 读取失败。
- Kind 是字符串，`RegisterKind` 注册唯一的主 Provider，负责转换、比较及可选的 `IOrdered`、`IMembership`、`IProjection` 能力。`Register` 在已有 Kind 上扩展字段。点路径先绑定每段读取器，再按实例依次执行。主 Provider 可用 `CompileCompare` 预选比较谓词，返回 null 时由编译器选择通用比较逻辑。tag 和 feature 延迟到终点才展开候选值。
- FieldDefinition.Sortable 可空，缺省继承结果类型的 CompareSame 能力，false 禁用，true 但无比较器时注册失败。排序支持物品、唯一库存和世界根字段，缺失排后，同值稳定。

### 执行委托与 Provider 的生命周期

每次加载独立构建注册表。字段读取、实例检查、成员投影、集合判断、转换和同类型比较在绑定时提取为委托。转换属性返回 null 表示没有该转换能力，编译器据此选择比较路径。运行时仍根据当前物品执行检查、取值和比较。动态投影按结果 Kind 选择已经编译的谓词。

新增 Provider 时，返回的委托不要捕获 Provider 自身、字段定义、注册表或 AST。强类型扩展点包括 `SupportsReceiver`、`ReadNumber`、`ReadString`、`ReadBool`、`CompileTypedCompare` 和 `CompareReceivers`。可直接返回静态方法组，或仅捕获 TagKey、阈值等必要常量。详见[编译环境的释放](DELEGATE_COMPILER_DESIGN.md#31-编译环境的释放)。

### 物品 Provider 的代码组织

- [FieldRegistryFactory](../src/Storehand.Game/Providers/FieldRegistryFactory.cs) 按顺序注册基础字段、[值目录](../src/Storehand.Game/Scripts/CatalogResources.cs)、领域计算和 JSON 字段。更改注册顺序可能改变重名字段的选择。
- [JsonProviderFactory](../src/Storehand.Game/Providers/JsonProviderFactory.cs) 校验配置并创建 JsonItemProvider。它与 C# 领域类共用抽象基类 [ItemGroupProvider](../src/Storehand.Game/Providers/ItemGroupProvider.cs)。领域类分别声明 ProviderId、SupportedTags 和 Fields，按领域放在 `Providers/Domains/`。实现 Provider 的类名以 `Provider` 结尾，工厂类名以 `Factory` 结尾。
- [LookupMapProvider](../src/Storehand.Core/Fields/LookupMapProvider.cs) 负责键目录、成员检查和动态读取。[TraitEntryProvider](../src/Storehand.Game/Providers/Domains/TraitEntryProvider.cs) 只处理等级，[IngredientEntryProvider](../src/Storehand.Game/Providers/Domains/IngredientEntryProvider.cs) 处理数量和计量单位。两类条目各自定义默认数值。

## 2. 内置字段清单

物品扩展见 [JSON 配置索引](../mod/config/index.json)与 [C# 领域计算](../src/Storehand.Game/Providers/Domains)。184 个 JSON 顶层字段与 19 个 C# 字段使用相同的绑定入口。状态字典不可用或分组不适用时整个字段缺失。适用时，enabled 将禁用或缺少的标记读为 false，其他标量要求标签启用。集合没有成员时返回空集。脚本重载重新读取配置，任一组无效则记录错误并仅保留基础字段。

配方按材料 ID 合并同单位数量，单位冲突仍可用 has 检查存在性，数量和单位均不可读。植物按已注册的正等级特性查 rank。脚本示例见[物品专属条件](SCRIPT_LANGUAGE.md#物品专属条件)。

“译名”列是随附 `zh` 资源实际提供的标签；`—` 表示此表未列译名，可用原始键。`Sortable` 指可作 `max/min by` 的 Item 排序键。

| 作用域 | 字段 | Kind | Sortable | 中文资源 | 语义/来源 |
|---|---|---|---|---|---|
| World | `day` | Int | 是 | 天数 | `StoreStation.GetDayCounter()` |
| World | `cash` | Int | 是 | 信用点 | `PlayerStore.playerCash` |
| World | `open` | Bool | — | 营业中 | 卷闸 `!isClosed`；`before open_store` 时已为真 |
| Item | `id` | String | 是 | — | `GameItem.identifier` 内部资产 ID，区分大小写 |
| Item | `name` | String | 是 | 名称 | `GetDisplayName(true)`，含玩家改名 |
| Item | `uid` | Int | 是 | — | `uniqueId` 运行期实例编号，重载不保证稳定，勿写进长期规则 |
| Item | `value` | Long | 是 | 物品价值 | `GetCurrentValue(false,false,false,false,0)` 当前计算值 |
| Item | `base_value` | Long | 是 | 基础价值 | `GetBaseValue()`；旧拼写 `basevalue` 仍映射到它 |
| Item | `size` | Int | 是 | 占用格数 | `GetItemSize()` |
| Item | `depth` | Int | 否 | — | 当前搜索深度，不随面板层级增加 |
| Item | `tag` | tag_map | 否 | — | `modifiedState ?? state` 中 `valueEnabled` 的标签键；值目录 `item/tag` |
| Item | `type` | Set | 否 | 类型 | `item.itemTypes`；值目录 `item/type` |
| Item | `feature` | feature_map | 否 | — | 当前**可见**特性的 `category`；值目录 `items/feature`，输出内部类别 ID；可再按类别读状态/属性 |
| Item | `stolen` | Bool | 否 | 赃物 | `STOLEN_TAG` |
| Item | `contraband` | Bool | 否 | 违禁品 | `CONTRABAND_ITEM_TAG`（注意游戏另有 `CONTRABAND` 类型标签） |
| Item | `owned` | Bool | 否 | 已拥有 | `IS_OWNED_TAG` |
| Item | `is_container` | Bool | 否 | 是容器 | `CONTAINER_TAG` |
| Item | `is_machine` | Bool | 否 | 是机器 | `IsTag("MACHINE") || HasType("MACHINE")`，不只类型 |
| Item | `broken` | Bool | 否 | 已报废 | `BROKEN_MACHINE_TAG` |
| Item | `powered` | Bool | 否 | — | 仅 `is_machinery_powered` 标签启用状态，不是完整供电仿真 |
| Item | `contraband_level` | Int | 是 | 违禁品等级 | `CONTRABAND_LEVEL` 的 `valueInt`，缺省 0；值目录 `items/contrabandLevel` 标 1–4 |
| Item | `liquid` | Long | 是 | 液体量 | 汇总 `CURRENT_PART_*` 的 `valueInt` |
| Item | `capacity` | Long | 是 | 容量 | `LIQUID_CONTAINER_CAPACITY`；仅带 `LIQUID_CONTAINER_TAG` 的物品支持 |
| Inventory | `locked` | Bool | 否 | 禁止放入 | `GameInventory.IsInsertLocked()` |
| Inventory | `kind` | String | 是 | — | 仅 `grid` / `slot` 两值 |
| Inventory | `free` | Int | 是 | 空余格数 | 网格为面积减已占 `GetItemSize` 之和（下限 0）；单格 0/1 |
| Event | `event.location` | String | 否 | 地点 | 条件求值器直接读只读事件参数；仅旅行/返回四钩子有值 |

库存字段要求当前范围恰有一个独立库存。面板按库存实例去重，锁定或空满不影响数量。包含多个库存时请用 `::` 选栏，或用 `:has(::chill[locked])` 筛选所属物品。详见 [面板与唯一库存](SCRIPT_LANGUAGE.md#面板与唯一库存)。

上表列出 26 个基础字段，成分字段另计；**19 个内置字段名可翻译**（上表有中文标签的字段），另加事件字段标签 `location=地点`，实际中文标签资源共 20 项。`id/uid/depth/tag/feature/powered/kind` 保留原键；其中 `tag/feature` 的**值**有各自的类别/状态词表，不等于翻译字段名。

补充：

- **`category` 属于已移除能力，不再作为现行/待实现字段。** 它不在当前 `BuiltinProviders.cs` 注册表中，旧文引用会加载期报未知字段；分类请用游戏的 `type`。
- [成分字段](PART_FIELD_DESIGN.md)由内置的 `PartFieldProvider` 提供，类型为可排序的 `percent`。使用游戏 `Mechanic` 表的成分译名。可使用限定名固定来源，`part:WATER` 或 `part:水` 指定成分。百分比只在分母有效时参与比较，其他标量比较使用含量。
- `Item` 的 `type` 是无附加值集合，`feature` 也是集合；两者用 `has`/`has any/all/none`。`feature = 状态` 是允许的简写；`type = …`、`tag = …`、`type in (…)`、`tag in (…)`、`type.X` 都会被加载期拒绝。
- `tag` 的六字段有效值/多值比较和 `tag.X.valueInt` 等显式属性、`feature.<类别>[.<属性>]` 的可见状态读取由 `ItemQuery`/`CondEvaluator` 实现；语法摘要见 [SCRIPT_LANGUAGE.md §5.1](SCRIPT_LANGUAGE.md#51-typetagfeature-成员)。功能类别/状态可写内部 ID 或译名，属性名固定英文。

## 3. 脚本语言的本地化行为

### 3.1 语言来源与优先级

- 资源清单声明 12 种语言。Core 词法器目前只接受以下 11 个脚本语言码，尚不接受 `tr`：`en, zh, ja, de, ru, es, pl, fr, ptBR, ko, it`。文件可声明 `-- lang: zh, en`；未声明只取加载时玩家语言并给 `compile.default_language` 警告；**重复的 `-- lang` 声明或非法代码是加载期错误**，但同一列表里重复写同一代码（如 `zh, zh`）当前被接受并保留重复项。声明后按书写顺序，不读后续玩家语言切换。`disabled` 标头见语言文档。
- 每轮加载或检查按语言缓存索引。反查先在全部声明语言中检查稳定 ID，再按声明顺序查正式译名，最后按同一顺序查别名。找不到时 `TryResolve` 返回 false，`Resolve` 保留输入。
- 同一正式译名可对应多个 ID。`ResolveAll` 保留命中语言中的候选，`Resolve` 取首项；`DisplayForScript` 遇到译名不能唯一回读时输出 ID。别名只用于输入，不进入 `Labels`。不同 ID 争用同一别名会中止加载。字段裸名冲突时写限定名，如 `item:value`。
- 显示/排序只用**首选语言**（声明列表第一项）；缺译退回 ID。`name` 排序用首选语言的游戏物品名（玩家改名保留自定义原文）；其他可排序的字符串字段若带 `ValueCatalog`，排序值显示为首选语言标签、缺译退回 ID，再按序数比较。运行期取不到排序字段的候选排在后面，键相等保持原稳定顺序。数值按原始值，不受译名影响。
- 普通 `name` 条件、`like`、`regexp` 针对**实际显示文本**（玩家改名优先）；声明语言含游戏物品名时，引号/裸显示名也可通过游戏 `Item` 表跨语言匹配非自定义名。排序的“首选语言译名”不改变条件对实际文本的语义。

### 3.2 哪些名称/值会绑定

- 作物编号、收获物编号和配方产物使用 `items/name` 目录。口味和机器 DNA 特性使用 `enums/plant/trait`。鱼种、动物物种和制造商分别从 `enums/fish.species`、`enums/animal.species`、`items/manufacturer` 的 `.keys.properties` 注册 ID 并查游戏原生表。
- 已移除 55 条中文直接覆盖，其中 53 条与原生译文相同，另两条恢复原生字段名。旧脚本中的 `chem:注射器标签` 改用 `chem:标签`（`chem:injector_label`），`module:卡住` 改用 `module:模组卡住`（`module:stuck`）。`标签` 在这里表示注射器的标签编号，查询物品标签集合仍用 `tag has`。
- 清单外旧文件不会加载。升级前备份自定义内容，按新路径合并并登记到 files。

| 对象 | 绑定方式 | 范围与边界 |
|---|---|---|
| 根、事件 | `script/root` 和 `script/event` | 脚本按声明语言读取。全局入口另追加 zh 别名。旧 aliases 基表按 root 和 event 拆分，去掉命名空间前缀，合并到 `script/{域}.zh.alias.properties`。其他语言的旧扩展按相应语言合并，同一别名不能指向多个 ID。 |
| 字段名 | `providers/<providerId>.fields.<code>.properties` 和对应的 `.keys.properties` | 直接译名优先，再读游戏表键映射。缺省域缺资源时使用字段 ID。 |
| 类型 `@TYPE`、`type has …` | 游戏 `Mechanic` 表 `type_*`；排除 `ALL_TYPE`、`ALL_TYPE_EXCEPT_CONTRABAND` 两个客户端规则 | 当前 1.0.1.5 中文表给出 62 个候选；内部值是大写类型名。原始 ID 总可用。 |
| 标签 `#TAG`、`tag has …` | `items/tag.keys.json` 导入类型原表，支持直接译文覆盖 | 默认排除 `CONTRABAND`，避免与违禁品状态冲突。 |
| 特性类别/状态 | 正常匹配/菜单用 `items/featureCategory.keys.properties`（15 类）+ `items/condition/{category}.keys.properties`（58 条类别.状态 → Mechanic 键）及原生显示文本 | 只用于当前可见的 `ItemFeature`/Condition；`featureCategory`/`condition` 另有内部名可写。原生显示文本始终参与。水质按 `../data/waterId.properties` 将 `customValue` 转成稳定 ID，未知数值回退原始标识，显式 `.identifier` 始终读原值；揭露前后取对应状态。 |
| `items/feature` 目录资源 | `items/feature.keys.properties`（32 个 ID → Mechanic 键），加载到 `items/feature` 索引 | 32 条覆盖 29 个单一候选 + `free`/`shabby`/`second_hand`；33 个同名歧义、2 个多键、`replica` 未映射。**但当前生产路径的 `feature` 条件绑定/菜单匹配并不消费该索引**（仅单测直接查询它），不能据此认为 `feature = 冰镇` 等跨语言靠这 32 键解析；实际按上一行类别/状态映射与原生文本。 |
| 违禁等级 | Int 目录 `items/contrabandLevel`，ID `"1".."4"` 映射 `mech_contraband_low/mid/high/critical` | 支持 `contraband_level in ("高级违禁品", …)`：精确的字符串/标识符被编译成整数再比较；`0` 无确认标签，用数字。这是已实现的整数目录，不再是“待扩展”。 |
| 物品名/类型名/特性文本 | 游戏 `Item` 表 `item_<id>_name`、`Mechanic` 类型/特性/条件文本 | 优先用声明语言表，缺项规则见上；玩家改名的自定义名保留原文。 |
| 栏名 | `script/pane.keys.properties` 映射冰箱栏位，闪电图标栏保留 `power` 原名 | 静态角色可用 `::role` 或对应声明语言显示名，也可 `::序号`（0 起）。没有静态映射的动态栏位可回退原生 `panel.label` 文本，但**仅当文件语言列表包含玩家当前语言**；否则只可用 role/序号/已映射名。 |
| 地点值 `event.location` | `eventField` 标签来自 `providers/event.fields.zh.properties` 的 `location=地点`；值目录 `script/location` 取 `ClientName/name_dr._jackson`、`UI/commissary_title`、`UI/ui_transit_dumping_ground` | 触发参数内部值仍是 `dr_jackson/commissary/dumping_ground`；`event.地点 = "配给站"` 等会绑定到内部 ID。`event.` 是语法前缀，不写入资源键。 |

本地化在加载时绑定。修改清单或资源后重新加载脚本。属性按首个等号分割，支持 `\n`、`\\` 和别名中的 `\,`。非法行、重复键和重复资源会中止加载。

## 4. 资源与证据边界

### 枚举自动注册

加载器只读 [index.json](../mod/config/i18n/index.json) 的 `files`。规范化后位于 `enums/` 下的域自动注册。其他路径需要在清单的 `enumDomains` 中列出，例如 `items/manufacturer`。同一域只登记一次。Provider 用 `valueCatalog` 引用完整域名。

例如为现有字段添加健康状态枚举，在 `enums/animal.health.keys.properties` 中写入以下内容，将文件加入 `files`，再把字段的 `valueCatalog` 设为 `enums/animal/health`。示例使用原始 ID，不依赖游戏中存在特定翻译键。

```properties
healthy=-
sick=-
```

- **静态枚举**默认以 `keys.properties` 左列为成员，按序数排序。右侧可改成 `表名:键`。无游戏表译名的成员也要保留，如 `gunmod.slot.keys.properties` 中的 `special=-`。中文直接译文仍可显示“特殊槽位”。只有译文不能创建成员。
- **独立白名单**可在同域 `keys.json` 中声明 `ids`，译文和映射只能引用名单中的 ID。无需重复维护与映射完全相同的名单。
- **动态枚举**由同域 `keys.json` 的 `idsFrom` 指定数据源。当前支持 `plantTraits`，按游戏 `PlantTraitRegistry.All` 顺序注册。映射和译文仅提供名称，缺译时保留游戏 ID。新增数据源需要游戏侧适配器。同一域不能同时指定 `ids` 和 `idsFrom`。
- 未知数据源、空成员表、重复成员或重复登记会导致扩展 Provider 加载失败。修改后重新加载脚本并检查加载报告。新增枚举不会自动创建可读取的字段。

### 旧别名离线迁移

从仓库根目录构建 Catalog 测试项目后运行以下命令。输入是旧版 aliases 目录，输出必须是新目录。工具将仓库随附资源与旧别名合并，基础别名归 zh，语言文件及 extra 归相应语言。保留输入，冲突时停止。输出不包含其他自定义译文，部署前逐项核对差异。

```powershell
dotnet tests/Storehand.Catalog.Tests/bin/Release/netcoreapp3.1/Storehand.Catalog.Tests.dll --migrate-aliases ./old/aliases ./new-i18n
```

### 配置示例

以下文件都在 `mod/config/i18n/` 下。修改后重新部署配置并重新加载脚本，让绑定阶段重建语言索引。

| 文件 | 示例 | 效果 |
| --- | --- | --- |
| `script/pane.keys.properties` | `chill=Mechanic:mech_fridge_label_chill` | 按脚本语言读取冷藏栏译名 |
| `script/pane.keys.properties` | `power=-` | 注册角色 ID，省去查表 |
| `script/location.keys.properties` | `commissary=UI:commissary_title` | 从 UI 表读取地点名 |
| `script/location.keys.properties` | `dr_jackson=ClientName:name_dr._jackson` | 从 ClientName 表读取人名 |
| `items/tag.zh.properties` | `CONTRABAND_ITEM_TAG=违禁品` | 显式指定中文状态标签 |
| `items/tag.keys.json` | `"exclude": ["CONTRABAND"]` | 跳过同名类型到标签的自动映射，仍可查询类型 |
| `../data/waterId.properties` | `9990=mech_condition_pure_water` | 将纯水的原生数值映射到脚本状态 ID |

新增标签时，可先检查游戏 `Mechanic` 表的 `type_*` 译名。若同名类型和标签语义不同，在导入规则的 exclude 数组中写入大写 ID，再按需添加显式标签译名。排除项只影响自动发现，显式标签仍会注册。

### 水质匹配

游戏 1.0.1.5 的 `ItemConditionList` 为六种水质设置了不同的 `customValue`。脚本先按数值查 `../data/waterId.properties`，再用 `items/condition/{category}.keys.properties` 中对应的 `CATEGORY_WATER_PURITY` 下的状态 ID 查译名。游戏升级后应复核这两份配置与原生创建方法。

例如，英文脚本可用 `feature.CATEGORY_WATER_PURITY = "Pure Water"`，也可直接写 `feature.CATEGORY_WATER_PURITY = mech_condition_pure_water`。即使对象保留了旧语言的文本，默认条件仍接受该文本。要检查游戏对象保存的原始标识，用 `feature.CATEGORY_WATER_PURITY.identifier`。

### 资源格式与探测范围

- 游戏表引用须写成 `表名:键`，例如 `Mechanic:liquid_water`。单独的 `-` 表示停止查找并保留 ID。中文直接译文优先于游戏表引用。类型覆盖可新增 `items/type.zh.properties`，违禁等级映射见 `items/contrabandLevel.keys.properties`。
- 例如 `providers/part.fields.keys.properties` 中的 `WATER=Mechanic:liquid_water` 按脚本语言查表。要覆盖中文，新增 `providers/part.fields.zh.properties`，写入 `WATER=清水`，将相对路径加入 `index.json` 的 `files`，重新加载脚本。原始字段键仍有效。
- 归档的 `FIELD_I18N_TABLES.md` 是 1.0.1.5、11 份语言导出、样本 1671 件/46 种物品/579 启用标签的**探测证据附录**，列出游戏表 64 个 `type_*` 键、64 个特性 ID 等；样本中有 47 个同名标签，运行时自动映射不受该样本限制。原表随档保存以供复查，不把整份导出或样本隐私数据提交入库。
- 旧导出中 it/ko/ptBR 缺少部分 Mechanic 条目是**导出覆盖限制**，不能据此断言游戏永久缺译；当前代码遇到缺译回退 ID/原文。具体标签/候选数量随游戏语言表变化，以运行时表和源码为准。
- 原生标签仍只把 `valueEnabled` 的键算入 `tag`；`CONTRABAND_LEVEL` 可同时带整数/字符串，`items/feature` 只收可见状态（禁用/隐藏/伪装处理见 `ItemQuery.Visible`）。`#损坏/#自有` 不是现行标签译名；裸标志词 `损坏/自有/赃物/违禁品/机器` 在 `Selector.MatchesFlag` 中仍有兼容匹配（并有 `已报废`→`broken`、`已拥有`→`owned` 的语言化映射），新脚本优先用原始英文标志或 `stolen`/`owned`/`broken` 字段。
- 内置字段中文标签如“物品价值/空余格数”是随附资源里已采用的名称（部分为项目拟名，不全是游戏界面逐字原文）；实现状态以 `BuiltinProviders.cs` 与 `mod/config/i18n/` 为准。`free`、`locked` 已有真实读取并通过 F06/F12 自检，不再处于“未定”状态。

## 5. 标量比较

普通比较支持字段或聚合结果作为右值。裸标识符在绑定阶段先查字段，未命中才按原字面量规则解析。带引号的值仍可经值目录翻译。前导点强制引用字段，例如 `value > .base_value`。运行时字段缺失不会重新解释为文本。动态值同型且可排序时使用该类型的比较器；涉及基因等级、百分比阈值时请使用对应字面量。

集合 Provider 通过 `ISequenceProvider` 声明成员 Kind 和枚举委托。集合字段可以直接聚合，或用 `[]` 展开后投影。可用 `it` 引用当前成员，例如 `count(type[it = "FOOD"])`。集合与内容物查询见[聚合规则](AGGREGATE_AND_IF_DESIGN.md)。

采用统一的 **标量宽容比较**，但明确排除空串自动变 0、十六进制/Infinity 等怪癖。类型转换只由两侧的值和类型决定，不取决于谁是字段、谁是字面量；`=`、`!=` 和四个大小比较使用同一套类型判定。

本节规则不覆盖 `gene_number`。七个动物基因字段及五个数值成员使用该专用 kind：数字仍按原始值比较；等级字符串和百分比字面量走独立的等级/基础值语义，非法字符串不能回退到本节规则。详见[基因比较与配置](GENE_COMPARISON_DESIGN.md)。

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

## JSON 复合类型

[配置索引](../mod/config/index.json) 的 `types` 列出 [types 目录](../mod/config/types)下的文件名。每个文件是一个数组，可声明多个类型。类型用 `id` 命名，包含有序的 `members` 和可选的 `default`。以下为 [gun.json](../mod/config/types/gun.json) 的定义。

```json
[
  {
    "id": "gun_attribute",
    "default": "value",
    "members": {
      "value": { "kind": "int", "tag": "GUN_CURRENT_{attr}_TAG" },
      "base": { "kind": "int", "tag": "GUN_{attr}_TAG" }
    }
  }
]
```

在 Provider 的 `fields` 中引用该类型。

```json
{
  "accuracy": { "kind": "gun_attribute", "args": { "attr": "ACCURACY" } }
}
```

- 成员支持 `int`、`long`、`float`、`double`、`string`、`bool` 和 `enabled`。后者沿用启用状态语义，标签缺失也能读到 false。成员不嵌套其他复合类型。
- 标签中的 `{参数名}` 在加载时按同名 `args` 字符串替换一次，允许多个参数和重复引用。参数名遵循 ASCII 标识符规则，区分大小写。字段级 `tags` 对象可按成员名指定完整标签，优先于模板。缺少标签、缺少或多余参数、递归引用、未知覆盖成员和无效默认成员会使整包加载失败。
- 成员独立取值。`has` 判断能否读到该成员，零、false 和空字符串均算有值。成员名支持 `<类型>.members.zh.properties` 等目录译名。拼错成员在绑定时报错。
- 默认成员决定直接比较、AsNumber、AsString、AsBool 和排序能力。无默认成员时只能查询成员或用 `has`。排序仅使用默认成员，缺失排末尾，同值保持原顺序。
- 三个内置复合类型以 `value` 为默认成员。`gene` 另含 `a`、`b`、`partner_a`、`partner_b`，五个成员的值类型均为 `gene_number`；`module_attribute` 另含 `temp`、`learning_max`，`gun_attribute` 另含 `base`。旧平铺字段不再注册。Percent 和 Set 沿用现有规则。
