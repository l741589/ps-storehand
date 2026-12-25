# Storehand 翻译域、资源文件与特殊处理盘点

2026-12-25 · 基线 `750e1b0` · 静态核对。本文记录迁移前行为，目标见[资源化设计](I18N_DESIGN.md)。现行使用说明见[字段与本地化](FIELDS_AND_I18N.md)。统计不含测试夹具、归档或游戏安装目录。未实测各语言游戏表中的条目及冲突。

## 1. 资源清单

以下路径相对 [mod/config](../mod/config/)。行数按非空、非注释行计，未去重，不能等同于成功加载的 ID 数。右列是**拟迁移位置**，相对新 i18n 根目录，方括号表示需要拆分或转换。目录分隔符与文件名前缀中的点均表示逻辑层级，注册时统一加 `storehand/`。表中每项只列一种推荐写法，等价路径重复注册同一语言和种类必须报错。没有资源文件的域见第 2 节。

| 当前文件 | 数据行 | 目标 |
|---|---:|---|
| `aliases/aliases.properties` | 24 | `[script/root.zh.alias.properties + script/event.zh.alias.properties]` |
| `i18n/ammo.fields.keys.properties` | 1 | `providers/ammo.fields.keys.properties` |
| `i18n/ammo.fields.zh.properties` | 1 | `providers/ammo.fields.zh.properties` |
| `i18n/animal.fields.keys.properties` | 11 | `providers/animal.fields.keys.properties` |
| `i18n/animal.fields.zh.properties` | 14 | `providers/animal.fields.zh.properties` |
| `i18n/animal.sex.keys.properties` | 2 | `enums/animal.sex.keys.properties` |
| `i18n/animal.species.keys.properties` | 1 | `enums/animal.species.keys.properties` |
| `i18n/animal.status.keys.properties` | 3 | `enums/animal.status.keys.properties` |
| `i18n/battery.fields.zh.properties` | 1 | `providers/battery.fields.zh.properties` |
| `i18n/berry.fields.zh.properties` | 2 | `providers/berry.fields.zh.properties` |
| `i18n/chem.fields.keys.properties` | 5 | `providers/chem.fields.keys.properties` |
| `i18n/chem.fields.zh.properties` | 4 | `providers/chem.fields.zh.properties` |
| `i18n/converter.fields.zh.properties` | 3 | `providers/converter.fields.zh.properties` |
| `i18n/dna.fields.zh.properties` | 3 | `providers/dna.fields.zh.properties` |
| `i18n/document.fields.zh.properties` | 5 | `providers/document.fields.zh.properties` |
| `i18n/event.fields.zh.properties` | 1 | `providers/event.fields.zh.properties` |
| `i18n/fish.fields.keys.properties` | 4 | `providers/fish.fields.keys.properties` |
| `i18n/fish.fields.zh.properties` | 19 | `providers/fish.fields.zh.properties` |
| `i18n/fish.species.keys.properties` | 6 | `enums/fish.species.keys.properties` |
| `i18n/fish.stage.keys.properties` | 6 | `enums/fish.stage.keys.properties` |
| `i18n/food.fields.keys.properties` | 1 | `providers/food.fields.keys.properties` |
| `i18n/food.fields.zh.properties` | 7 | `providers/food.fields.zh.properties` |
| `i18n/gene.members.zh.properties` | 5 | `types/gene.members.zh.properties` |
| `i18n/gun_attribute.members.zh.properties` | 2 | `types/gun_attribute.members.zh.properties` |
| `i18n/gun.fields.keys.properties` | 2 | `providers/gun.fields.keys.properties` |
| `i18n/gun.fields.zh.properties` | 8 | `providers/gun.fields.zh.properties` |
| `i18n/gunmod.fields.keys.properties` | 6 | `providers/gunmod.fields.keys.properties` |
| `i18n/gunmod.fields.zh.properties` | 1 | `providers/gunmod.fields.zh.properties` |
| `i18n/gunmod.slot.keys.properties` | 5 | `enums/gunmod.slot.keys.properties` |
| `i18n/gunmod.slot.zh.properties` | 1 | `enums/gunmod.slot.zh.properties` |
| `i18n/ingot.fields.zh.properties` | 3 | `providers/ingot.fields.zh.properties` |
| `i18n/inventory.fields.zh.properties` | 2 | `providers/inventory.fields.zh.properties` |
| `i18n/item.condition.keys.properties` | 58 | `[items/condition/{category}.keys.properties]` |
| `i18n/item.contrabandLevel.keys.properties` | 4 | `items/contrabandLevel.keys.properties` |
| `i18n/item.feature.keys.properties` | 32 | `items/feature.keys.properties` |
| `i18n/item.featureCategory.keys.properties` | 15 | `items/featureCategory.keys.properties` |
| `i18n/item.fields.zh.properties` | 25 | `providers/item.fields.zh.properties` |
| `i18n/item.manufacturer.keys.properties` | 25 | `items/manufacturer.keys.properties` |
| `i18n/item.tag.en.properties` | 6 | `items/tag.en.properties` |
| `i18n/item.tag.exclude.properties` | 1 | `[items/tag.keys.json 的 exclude]` |
| `i18n/item.tag.zh.properties` | 6 | `items/tag.zh.properties` |
| `i18n/item.waterId.properties` | 6 | `[移至 config/data/waterId.properties]` |
| `i18n/location.keys.properties` | 3 | `script/location.keys.properties` |
| `i18n/machine.fields.zh.properties` | 28 | `providers/machine.fields.zh.properties` |
| `i18n/module_attribute.members.zh.properties` | 3 | `types/module_attribute.members.zh.properties` |
| `i18n/module.effect.keys.properties` | 10 | `enums/module.effect.keys.properties` |
| `i18n/module.fields.keys.properties` | 1 | `providers/module.fields.keys.properties` |
| `i18n/module.fields.zh.properties` | 9 | `providers/module.fields.zh.properties` |
| `i18n/pane.keys.properties` | 3 | `script/pane.keys.properties` |
| `i18n/part.fields.keys.properties` | 41 | `providers/part.fields.keys.properties` |
| `i18n/plant.fields.keys.properties` | 3 | `providers/plant.fields.keys.properties` |
| `i18n/plant.fields.zh.properties` | 14 | `providers/plant.fields.zh.properties` |
| `i18n/plant.trait.keys.properties` | 23 | `enums/plant.trait.keys.properties` |
| `i18n/power.fields.zh.properties` | 4 | `providers/power.fields.zh.properties` |
| `i18n/recipe.fields.zh.properties` | 7 | `providers/recipe.fields.zh.properties` |
| `i18n/turbo.fields.zh.properties` | 3 | `providers/turbo.fields.zh.properties` |
| `i18n/usage.fields.zh.properties` | 9 | `providers/usage.fields.zh.properties` |
| `i18n/wine.fields.keys.properties` | 1 | `providers/wine.fields.keys.properties` |
| `i18n/wine.fields.zh.properties` | 12 | `providers/wine.fields.zh.properties` |
| `i18n/world.fields.zh.properties` | 3 | `providers/world.fields.zh.properties` |

