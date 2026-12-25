# Storehand 翻译资源化与统一 Catalog 设计

2026-12-25 · 实施中，验收进度见 [TESTING](TESTING.md) · 对应 [ROADMAP-03](TODO.md) 第二项。迁移依据见[现状盘点](I18N_INVENTORY.md)，当前脚本规则仍以 [FIELDS_AND_I18N](FIELDS_AND_I18N.md) 为准。

## 1. 决策与验收边界

一个 Catalog 表示一个名称空间。资源描述可显示的正式名称、可输入的别名、游戏表引用和导入规则。每种语言建立独立索引。字段名、枚举、复合成员、物品、根、事件、分页、UI 和诊断沿用同一文件规范。

验收标准是维护者能只改资源完成以下任务：新增语言、给任一已有 ID 指定直接译文或游戏 Key、覆盖某一语言、添加多个别名、调整表导入和同译例外。无需改 C#、重新编译或将游戏文件权限扩大到任意目录。

- 业务层仍定义什么字段能执行、有效事件与保留词、运行时对象 ID、匹配范围和比较类型。添加译名不能创建新事件或绕过脚本语法。
- 代码只实现通用资源操作及业务上下文适配。移出具体游戏表名、Key、翻译文本、指定 ID 的同译例外和翻译开关。Provider 保留稳定的域引用。玩家自定义名、游戏实时计算值和开发日志不作为静态译文。
- 保留 Core 与 Unity 隔离。复用 TranslationIndex 和 ScriptLanguage 的合适部分，扩展候选与来源记录。无需另设一套并行的 AliasResolver。脚本文法、存档和 Provider 字段路径不变。

## 2. 资源契约

### Catalog 身份与分类

注册名为 `<ModId>/<CatalogPath>`。只有 ModId 具有固定结构语义。加载器从资源所属 MOD 注入 ModId，目录不重复它。CatalogPath 由一个或多个非空段组成。按用途组织第二层是项目约定，特殊资源可例外。加载器不依赖分类推断行为。

| 分类 | 典型资源文件 | 完整注册名 |
|---|---|---|
| providers | `providers/animal.fields.zh.properties` | `storehand/providers/animal/fields` |
| types | `types/gene.members.zh.properties` | `storehand/types/gene/members` |
| enums | `enums/animal.sex.keys.properties` | `storehand/enums/animal/sex` |
| items | `items/name.keys.json` | `storehand/items/name` |
| script | `script/root.zh.alias.properties` | `storehand/script/root` |
| ui | `ui/menu.zh.properties` | `storehand/ui/menu` |
| messages | `messages/compile.zh.properties` | `storehand/messages/compile` |

Provider、类型和导入规则都使用逻辑路径。`enums/animal/sex` 相对声明方 ModId 解析，跨 MOD 写 `/othermod/enums/animal/sex`。前导斜杠仅用于引用，注册名不带前导斜杠。禁止借用其他 MOD 的命名空间注册。迁移时同步更新域引用，脚本中的字段和物品 ID 不变。

### 从物理路径确定资源身份

文件相对 `mod/config/i18n/`。目录用 `/`，文件名前缀用 `.`，两者都分隔逻辑层级。建议按分类建目录，文件多时再拆子目录。根清单 `index.json` 单独处理。其余文件先识别下表中的完整后缀，再将剩余前缀按点拆分并拼到目录段之后。

Catalog 文件只有以下五种。四种 properties 共用 `来源[.alias].properties` 结构。来源位置只能填语言码或 `keys`，两者互斥。`alias` 是可选的功能段，只影响输入。`keys.json` 独立声明批量规则。

| 资源后缀 | 来源 | 用途 |
|---|---|---|
| `{lang}.properties` | 指定语言的直接文本 | 正式译文 |
| `keys.properties` | 游戏表引用 | 正式译文 |
| `{lang}.alias.properties` | 指定语言的直接文本 | 输入别名 |
| `keys.alias.properties` | 游戏表引用 | 输入别名 |
| `keys.json` | 通用规则 | 批量映射、导入、ID 范围、显示模式及例外 |

