# JSON 物品 Provider 设计草案

本页是提案，尚无加载器。现有行为见[字段与本地化](FIELDS_AND_I18N.md)，字段来源见[逐字段表](ITEM_FIELD_I18N.md)。沿用归档方案中“用数据定义一组字段”的思路，按现有 ProviderId、FieldDefinition、TagState 和翻译索引重做。

## 1. 脚本只保留两种入口

| 写法 | 用途 | 语义 |
|---|---|---|
| `tag.ANIMAL_AGE_TAG.valueInt` | 已有原始访问 | 由 ItemQuery 选择标签槽，不要求注册动物字段 |
| `animal:age`、`animal:年龄` | 拟议领域字段 | 校验动物标记，按指定槽读 Int，可排序，可绑定译名 |
| `fish:age`、`wine:age` | 同名不同含义 | 分别读鱼龄、陈化期，写成限定名后与注册顺序无关 |
| `fish:weight` | 原生计算 | 与普通字段相同的语法，内部调用 AquacultureHelper.GetWeightGrams |

不引入 `tag:xxx`。点号选择已有字段的成员，冒号指定 ProviderId。保留现有 `item:tag` 集合和 `tag.X` 多值语义。保留 tag、type、feature、event 作为特殊入口名称，禁止配置将它们注册成 ProviderId。JSON 的 tag 读取器是实现细节，不向脚本注册通用 tag 命名空间。

### 重名在编译时处理

逐字段表目前有 19 组英文重名，含 age、health、state、purity、caliber 等。现行 FieldRegistry 对裸名采用先注册者。建议改为以下规则，属于语言行为变更。

1. 有限定名仅查指定 Provider，原始键优先，再按脚本语言顺序查译名。没有限定名则在当前作用域收集候选。相同限定键去重，唯一时可省略前缀。
2. 裸英文名对应多个 Provider，或同优先级的译名命中多个限定键，报 `compile.ambiguous_field`，列出候选。例如 `age` 提示 animal:age、fish:age、wine:age。若只有一种语言标签匹配某个 Provider，即便其英文名重复也绑定到该限定键。相同 Provider 内译名冲突则提示英文限定键。
3. 保持 World 独立，非世界先查 Item，只有零候选才查 Inventory。歧义不是零候选。条件、排序、菜单插入使用同一个解析结果。生成脚本优先写限定名。已绑定的字段读取失败不尝试其他 Provider。
4. 注册表保留限定键索引，另存裸键到候选列表。ScriptTranslations 必须保留译名到限定键的全部候选，不能先经只返回一个 ID 的 Resolve 折叠。ScriptBinder.Condition 同时写入 ProviderId 和原始字段名，Sort 写入完整限定键。迁移时为已有冲突裸名加前缀，不能让脚本静默改义。

## 2. 同一命名空间可注册多个 Provider

一个 ProviderId 是一个脚本命名空间。一个 JSON 对象或一个 C# 实例各自实现一组字段，有自己的 Supports。一个命名空间可以由多组共同提供。脚本不需要知道实现来源。

首版在 `mod/config/providers/index.json` 放文件名列表，例如 `["fish", "animal"]`，由 ModHelper.ReadModFileText 读取本 MOD 的 `config/providers/<文件名>.json`。每个文件是一个数组，文件名只用于发现与诊断。以下是 `fish.json` 的最小示例。

```json
[
  {
    "id": "fish",
    "supports": ["FISH_ITEM_TAG", "FISH_ROE_TAG", "FISH_FRY_TAG"],
    "fields": {
      "age":    { "kind": "int", "tag": "FISH_AGE_TAG" },
      "health": { "kind": "float", "tag": "FISH_HEALTH_TAG" },
      "species": { "kind": "string", "tag": "FISH_SPECIES_TAG" }
    }
  },
  {
    "id": "fish",
    "supports": ["FISH_ROE_TAG"],
    "fields": {
      "fertilized": { "kind": "enabled", "tag": "FISH_FERTILIZED_TAG" }
    }
  }
]
```