共 59 个 i18n 文件和 1 个 alias 文件。另有 [index.json](../mod/config/index.json) 引用 21 个 providers 和 3 个 types 文件。它们定义字段、值域引用和复合成员，不随语言拆分。`scenes.json` 管场景和可用根，不是译名表。

## 2. 域及 ID 来源

下表左列保留旧域名。迁移时另建 `items/name.keys.json` 和 `items/type.keys.json`，分别承接物品名称和类型的游戏表导入。标签导入与排除写入同一份 `items/tag.keys.json`。菜单及编译诊断分别归入 `ui/menu`、`messages/compile`。

主入口为 [ScriptTranslations](../src/Storehand.Game/Scripts/ScriptTranslations.cs)。以每次加载或检查为缓存边界，按脚本声明的语言依次构建 LocaleNames。未声明时使用游戏语言并报告警告。`pt-BR` 映射 `ptBR`，其余取第一个语言段并转小写。游戏表返回的 Locale 不匹配时弃用。

| 当前域 | 构建方式及使用位置 | 迁移注意 |
|---|---|---|
| `field/{Kind}`、`field/{Kind}/{ProviderId}` | 遍历注册字段，读取各 Provider 的 fields 资源，另存按作用域、限定符、译名查找的候选列表 | 一个资源可参与多个查找范围。保留裸名和限定名的候选集合 |
| `eventField` | 单独取 event.fields 的 location | 合并到 providers/event/fields，保留事件上下文限制 |
| `animal/species`、`fish/species`、`item/manufacturer` | 直接以 keys 文件左列定义 ID | 只增 zh 文件当前不会新增 ID。迁移时独立导出 ID 清单 |
| `animal/status`、`animal/sex`、`gunmod/slot`、`module/effect`、`fish/stage` | DomainCatalogs 在代码中列出 ID，fish/stage 由 FishProvider 引用 | 保留业务 ID，鱼类也复用 animal/sex |
| `plant/trait` | PlantTraitRegistry.All 运行时提供 | 缺译也应可用内部 ID |
| `gene/members`、`gun_attribute/members`、`module_attribute/members` | JsonProviderFactory 注册复合类型成员 | KeyCatalog 参与路径和成员判断 |
| `item` | Item 表的 item_*_name 提取中段，按键序遍历 | 支持直接覆盖。物品选择与排序还要保留自定义名称 |
| `item/type` | Mechanic 表 type_ 前缀，去前缀转大写，跳过 ALL_TYPE、ALL_TYPE_EXCEPT_CONTRABAND | 支持 item.type 覆盖，仓库未提供该文件 |
| `item/tag` | 先读显式标签，再导入上述类型的原生文本，排除 CONTRABAND | 同 ID 首次注册有效。导入的是原始表值，不能直接复制覆盖后的类型译文 |
| `featureCategory` | item.featureCategory，作为特征键 | 迁到 items/featureCategory，和 item/feature 区分 |
| `condition/{category}` | item.condition 按首个点拆分类别和 ID，共 17 类 | 迁到 items/condition/{category}，类别内保留 ID 大小写 |
| `waterId` | 以文件右列为 ID，左列为可反查文本 | 仅 CATEGORY_WATER_PURITY 用不变文化的 customValue 查找，未命中取原 identifier。改为直接业务映射 |
| `item/feature` | 依键序加载。bargainBuyingDiscount、bargainBuyingMarkup 与对应 bargainDiscount、bargainMarkup 同译时清空前者标签 | 两个 ID 都保留，分别配置按语言同译时抑制 |
| `item/contrabandLevel`、`location`、`pane` | 各自读取资源，location 引用 ClientName 和 UI，pane 的 power 为 - | pane 翻译与玩家命名分页的路径查找分开 |
| `alias/root`、`alias/event` | 按命名空间只加反向索引 | 合并到 script/root、script/event，旧别名不自动升格为显示名 |