从右向左去掉扩展名、可选的 alias 段和一个来源段，剩余文件名前缀才参与域名解析。JSON 只识别完整的 keys.json 后缀。语言码由清单声明，keys 和 alias 为保留字。禁止叠加来源段，例如 `animal.sex.zh.keys.properties` 必须报错。域名末段如与语言码或保留字重合，使用独立目录，如 `enums/zh/keys.properties`。目录名不含点，禁止绝对路径、空段、反斜杠、路径穿越、空域、未知后缀及仅大小写不同的域。

以下文件**三选一**，都注册为 `storehand/enums/animal/sex` 的中文正式译文。

- `enums/animal/sex/zh.properties`
- `enums/animal/sex.zh.properties`
- `enums/animal.sex.zh.properties`

### 冲突必须报错

唯一键为 **（完整 Catalog ID，来源〔规范语言码或 `keys`〕，功能〔正式译文、别名或批量规则〕）**。打包时扫描全部资源，运行时逐项校验清单。规范化后同一键出现两次即报错，即使内容相同、条目互补或清单重复列出同一文件。禁止按顺序覆盖、合并或静默跳过。打包时发现冲突则打包失败。运行时发现冲突则报错并终止本次加载，不启用部分结果，不回退到旧配置。

示例诊断：`重复翻译资源 [storehand/enums/animal/sex, zh, 正式译文] enums/animal/sex/zh.properties 与 enums/animal.sex.zh.properties`。多处冲突列出全部来源。不同语言、不同 MOD 或不同种类可共存，包括同域的 keys.json 和 keys.properties、正式译文和别名。此检查先于第 4 节的译名重名处理。

建议的最小根清单示例（仅示意部分域）：

```json
{
  "version": 1,
  "languages": ["zh", "en", "ptBR"],
  "localeMap": {"pt-BR": "ptBR", "zh-CN": "zh"},
  "displayFallback": ["en"],
  "files": [
    "enums/animal.sex.keys.properties",
    "enums/animal.sex.zh.properties",
    "enums/animal.sex.zh.alias.properties",
    "script/root.zh.alias.properties"
  ]
}
```

清单记录实际相对文件路径。新增或移动文件需重新生成或更新清单，未列入的文件运行时不可见。运行时通过 ModFileExists 和 ReadModFileText 按清单读取，避免依赖文件遍历。普通域默认双向，ID 由业务注册提供。纯资源域默认取正式资源左列并集，别名不能创建 ID。需要独立白名单时可在 `keys.json` 中声明 `ids`。`enums/` 下的域与清单 `enumDomains` 额外指定的域自动注册。动态域在 `keys.json` 指定 `idsFrom`，例如植物特性使用 `plantTraits`。未声明独立白名单的静态枚举只从 `keys.properties` 左列注册 ID，按序数排序。无译名时写 `ID=-` 保留成员，直接译文不得新增成员。动态源的 ID 在构建各语言索引前合并，缺译不删 ID。

### 示例：新增一种性别译法

`enums/animal.sex.keys.properties`

```properties
MALE=Mechanic:husbandry_sex_male
FEMALE=Mechanic:husbandry_sex_female
```

`enums/animal.sex.zh.properties`

```properties
MALE=雄性
```

`enums/animal.sex.zh.alias.properties`

```properties
MALE=公,雄
FEMALE=母,雌
```

中文显示 MALE 使用“雄性”，FEMALE 查游戏表。输入“公”解析为 MALE。删去中文直接译文即可恢复原生显示。覆盖后的旧译文不自动变为别名，需要兼容时显式追加。

`keys.alias.properties` 每个值都是 `Table:Key`。例如在 `script/root.keys.alias.properties` 中写 `inv=UI:inventory_title,UI:bag_title`（示意键）。按各语言分别查表，将查到的文本与对应语言直接别名合并，只参与反查。缺失的引用报告后跳过，不把键名作为别名。同 ID 同文本去重，不同 ID 争用同一别名时报错。