另注册 C# 的 FishComputedProvider，ProviderId 同为 fish，Fields 只声明 stage、weight 等计算字段。由它调用 AquacultureHelper.GetStage 和 GetWeightGrams。JSON 中不声明这些字段，也没有函数名、公式、条件表达式、反射路径或读其他字段的能力。

### JSON 最小契约

| 项目 | 规则 |
|---|---|
| id | 必填，映射到 ProviderId。首版 JSON 作用域固定为 Item |
| supports | 可省略，表示所有非空 Item。指定时为非空标签键数组，命中任意一个启用标签即可。拒绝 null、空数组、空键和重复键 |
| fields | 非空对象，属性名对应 FieldDefinition.Key。每组只声明自己提供的字段 |
| kind | 必填，指定读取类型。由它唯一确定值槽与脚本类型，禁止根据标签后缀或运行时值猜测 |
| tags | 仅 set 使用，固定字符串标签键数组，详见[集合字段盘点](#set-fields) |
| tag | 标量必填，仅写完整原生键。保留大小写和键内的点，不解析成员路径，不附加 valueXXX |
| amount、total | 仅 percent 使用，分别指定分子与分母的数值来源 |
| sortable | 省略或 null 时继承结果 Kind 的排序能力。false 禁用，true 要求类型实现 CompareSame，否则注册失败。详见[条件比较与排序](ITEM_MAP_DESIGN.md#条件比较与排序) |
| translate | 可选，默认 true |
| valueCatalog | 可选，引用已注册的 providerId/catalogId。目录由现有注册接口提供，首版不在字段 JSON 里定义词表 |
| labelTable、labelKey | 可选，须成对出现，translate=false 时不允许。常规译名继续放 properties |

### 显式 kind

JSON 的 kind 描述如何从游戏读取，FieldDefinition.Kind 描述脚本拿到的值。两者有意区分。字段表里的 tag.KEY.valueXXX 用于核查实现，配置只写 KEY。

| JSON kind | 原生值槽 | 结果 Kind（类型简称） |
|---|---|---|
| int | valueInt | Int |
| long | valueLong | Long |
| float | valueFloat | Float |
| double | valueDouble | Float，内部用 double 承载 |
| string | valueString | String |
| bool | valueBool | Bool |
| enabled | valueEnabled | Bool |
| set | tags 中每个标签的 valueString | Set，字符串集合 |
| percent | amount 和 total 分别取值 | Percent（拟新增，取代 Part） |

例如 converter:on 使用 bool，fish:fertilized 使用 enabled，chem:purity 使用 double。只写 Bool 或 Float 两种脚本类型无法确定这四种来源。槽位由声明固定，读取到零不尝试其他槽。

通过 supports 且有有效状态字典后，enabled 返回目标标记是否启用，缺少标记为 false。其他标量缺标签或标签禁用时读取失败，保留已启用槽中的 0、false 和空串。省略 supports 的 enabled 适用于所有有状态的物品，只适合 pinned 等通用标志。不能用被测状态本身作唯一适用标志，否则永远读不到 false。

### PercentValue 作为双用途数值

保留脚本命名空间 part 和现有百分数字面量语法。将 Core 的 PartValue 泛化为 PercentValue，结果 Kind 注册为 percent。原生液体成分仍由 PartFieldProvider 用 C# 生成。其他领域可由 JSON 从两个标签构造同一种值。

```json
[
  {
    "id": "power",
    "supports": ["power_source_item"],
    "fields": {
      "energy": {
        "kind": "percent",
        "amount": { "kind": "int", "tag": "power_source_item_energy" },
        "total":  { "kind": "int", "tag": "power_source_item_max_energy" }
      },
      "max_energy": { "kind": "int", "tag": "power_source_item_max_energy" }
    }
  },
  {
    "id": "animal",
    "supports": ["ANIMAL_ITEM_TAG"],
    "fields": {
      "health": {
        "kind": "percent",
        "amount": { "kind": "float", "tag": "ANIMAL_HEALTH_TAG" },
        "total":  { "kind": "float", "tag": "ANIMAL_MAX_HEALTH_TAG" }
      }
    }
  }
]
```

两个来源都只允许 kind 与 tag，kind 限 int、long、float、double。允许两者类型不同，禁止递归 percent、表达式、常量分母、字段引用或方法名。加载时拒绝缺少 kind、未知 kind、标量混用 amount/total、percent 带顶层 tag 或 valueCatalog。配置只描述数据来源，计算规则由 Core 固定。

| 内部成员 | 类型 | 语义 |
|---|---|---|
| Amount | 整数 long 或浮点 double | 原始量，绝对值比较和默认排序使用它 |
| Total | 整数 long 或浮点 double | 同单位的总量或上限，独立保留其数值类型 |
| HasPercentage | Bool | 两个数值有效且 Total > 0，结果有限 |
| Percentage | double | Amount × 100.0 / Total，不截断，不限制在 0–100，未定义时不得直接比较 |

- 当前 PartValue 只存两个 long。拟用无装箱数值结构保存整数或浮点及类型标志。禁止把动物健康值截成整数，禁止把长整数的绝对值统一转为 double。整数对整数走 long 比较，仅比例和涉及浮点的比较使用 double。
- 普通数字取 Amount，显式百分数字面量取 Percentage。例：40/80 同时满足 `power:energy = 40`、`power:energy = 50%`，不满足 `power:energy = 50`。沿用现行词法，带引号的 "50%" 是字符串。原有体积字面量仍按当前单位换算，不为新领域增加单位语法。
- 适用条件失败、任一必需来源缺失或禁用、数值非有限时，JSON 字段读取失败。Total 为零或负数时保留 Amount，所有百分比直接比较均为假，包括 !=。成分由原生读取器保留“容器无此成分视为 0”的例外。
- 排序沿用成分规则，先比 Amount，同量再比有无有效比例及比例，完全相同保持原顺序，读取失败始终排后。例如 60/120 的绝对量大于 50/50。此设计不提供独立按百分比排序，不能把 max by energy 理解为最高充电率。
- 只存百分数的标量继续用 int 或 double，例如模组效率加成和化学纯度。它们没有第二个独立的总量。成分浓度分母是当前液体总量，容器装满率分母是容量，不能互换。

### 库存配对核查

以下为第 122 天样本，计数按启用分子标签筛选。每组分母均存在。候选能配对不代表语义已经验证。分母仍可作为单独字段使用。

| 拟议字段 | 分母字段 | 样本数 | 建议 |
|---|---|---:|---|
| power:energy | max_energy | 113 | 18 个上限为 0，必须区分 0 与 0% |
| machine:progress | target | 12 | 合并原 progress_pct |
| machine:cage_health | cage_max_health | 4 | 当前与最大耐久 |
| usage:uses | max_uses | 7 | 剩余次数与上限 |
| fish:carcass_kcal | carcass_max_kcal | 12 | 剩余肉量占比 |
| animal:health | max_health | 57 | 5 个当前值超过上限，保留超过 100% 的结果 |
| animal:hunger | max_hunger | 57 | 饥饿原值占比，不反转为饱食度 |
| animal:pregnancy_progress | gestation_period | 17 | 仅 9 只怀孕，建议按 ANIMAL_PREGNANT_TAG 单独分组 |
| animal:mating_count | max_mating_count | 47 | 分子 int，分母 float，计数标签缺失不猜作零 |
| plant:growth_progress | required_progress | 4 | 先核对阶段工作量与全周期进度的含义，暂保留标量 |

### 代码改造与回归范围

1. Core 修改 FieldValue、FieldDefinition 及数值转换，保持 Percent 可排序。ValueKind.Percent 是字面量，与字段类型分开。现有百分数字面量无需修改词法或解析器。
2. Game 修改 PartFieldProvider、CondEvaluator.Compare、BlockExecutor 的排序分支。现有比较代码将非 Float 都按整数处理，必须先把 Percent 的普通数字比较分派到 Amount 的真实数值类型。不得在热路径拆箱或分配中间对象。
3. 回归现有 1981/2000 = 99.05%、空容器、稳定排序。新增 40/80、0/0、0/80、110/100、非整数健康值、整数和浮点混合、超过 2^53 的相邻整数、缺失分母和无效嵌套配置。同步修改 Core.Tests、LocalizationTests 与现行语言文档后才可宣告实现。

<a id="set-fields"></a>

### Set 字段盘点与实现选择

> [Map 与 Kind 重构提案](ITEM_MAP_DESIGN.md) 讨论 tag、feature 与其他字段如何共用 Get、Has、Compare。以下保留原 Set 方案作为盘点基线。重构后 recipe:ingredients 替代 ingredient_ids，plant:traits 在键集合之外提供等级查询。

Core 已有 FieldKind.Set、FieldValue.Set 和 IReadOnlyCollection<string>。ScriptBinder.Condition 已校验集合成员，CondEvaluator.EvalMembership 已实现成员运算。这里新增的是字段来源。现有 item:tag、item:type、item:feature 不计入下列新增量。

**先区分来源和查询结果。** 固定槽、按计数编号、遍历目录说明怎么读。Set、按键查值、保留顺序的明细说明读出来要做什么。同一字段可以同时符合两种描述。例如配方按计数读取，保留明细后再提取 ID 集合。以下按字段去重，6 个已规划加 4 个候选共 10 个，不含已有 item:tag、item:type、item:feature。

| 原始结构 | 字段 | 脚本需要的结果 |
|---|---|---|
| 固定字符串槽（1） | module:effects | 取非空值组成 Set，同时保留两个槽位 |
| 固定状态键（4） | gunmod:slot、animal:statuses、fish:statuses、chem:injector_issues | 取命中的键组成 Set。异常还须检查鉴定可见性。独立状态不需要额外存一张 Bool 映射 |
| 编号字符串（2） | document:permit_tags、recipe:required_machines | 取值组成 Set。机器要求还要并入无编号主键 |
| 编号材料明细（1） | recipe:ingredient_ids | 保存配对明细，成员检查只取有效 ID 的 Set |
| 已注册键及数值（2） | plant:traits、item:parts | 取正值键组成 Set，特性等级与成分量分别保留 |

**实现取舍**：若只支持 JSON 固定字符串槽，覆盖 1/6 个规划字段。若还支持白名单启用键，覆盖 2/6，加上动物和鱼类状态可达 4/10。这个估算不含需要鉴定的注射器异常。首版建议保留简单的固定槽方案，其余按原生方法和专用读取器实现。已有 FieldKind.Set 足够支持成员查询，无需为来源不同的集合增加新运算符。

| 字段 | 取值方式 | 第 122 天样本 | 建议 |
|---|---|---|---|
| module:effects | 两个固定标签的 valueString | 344 件模组中，空 145、单效果 179、双效果 20。8 种不同 ID | JSON 固定槽，保留 effect1、effect2 |
| document:permit_tags | PERMIT_ITEM_TAG1 起，长度 PERMIT_ITEM_COUNT | 3 份许可证各有 2 类，均为 FIREARM 和 AMMUNITION | C# 编号读取，起点 1。无编号键是适用标志 |
| recipe:ingredient_ids | REQUIRED_ITEM_ID_0 起，长度 REQUIRED_ITEM_TYPE_COUNT_TAG | 17 张芯片中，8 张用 1 种材料，9 张用 2 种 | C# 编号读取，起点 0。保留 ID 和数量的按位访问 |
| recipe:required_machines | PROGRESS_ITEM_REQUIRED_MACHINE_TAG 加同名 _0 起的编号键，数量取 _COUNT | 17 张芯片中，13 张无要求、3 张单要求、1 张双要求 | C# 调用 MachineProgressHelper.GetRequiredMachineTags，只有独立键时也有效 |
| plant:traits | 已注册且等级为正的特性 ID | 94 个有特性的实例，每个 2–10 项 | C# 调用 PlantGeneticsHelper.GetTraits，保留每项等级 |
| gunmod:slot | 启用槽位键的白名单，取键本身 | 3 件配件均只命中 1 个槽，见弹匣及下挂 | C# 白名单。暂未观察到多槽，保留原 Set 方案 |

#### 原生读取细节与容易丢失的信息

- **许可证**。PermitHelper.InitPermitItem 按 1 至 PERMIT_ITEM_COUNT 写入类别字符串。无编号 PERMIT_ITEM_TAG 是物品标志，不能当作第一个类别。
- **机器要求**。MachineProgressHelper.GetRequiredMachineTags 先加入启用的无编号主键，再遍历 0 至 COUNT−1，跳过未启用的编号键。COUNT 仅指附加项。实测一张芯片主键为 Metal Printing Module、COUNT=1、_0 为 CNC Module，结果是两项。另有三张只有主键。
- **材料**。MachineProgressHelper.GetAdditionalRequiredItems 返回有序的 (string ID, int 数量) 列表。未启用 PROGRESS_ITEM_USE_ADDITIONAL_ITEMS 时返回空列表。按 REQUIRED_ITEM_TYPE_COUNT_TAG 遍历零基下标，忽略空 ID 或非正数量。原生写入和读取均未强制 ID 唯一。17 张芯片共 26 行，样本同配方内未见重复 ID。IsRequiredItemCountedInUses 还按 ID 检查 REQUIRED_ITEM_IN_USES_n，当前样本未出现该标记。保留明细时应保留原下标，不能用过滤后的列表位置代替。
- **按键查数量**。ingredient_ids 是有效 ID 集合，ingredient_counts 尚未定义。若以后开放按 ID 查值，先规定重复 ID 与计量单位的处理。建议以明细为准，只有同单位时才允许求和。两个独立 Set 无法表达配对，尤其是两种材料都只需要 1 件时。重构后由 recipe:ingredients 提供键集合与按键读取，下标字段保留用于核对明细。
- **植物**。PlantGeneticsHelper.GetTraits 遍历游戏特性目录，取 GetTraitRank > 0 的 (特性, 等级)。本档 94 件物品有 451 条正等级记录。可按 ID 查等级，也可只查键。只扫描前缀会误收未注册或零级标签。
- **成分**。建议从 part 已注册键中选择 Amount > 0 的成员。快照中 12,702 个启用的 CURRENT_PART_ 标签里有 11,864 个值为 0。只检查启用位会把不存在的成分也算进去。按键查值继续走 part，能够同时比较绝对量和占比。

#### 最小 JSON 方案

下面是 module.json 的字段子集。module/effect 值目录应事先注册，固定作用域为 Item。字段短名 effects=模组效果，游戏提示键 mech_module_effect_header 的原文带冒号。中文效果值对应表见[字段表](ITEM_FIELD_I18N.md)。

```json
[
  {
    "id": "module",
    "supports": ["MODULE_TAG"],
    "fields": {
      "effect1": { "kind": "string", "tag": "MODULE_EFFECT1_TAG", "valueCatalog": "module/effect" },
      "effect2": { "kind": "string", "tag": "MODULE_EFFECT2_TAG", "valueCatalog": "module/effect" },
      "effects": {
        "kind": "set",
        "tags": ["MODULE_EFFECT1_TAG", "MODULE_EFFECT2_TAG"],
        "valueCatalog": "module/effect"
      },
      "additional_effect": { "kind": "string", "tag": "ADDITIONAL_EFFECT_STRING" }
    }
  }
]
```

- tags 必须是非空、无重复的原生键数组，禁止空键、通配符、成员表达式及嵌套来源。每个键固定取 valueString。set 不接受 tag、amount、total 或 sortable=true。配置直接读原生标签，不引用其他字段。
- 先判断 supports 和有效状态字典。适用时忽略缺失、禁用或空白的可选槽，用序数比较去重，保留原始 ID。集合不提供位次、计数或排序。两个槽都空时成功返回空集。非模组或状态不可用则读取失败，所有成员检查均返回假。
- ADDITIONAL_EFFECT_STRING 是说明文本，21 件模组有该字段。它的内容可能是整句或多行文本。effects 仅表示可编程槽位中的 ID，空集不意味着没有其他功能。不要把说明文本并入值目录。
- 现有五种运算均可复用。给定非空查询列表，空集合的 not has 和 has none 为真，has、has any、has all 为假。不要把 not has 写成外层 not 来判断字段是否适用。

```sql
where module:effects has 优质
where module:effects not has 退化
where module:effects has any (优质, 接收器)
where module:effects has all (顶部挂载, 优质)
where module:effects has none (退化, 过载)
where module:effect1 = 优质
```

以上中文示例需加载中文目录。样本中优质在第一槽出现 24 次、第二槽 4 次，集合查询应命中 28 件。测试还要覆盖两槽互换、重复 ID、只有第二槽、空集和无关物品。后两种槽位异常需用构造样本补测。

#### 另有 4 个可选集合

| 候选 | 成员与证据 | 是否值得新增 |
|---|---|---|
| animal:statuses（动物状态） | 已启用的怀孕、患病、死亡标记。57 只中 42 只无上述标记、12 只单标记、3 只双标记 | 有批量排除价值。可与 gunmod:slot 共用启用键白名单，保留原布尔字段 |
| fish:statuses（鱼类状态） | 单鱼的死亡、翻肚。52 条中 12 条同时命中，40 条均无 | 暂缓。当前两个标志完全重合，受精仅在卵组生效 |
| chem:injector_issues（注射器异常） | 样本 2 件分别有 ISSUE_INDICATOR 和 ISSUE_SERIAL，程序集还含瓶体、颜色、标签问题 | 只允许玩家已发现的异常。需要 C# 核实可见性，不能直接枚举隐藏标签 |
| item:parts（所含成分） | 收集正用量的 CURRENT_PART_ 后缀。303 个实例至少有一个启用且为正的成分标签 | 可优先考虑。C# 复用 part 的成分目录和适用条件，保留 part:水 等数值查询，避免把零含量算成存在 |

动物等位基因是数值，当前 Set 只含字符串。配偶与自身的组合、等级和重复次数都会影响含义，保留独立数值字段。基础值与当前值、当前量与上限也不宜转成集合。

## 3. supports 能覆盖哪些情况

复核第 122 天的 1,694 个实例，按启用标签统计。现有四个内置 Provider 的 Supports 依据上下文判定，不能统一改成标签数组。对新增的单标签字段，首版保留“任一标签命中”和“无限制”两种即可。多个字段适用范围不同就拆组。下表是样本支持的拆分建议，不能证明所有存档或将来的物品都只需或关系。

| 命名空间 | 分组依据 | 样本与注意事项 |
|---|---|---|
| module、animal、dna、berry | 各自用 MODULE_TAG、ANIMAL_ITEM_TAG、DNA_DISK_TAG、BERRY_TAG | 分别覆盖 344、57、20、40 件。模组包含节点 |
| power、battery、turbo、converter | power_source_item、HYPERTECH_BATTERY_TAG、两种 TURBO_BOOST 标记、CURRENT_CONVERTER_TAG | 通用电源与专属能力可以同时命中 |
| fish | 共用组三种标签取或。卵用 FISH_ROE_TAG，群组用卵或苗，单鱼用 FISH_ITEM_TAG | 共用组 58 个实例。性别只在单鱼样本出现。受精状态只属于卵 |
| wine | 酒瓶组 WINE_CONTAINER_TAG，酵母组 WINE_YEAST_TAG，效力组同时列两者 | WINE_YEAST_POWER_INT 实测 11 件酵母类物品和 1 个酒瓶。效力只声明一次，缺槽不补零 |
| gun、gunmod、ammo | ADV_GUN_TAG、WEAPON_MOD_TAG、AMMUNITION 各一组 | 27 件带口径的物品包含枪和弹药。不要用口径标签单独识别枪 |
| machine | 通用状态与笼子、投料器、屠宰机、DNA 编辑器各按能力拆组 | 机器相关字段样本无统一公共标签。专机采用 CAGE_TAG、FEED_DISPENSER_TAG、AUTO_BUTCHER_TAG、DNA_MANIPULATOR_TAG 等 |
| plant、recipe | 种子、生长、产物按字段拆组。打印配方用 PRINTER_CHIP_TAG | PROGRESS_ITEM_TARGET_TAG 覆盖 94 件，其中仅 17 件为打印芯片。不能据此认定都是打印配方 |
| usage、document | 次数、耐久、冷却各自拆组。许可证与书分组 | 93 件有耐久的物品均无 USE_COUNT_ITEM_TAG。许可证用 PERMIT_ITEM_TAG，书用 BOOK_TAG |
| chem、food | 化学制品与注射器分开。热量可用无条件数值读取 | 受精卵有热量但无 FOOD。按生活用品类型计算营养等分值交给 C# |
| item | 省略 supports，按具体字段是否属于全体物品决定是否再拆组 | 通用标记与既有 ItemFieldProvider 共享命名空间 |
| ingot | 鉴定和可见性由 C# 处理 | 本次没有锭样本，不根据矿石推断适用条件 |

除固定的 Percent 组合和固定字符串标签 Set 外，其他计算、动态集合、鉴定可见性、需要同时满足多个条件或检查具体值的字段交给同名 C# Provider。首版无需为这些情况扩充 JSON。新增组不能通过重复声明同一字段来模拟分支。

### fish:fertilized 的判定

| 实例 | 鱼卵组 Supports | TryGet 结果 |
|---|---|---|
| 1 组受精卵 | true | 成功，Bool true |
| 3 组未受精卵 | true | 成功，Bool false |
| 52 条单鱼、2 组鱼苗及其他物品 | false | 失败，无字段值 |

以上是对样本按拟议规则推演的结果。要选未受精卵用 `fish:fertilized = false`。不要用 `not fish:fertilized` 代替，因为读取失败的谓词取反后也可能成立。

## 4. 注册、派发和翻译

1. 修改 IFieldProvider.Supports 的注释约束。当前只允许依赖静态身份。新契约允许只读当前实例的有效标签，禁止副作用，不能按 identifier 缓存 Supports 结果。每次取值都要看当前状态，使用 `.modifiedState ?? .state`，状态字典不可用时配置字段读取失败。
2. FieldRegistry 将 ProviderId 全局唯一检查改成命名空间登记。同名组必须使用相同规范拼写和 Scope。不同组允许有相同 ProviderId，完整键 `(Scope, ProviderId, FieldKey)` 必须唯一。即使支持条件互斥也拒绝同字段重复声明。先完整校验后登记，冲突诊断列出两个来源及数组下标或 C# 类型。
3. 保留完整键到唯一实例的派发表。查 fish:fertilized 只调用卵组，查 fish:age 只调用共用组。无需依次尝试同名实例，也不按支持条件回退。Providers 列表保留所有实例，裸名索引按完整字段键去重，不能按实例数判断歧义。
4. ScriptTranslations 以命名空间合并字段索引，按 ProviderId 复用同一套字段资源。共用 `fish.fields.zh.properties`，例如 age=年龄、fertilized=已受精、weight=体重。内置目录或自定义目录先注册一次，按完整目录名引用。按结果 Kind 校验排序与值目录能力。
5. ProviderRuntime 在 ModHelper 可用后构建候选注册表。先注册目录与 C# 实例，再注册 JSON 实例。已有 item 可以由 JSON 追加字段，无需改写原 ItemFieldProvider。禁止替换已注册字段。首版随启动加载，脚本重载不更换注册表。
6. 拒绝路径越界、非法标识符、未知属性、重复 JSON 属性、未知 kind、目录不存在及字段定义冲突。错误指出文件、组下标和字段。配置包失败不发布半成品，保留基础 C# 注册表并报告错误。Core 保持纯定义与诊断，Game 负责读取配置及游戏状态。

## 5. 首轮验收

- 对调三个 fish 实例的注册顺序。各限定键必须命中同一实现，fish 内多个实例不能造成伪歧义。加入 animal 后，裸 age 在条件和排序中都需诊断。原始 tag.X.valueInt、feature.X.identifier 和 part:水 保持原样。
- 逐项验证上方受精判定。验证同一 identifier 的不同实例、标签启用状态改变、缺标签、禁用、零值、空串、valueBool=false 与 valueEnabled=true 同时存在。
- 尝试用 JSON 重复注册 C# 的 fish:weight，必须拒绝且无部分注册。检查同命名空间多组翻译、排序和菜单插入。更新 SelfTest 中 F11 的先注册者规则和 F13 的固定实例数量假设。
- 验证错误定位、失败回退及玩家版无额外权限读取。以上是待实现用例，当前仅核对设计示例和库存样本。