[FieldRegistry](../src/Storehand.Game/Providers/FieldRegistry.cs) 只为 item、item/type、item/tag、item/feature 和 item/contrabandLevel 开内置值域例外。其余值域须先注册。名称可解析不等于可以用作任意字段值。旧版 DomainCatalogs 已移除。现行实现参见[自动注册](../src/Storehand.Game/Scripts/CatalogResources.cs) 和 [注册顺序](../src/Storehand.Game/Providers/FieldRegistryFactory.cs)。

## 3. 特殊处理与迁移风险

目标规则见[设计文档第 5 节](I18N_DESIGN.md#5-catalog-绑定与读取规范)。迁移时同步检查 JSON 和 C# 声明。Provider 字段域默认取 `providers/{ProviderId}/fields`，复合成员域默认取 `types/{TypeId}/members`。现有 ValueCatalog 和 Map 键域需按第 1 节目标路径更新逻辑引用，例如 `animal/sex` 改为 `enums/animal/sex`，`item` 改为 `items/name`。成员值域是新增能力，需同时扩展成员定义和绑定结果。下文仍记录迁移前行为。

### 输入、输出和冲突

- [TranslationIndex](../src/Storehand.Core/Lang/TranslationIndex.cs) 以首个等号分割，忽略空行和 #、! 注释，空键、空值、重复键告警并跳过。直接译文覆盖 keys。无表名默认 Mechanic，单独的 - 表示无标签。字段未找到配置时还可读 LabelTable/LabelKey，Translate=false 最终清空译名。BuiltinProviders 中 id、uid、depth、tag、feature 等有此限制。
- [ScriptLanguage](../src/Storehand.Core/Lang/ScriptLanguage.cs) 先跨语言检查 ID，再按声明顺序反查，未命中返回原文。Display 只读首语言，缺译回 ID。普通反查重名按注册顺序保留首项并告警。字段另有 FieldNames 多候选表，不能用单值反查代替。
- [ScriptBinder](../src/Storehand.Game/Scripts/ScriptBinder.cs) 先找原始字段，再找译名。比较取 ValueCatalog，in 优先 KeyCatalog，成员逐段解析后清除上层值域。复合默认成员、投影、item/type 限制及数值转换属绑定语义。
- [BlockCompiler](../src/Storehand.Game/Exec/BlockCompiler.cs) 仅本地化字符串排序键。普通物品名称按 identifier 翻译，自定义名称保留。数值继续由原比较器处理。[ItemInsertion](../src/Storehand.Game/Menu/ItemInsertion.cs) 部分值做反向验证，字段还检查限定名唯一性，特征类别和条件有直接 Display 调用，需一并审计。
- [ItemQuery](../src/Storehand.Game/Exec/ItemQuery.cs) 条件投影可返回规范 ID、原 ID、各语言标签及游戏显示文本。非条件特征还读游戏动态显示值。别名只参与输入匹配，不能扩大投影返回集。

### 三条容易混淆的名称通路

1. [RootRegistry](../src/Storehand.Game/Select/RootRegistry.cs) 总读基础 aliases，再读游戏 Locale（连字符改下划线）的语言文件和 extra。经 AliasConfig.Load 进入 RootNames、EventTable 的全局域，带保留名、有效性等检查。
2. ScriptTranslations 仅 zh 读基础文件，再按脚本语言代码读 `aliases.{code}.properties` 和 `aliases.{code}.extra.properties`。直接 ParseEntries 后 AddAlias，未经过上面的全局校验。旧格式按首个点分命名空间，逗号分别名。仓库只附基础文件，迁移要检查用户额外文件。两个入口的语言范围及校验都可能不同。

   上述 extra 文件仅属于旧版输入。迁移后每个域每种语言只写一份 `{lang}.alias.properties`，游戏表引用别名写入 `keys.alias.properties`。正式译文使用 `{lang}.properties` 和 `keys.properties`，批量规则保留 `keys.json`。发现资源或别名冲突时报错并终止加载。
3. [Selector](../src/Storehand.Game/Select/Selector.cs) 有脚本语言时优先保护自定义名，普通名称查 item，脚本包含当前语言时还可匹配游戏显示名。无语言时另走 [AliasIndex](../src/Storehand.Game/Select/AliasIndex.cs)，遍历存活物品按 UID 建英文名多值索引。不能直接替换成单 ID 的 root/event 别名查询。

### UI 与诊断

- [MessageCatalog](../src/Storehand.Core/Lang/MessageCatalog.cs) 内嵌英中模板，支持外部语言注册、英文及诊断自身文本回退。迁移须核对格式参数和无 Unity 的 Core 场景。
- [MenuText](../src/Storehand.Game/Menu/MenuText.cs) 缓存游戏语言是否中文，其余走英文。ScriptMenuWindow 仍有插入、导出、状态等内联双语文本，ItemInsertion 有语言自称和提示。迁移范围含这些入口，不能只抽取 MenuText。
- 本表按域及调用点盘点，未逐条提取 UI 字符串或列出运行时游戏资源。落地前对所有面向玩家的字面量、格式占位符及第三方注册做提取差异检查。开发日志、玩家输入和原生动态数据分开处理。