`script/root.zh.alias.properties` 可只写 `inv=随身,仓库,物品栏`。迁移时不擅自把第一个别名当作显示名。以后若设置 `script/root.zh.properties` 的 `inv=随身`，移除同 ID 的重复别名即可。

### 文本格式

UTF-8，接受 BOM。忽略空行和以 # 或 ! 开头的行。按首个等号拆分，去除两端空白，键区分大小写，禁止空键、空值和同文件重复键。直接译文中的冒号、等号、逗号均按普通文本处理。两种别名文件都用半角逗号分隔多个值。支持 `\n`、`\\` 和别名内的 `\,`，未知转义报文件和行号。keys 以首个冒号分表名和键，旧无表名前缀迁移时补 Mechanic。单独的 `-` 仅在 `keys.properties` 中表示显式停止向下查找，显示 ID。模板使用现有 .NET 格式串，校验参数编号与转义花括号。

## 3. 通用来源和特殊规则

`items/name.keys.json` 示例：

```json
{
  "sources": [
    {"type":"gameTable","table":"Item","prefix":"item_","suffix":"_name"}
  ]
}
```

`items/type.keys.json` 示例：

```json
{
  "sources": [
    {"type":"gameTable","table":"Mechanic","prefix":"type_",
     "transform":"upperInvariant","exclude":["ALL_TYPE","ALL_TYPE_EXCEPT_CONTRABAND"]}
  ]
}
```

`items/tag.keys.json` 示例：

```json
{
  "sources": [
    {"type":"catalog","domain":"items/type","view":"source","exclude":["CONTRABAND"]}
  ]
}
```

- gameTable 取匹配前后缀的中段为 ID，跳过空 ID，先转换再排除。按原键序稳定处理。当前需求用前后缀即可，不开放脚本执行。
- catalog 导入默认 `view: "display"` 取同语言有效正式译文，缺译不导入内部 ID 作为标签。`source` 取原始导入层，保留标签现有行为。两者均不继承别名。按依赖拓扑构建，未知域、自引用及循环报告完整路径。
- 多个来源按数组顺序取首个有效值。显式配置优先。资源定义的 `suppressWhenEqual` 可写成 `{"bargainBuyingDiscount":"bargainDiscount","bargainBuyingMarkup":"bargainMarkup"}`，在同语言正式名称确定后同时计算，仅抑制左侧相同的非空标签，保留内部 ID。特殊规则不写入加载器。
- 将原 `Translate=false` 的字段迁成无译名条目，移除代码开关。原 LabelTable/LabelKey 转入 keys。需要保持不可替换的语法词由语法层校验。条件按类别拆域，水质映射独立于语言。迁移对应表见[文件清单](I18N_INVENTORY.md)。

## 4. 解析、显示与冲突

### 输出

同语言按直接译文、游戏表 Key、导入来源的顺序查找。游戏表必须与请求 Locale 相符，缺表、缺键或空译文记录一次并继续。显式停止标记优先于后续来源。正式译文与别名分开保存。

| 调用 | 行为 |
|---|---|
| 普通脚本显示 | 只取脚本首语言，缺译回 ID |
| 排序 | 字符串按首语言显示值，沿用原比较器和并列顺序。玩家自定义名原样保留，数值不转文本 |
| 脚本生成 | 使用目标上下文反查候选译文，唯一且指回原对象才输出。字段先尝试 Provider 限定，再退到内部 ID，并按现有文法引用。仍有歧义时阻止生成 |
| UI、诊断 | `mode: "displayOnly"`，按游戏或调用方语言及根清单 displayFallback 查找，最终显示消息键并记录缺失。无反查、无别名 |

### 输入

1. 在有效业务范围检查内部 ID 和保留名，匹配后立即返回。玩家自定义名称走原有精确匹配。
2. 按脚本语言顺序查询正式译文。所有语言均未命中才按同样顺序查别名。例：首语言别名与次语言正式译文相同时，正式译文优先。这是拟议规则，迁移检查须列出旧结果不同的文本。
3. 普通标量同语言重名记录所有候选，兼容期保留旧注册顺序首选并告警，生成器禁止把重名当唯一。字段继续按接收者、Provider 和原顺序绑定，保留跨 Provider 候选。选择器允许多对象的路径仍返回多对象。
4. 同 ID 重复别名去重。别名遮蔽其他 ID、保留名或同语言正式译文时，或不同 ID 争用同一别名时，报告冲突来源并终止加载。未知 ID、非法事件标识符、不可访问根一律拒绝。未命中交回现有绑定器诊断，普通文本保留原文。

ValueCatalog 负责比较值，KeyCatalog 负责成员段，in 优先成员域再取值域。字段别名加入 FieldNames 的限定和未限定候选表。条件投影若接受别名，在输入侧规范化精确匹配值，不把别名加入输出集合或改变模式匹配。保留原有分页层级、事件时机和字段类型限制。

## 5. Catalog 绑定与读取规范

业务定义声明域，翻译上下文决定语言和查找顺序。以下为目标接口，JSON 示例展示迁移后的定义。现有配置解析器尚未支持全部属性。

### 5.1 声明与默认值

| 声明位置 | C# 属性 / JSON 键 | 未指定时 | 查找用 ID |
|---|---|---|---|
| Provider | `FieldCatalog` / `fieldCatalog` | `providers/{ProviderId}/fields` | 字段 Key |
| 复合类型 | `KeyCatalog` / `keyCatalog` | `types/{TypeId}/members` | 成员 Key |
| Map 或集合类型 | `KeyCatalog` / `keyCatalog` | 无，直接使用业务键 | 映射键或集合成员 ID |
| 字段、复合成员 | `ValueCatalog` / `valueCatalog` | 无，使用原始值 | 该字段或成员返回的业务 ID |

约定绑定只在属性省略时生效，显式引用优先。C# 和 JSON 使用相同规则。普通标量没有成员域。第一阶段不引入 `fieldLabelId`，同一字段的其他输入名称通过别名提供。Provider 读取原始业务值，不依据当前语言改写值。

以动物 Provider 的定义片段为例：

```json
{
  "id": "animal",
  "supports": ["ANIMAL_ITEM_TAG"],
  "fields": {
    "sex": {"kind": "string", "tag": "ANIMAL_SEXE_TAG", "valueCatalog": "enums/animal/sex"},
    "age": {"kind": "int", "tag": "ANIMAL_AGE_TAG"}
  }
}
```

字段名 sex 和 age 由 `storehand/providers/animal/fields` 解释。性别值 MALE 由 `storehand/enums/animal/sex` 解释，鱼类可引用同一个域。年龄仍是整数。若声明 `fieldCatalog`，则替换整个 Provider 的默认字段域。

### 5.2 路径逐段绑定

1. 在当前接收者范围内优先查原始字段名。若未命中，逐个查询适用 Provider 的 FieldCatalog，保留 Provider 身份。显式限定名只查指定 Provider。裸名沿用第 4 节的多候选规则。
2. 每进入一个成员，使用当前类型的 KeyCatalog 解析成员名。绑定后将当前值域替换为该成员的 ValueCatalog。未声明则清空，不能继承父字段的值域。隐式进入默认成员也执行这一步。
3. 普通比较和排序使用最终值域。`in` 对集合成员的匹配优先用容器 KeyCatalog，无键域时才用该容器的 ValueCatalog。两者均无时保留原始值。类型检查、数值转换和操作符合法性仍由绑定器负责。
4. 扩展成员定义和绑定结果，使其携带可选的值域引用。能在编译期确定的译名和别名先转为 ID，执行期不重复反查常量。

例如假设复合类型 `animal_info` 有成员 `sex`，声明 `valueCatalog` 为 `enums/animal/sex`。解析 `动物信息.性别=雄性` 时，“动物信息”查所属 Provider 的字段域，“性别”查 `types/animal_info/members`，“雄性”查成员值域。若删除该成员的值域声明，右侧保持原文。

### 5.3 模块所有权与读取入口

固定域由所属模块集中声明一次并绑定，调用点只传业务 ID 或待解析文本。下表路径均相对 storehand。动态域只允许所属模块用合法的业务 ID 选择，禁止直接将脚本输入拼接为域名。

| 消费方 | 声明的域或引用 | 读取方式 |
|---|---|---|
| 根、事件、内置分页、地点 | `script/root`、`script/event`、`script/pane`、`script/location` | 脚本上下文 Resolve，随后校验业务范围 |
| 事件字段 | `providers/event/fields` | 先解析字段名，location 的值再查地点域 |
| 字段、复合成员、比较值 | FieldCatalog、KeyCatalog、ValueCatalog | 字段查 ResolveAll，成员及标量按第 5.2 节解析 |
| 物品选择 | `items/name` | ResolveAll 获取候选 ID，保留自定义名称的精确匹配 |
| 类型、标签、制造商、违禁等级 | `items/type`、`items/tag`、`items/manufacturer`、`items/contrabandLevel` | 对应业务定义引用键域或值域，按用途反查或显示 |
| 特征与特征分类 | `items/feature`、`items/featureCategory` | 分开绑定特征值和分类键，禁止互相代替 |
| 条件投影 | `items/condition/{category}` | 按有效分类取域，Labels 枚举正式译文 |
| 排序、脚本生成 | 复用绑定结果，不自行选域 | 排序用 Display，生成用目标脚本上下文验证可逆性 |
| 菜单、编辑器、选择器 | `ui/menu`、`ui/editor`、`ui/selector` | 游戏语言上下文 Bind 后使用 Display 或 Format |
| 编译及运行诊断 | `messages/compile`、`messages/runtime` | 保留消息 ID 与参数，展示时按游戏语言 Format |

例如 tag_map 的键域为 `items/tag`，feature_map 为 `items/featureCategory`，植物特性映射为 `enums/plant/trait`。注册时可枚举的动态域预先绑定成分类 ID 到 CatalogRef 的映射。只能在运行时确定的分类，由模块在首次使用时校验并绑定。

### 5.4 上下文和查询契约

CatalogRegistry 保存完整域标识，TranslationIndex 为单域单语言建立索引。由 ScriptLanguage 演进出的 TranslationContext 持有有序语言列表。脚本解析、执行及排序用脚本语言，生成用目标脚本语言，界面和诊断用游戏语言。`Bind(CatalogRef)` 返回固定域的查询入口，引用本身不缓存某种语言的译文。

| 操作 | 返回约定 |
|---|---|
| `Display(id)` | 按第 4 节取正式译文或回退值 |
| `Resolve(text)` | 按输入优先级得到 ID，未命中返回原文 |
| `TryResolve(text, out id)` | 已知内部 ID 也算命中，避免用返回值是否变化判断成功 |
| `ResolveAll(text)` | 在命中的最高优先级和语言内返回全部去重候选，未命中返回空集合 |
| `Labels(id)` | 按语言顺序枚举可用正式译文，不追加别名 |
| `Format(id, args)` | 取得模板并按已校验的参数格式化 |
| `DisplayForScript(id)` | 用 ResolveAll 验证正式译文唯一指回原 ID，否则返回内部 ID。生成器再处理字段限定、引用和上下文歧义 |

### 5.5 注册顺序与失败条件

先收集域声明和业务 ID，再注册 Provider 与类型、填充默认域、按声明方 ModId 规范化路径、校验引用，最后生成持有 CatalogRef 的绑定结果。静态域只解析一次。运行时不重复推导静态路径或查找物理文件。

| 情况 | 结果 |
|---|---|
| 可选属性省略，且没有约定域或约定域无资源 | 使用原始 ID，不要求创建空文件 |
| 显式引用不存在、跨 MOD 目标缺失、路径为空或用途与类型不兼容 | 报错并终止加载，指出声明方、属性和目标域 |
| 必需动态域缺失 | 注册时可确定则加载报错，否则首次绑定时报错，终止该次绑定 |
| 声明为可选的动态域缺失，或已注册域中有效 ID 缺译 | 使用原始 ID |
| 资源重复或别名冲突 | 按第 2、4 节报错并终止加载 |

## 6. 运行时与兼容

- Core 定义资源模型、索引、冲突诊断和参数校验。Game 提供资源读取、指定 Locale 的表查询及动态 ID 枚举。先收集域和业务 ID，再校验 Provider 引用，最后绑定字段，避免注册时反向依赖翻译加载。
- 脚本、菜单及全局根事件查询共享本次加载的索引，分别传入语言序列。UI 切换语言时更新界面。禁止在排序比较或逐物品匹配时读资源。
- 结构错误、循环、非法路径、重复键和资源冲突均报错并终止加载。单个缺译按回退处理。报告含域、语言、ID、来源文件与行号或游戏表键。
- UI 迁移覆盖 MenuText、内联按钮、状态和语言自称。MessageCatalog 保留外部注册接口及调用方提供的诊断回退文本。Core 独立运行时从同一份资源打包默认英文模板，避免依赖 Unity 或在代码里再写一套译文。读取失败至少输出消息键和参数。
- 旧基础 aliases 只迁到 zh。全局入口过去无条件读它，兼容期为该入口单独配置追加 zh 别名回退，不能扩展所有脚本的语言范围。旧别名按语言和域整理到唯一的 `{lang}.alias.properties`。迁移中发现冲突时报错停止，不覆盖用户内容。无脚本语言的英文物品名匹配保留 UID 多值语义，复用资源的英文物品名。

## 7. 实施顺序和验证

| 阶段 | 交付及退出条件 |
|---|---|
| 1. 基线 | 导出每域 ID、各语言显示、反查候选、冲突和排序结果。单独记录脚本入口、全局入口、无语言选择器 |
| 2. 加载器 | 用内存表测试清单、文本解析、导入、冲突、缓存与错误终止。Core 测试不依赖游戏 |
| 3. 转换 | 按盘点表生成新目录和迁移报告，旧文件只读。检查 60 个输入逐一归属、未引用键、单语言独有 ID 和用户别名。转换重复运行结果一致 |
| 4. 并行核对 | 新旧索引分别运行同一批脚本，比较绑定目标、物品集合、排序和生成脚本回读。差异逐项确认后切换，避免同一域双读混合 |
| 5. 完成 | 迁移 UI 与诊断，验证安装包资源和 Core 独立场景。更新现行文档及 TODO，移除旧入口 |

最低回归集：

- 分别测试默认字段域、显式覆盖、跨 MOD 共享、缺少默认资源、显式引用缺失、必需及可选动态域。验证成员值域替换、无值域清空和隐式默认成员与显式路径一致。
- 在脚本语言与界面语言不同的场景下，验证排序、脚本生成、UI 和诊断各用正确上下文。验证已知 ID 的 TryResolve 成功、同译多候选及别名不进入 Labels。

- 三种等价路径单独加载结果一致，任意两种共存时必须报错并列出两条路径。交换清单顺序、同内容和不同内容均不得绕过检查。跨 MOD 同名域、四种 properties 和 keys.json 可共存。校验两种别名来源合并、跨 ID 冲突报错以及非法后缀拒绝加载。
- 中文直接译文覆盖内置键、删除后恢复、游戏表 Key 缺失、显式停止、pt-BR、跨语言 ID 优先及别名冲突。
- 字段裸名与限定名、复合成员、in、同名物品、自定义名称、字符串和数值排序、生成后重新绑定。
- 类型排除、标签原表导入、两组议价同译、17 类条件、水质映射、分页名、根保留名和事件非法标识符。
- 中文与非中文全局入口、旧用户别名迁移、脚本语言与游戏语言不一致、切换语言、损坏清单、模板参数、游戏表缺失。
- 仅修改资源完成同一 ID 的直接翻译、内置 Key 和追加别名三次变更。每次重载后检查显示、反查和脚本生成，程序集哈希保持不变。
