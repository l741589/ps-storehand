# JSON 物品 Provider 配置与实现

加载器见 [JsonProviderFactory.cs](../src/Storehand.Game/Providers/JsonProviderFactory.cs)。现有行为见[字段与本地化](FIELDS_AND_I18N.md)，字段来源见[逐字段表](ITEM_FIELD_I18N.md)。沿用归档方案中“用数据定义一组字段”的思路，按现有 ProviderId、FieldDefinition、TagState 和翻译索引重做。

## 1. 脚本只保留两种入口

| 写法 | 用途 | 语义 |
|---|---|---|
| `tag.ANIMAL_AGE_TAG.valueInt` | 已有原始访问 | 由 ItemQuery 选择标签槽，不要求注册动物字段 |
| `animal:age`、`animal:年龄` | 领域字段 | 校验动物标记，按指定槽读 Int，可排序，可绑定译名 |
| `fish:age`、`wine:age` | 同名不同含义 | 分别读鱼龄、陈化期，写成限定名后与注册顺序无关 |
| `fish:weight` | 原生计算 | 与普通字段相同的语法，内部调用 AquacultureHelper.GetWeightGrams |

不引入 `tag:xxx`。点号选择已有字段的成员，冒号指定 ProviderId。保留现有 `item:tag` 集合和 `tag.X` 多值语义。保留 tag、type、feature、event 作为特殊入口名称，禁止配置将它们注册成 ProviderId。JSON 的 tag 读取器是实现细节，不向脚本注册通用 tag 命名空间。

### 裸名按当前实例选择

**当前实现**　世界条件只查 World，普通选择条件汇总 Item、Inventory、World 的候选。跨命名空间同名保留候选，同一命名空间内的译名歧义仍报 `compile.ambiguous_field`。

1. 限定名只查指定命名空间。裸名沿用现有接收者范围、原始键和译名查找规则，按完整字段键去重。没有候选仍报未知字段，唯一候选沿用直接绑定。多个 Provider 同名本身不构成编译错误。
2. 编译时为各候选分别绑定接收者、Supports、读取器、路径及值目录，按注册顺序保存。执行时跳过接收者不存在或 Supports 为假的候选，选择第一个适用者。都不适用时按缺失处理。选定后即使字段缺失、值为 false 或比较不成立，也不再尝试下一个。
3. 例如先注册 animal 再注册 fish，`age >= 2` 对普通鱼读取 fish:age，对老鼠读取 animal:age。两组均适用时读取 animal:age。显式写 `fish:age` 始终只读鱼龄。注册顺序必须可复现，JSON 按 index 文件列表和组数组顺序登记。
4. 条件与排序采用相同选择规则，菜单优先插入限定名。各候选分别绑定路径和运算，固定成员必须对所有候选有效。排序要求全部可排序，同型使用 CompareSame，异型须均可转为数值并按原量比较。保留现有未知字段和非法操作校验。

实现时注意 FieldRegistry.Guard 已把不适用和读取失败都表示为 null。多候选分派需单独保留适用性判断，不能简单返回第一个非空值。

## 2. 同一命名空间可注册多个 Provider

一个 ProviderId 是一个脚本命名空间。一个 JSON 对象或一个 C# 实例各自实现一组字段，有自己的 Supports。一个命名空间可以由多组共同提供。脚本不需要知道实现来源。

[mod/config/index.json](../mod/config/index.json) 分别列出类型和 Provider 文件名，省略目录和扩展名。例如：

```json
{
  "types": ["animal", "gun"],
  "providers": ["fish", "animal", "gun"]
}
```

加载器通过 ModHelper.ReadModFileText 先读取 `config/types/<文件名>.json`，再读取 `config/providers/<文件名>.json`。不使用复合类型时可省略 `types`。两份列表各自按顺序加载，同一列表内的文件名忽略大小写判重，跨目录可以同名。文件名只用于定位和诊断。各文件均为非空数组，每条定义用 `id` 命名。类型 ID 在所有文件中必须唯一，详见[复合类型示例](FIELDS_AND_I18N.md#json-复合类型)。以下是 `providers/fish.json` 的最小示例。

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
| kind | 必填，指定读取方式与结果类型。set 还需指定 source。禁止根据标签后缀或运行时值猜测 |
| source | 仅 set 必填，取 values 或 enabled |
| tags | 仅 set 必填。values 使用标签键数组，enabled 使用成员 ID 到标签键的映射，见[集合字段盘点](#set-fields) |
| tag | 标量必填，仅写完整原生键。保留大小写和键内的点，不解析成员路径，不附加 valueXXX |
| amount、total | 仅 percent 使用，分别指定分子与分母的数值来源 |
| sortable | 省略或 null 时继承结果 Kind 的排序能力。false 禁用，true 要求类型实现 CompareSame，否则注册失败。详见[条件比较与排序](ITEM_MAP_DESIGN.md#条件比较与排序) |
| translate | 可选，默认 true |
| valueCatalog | 可选，引用已注册的 providerId/catalogId。目录由现有注册接口提供，首版不在字段 JSON 里定义词表 |
| labelTable、labelKey | 可选，须成对出现，translate=false 时不允许。常规译名继续放 properties |

### 显式 kind

配置中的 kind 指定读取方式。注册时将它映射到结果 Kind，生成 FieldDefinition.Reader。以 animal:age 为例，接收者 Kind 是 Item，ProviderId 是 animal，结果 Kind 是 int。

| JSON kind | 原生值槽 | 结果 Kind（类型简称） |
|---|---|---|
| int | valueInt | Int |
| long | valueLong | Long |
| float | valueFloat | Float |
| double | valueDouble | Float，内部用 double 承载 |
| string | valueString | String |
| bool | valueBool | Bool |
| enabled | 与 tag has 共用标签启用判断 | Bool |
| set，source=values | 固定标签的非空 valueString | Set |
| set，source=enabled | 固定映射中标签已启用的成员 ID | Set |
| percent | amount 和 total 分别取值 | Percent |
| gene_number | valueFloat，并附加当前物种的基因规则 | GeneNumber |

例如 converter:on 使用 bool，fish:fertilized 使用 enabled，chem:purity 使用 double。只写 Bool 或 Float 两种脚本类型无法确定这四种来源。槽位由声明固定，读取到零不尝试其他槽。

`gene_number` 还要声明 `args.gene`，表示查询基础值和方向所用的游戏基因 ID；`tag` 仍只指定读取标签。复合类型模板中的 `args.gene` 可从外层字段参数替换。游戏数据缺失时仍返回原始数字，等级和百分比比较不匹配。该类型的比较与配置见[基因比较与配置](GENE_COMPARISON_DESIGN.md)。

通过 supports 且有有效状态字典后，enabled 返回目标标记是否启用，缺少标记为 false。其他标量缺标签或标签禁用时读取失败，保留已启用槽中的 0、false 和空串。省略 supports 的 enabled 适用于所有有状态的物品，只适合 pinned 等通用标志。不能用被测状态本身作唯一适用标志，否则永远读不到 false。

**读取规则**　标量 enabled 与集合 source=enabled 共用标签启用判断，无需新增 Core Kind。标量缺标签或禁用时返回 false，集合则跳过对应成员。两者都先判断物品适用性和状态字典，失败时整个字段缺失。

现有 [ItemQuery](../src/Storehand.Game/Exec/ItemQuery.cs) 中，`tag has X` 检查有效状态字典里的 valueEnabled，`tag.X.valueEnabled = false` 要求记录存在且禁用。`feature has X` 查询 itemFeatures 的类别和可见性。因而 `fish:fertilized = false` 只匹配适用的未受精卵，单独写 `tag not has FISH_FERTILIZED_TAG` 还会匹配其他物品。

### PercentValue 作为双用途数值

Core 已注册 percent，原生成分由 PartFieldProvider 构造。保留 part 命名空间和百分数字面量。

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

- PercentValue 用 Number 保存 Amount 和 Total，保留整数或浮点类型。不要截断健康值或将长整数统一转为 double。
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

### Percent 接入与回归范围

1. 已实现 PercentProvider 的数值转换、百分数字面量比较和 CompareSame 排序。ValueKind.Percent 表示字面量，FieldKind.Percent 表示完整字段值。
2. 已实现 JSON 分子、分母校验与读取委托，复用 PercentProvider.Create。
3. 回归现有 1981/2000 = 99.05%、空容器、稳定排序。新增 40/80、0/0、0/80、110/100、非整数健康值、整数和浮点混合、超过 2^53 的相邻整数、缺失分母和无效嵌套配置。实测范围见 [测试记录](TESTING.md)。

<a id="set-fields"></a>

### Set 字段盘点与实现选择

> [Map 与 Kind 设计](ITEM_MAP_DESIGN.md) 规定了配方与植物的查询接口。以下一并盘点 Set 与 Map 的数据来源。

Core 已有 SetProvider 和 IMembership，Game 已实现成员绑定及求值。新增工作是提供字段来源和领域 Map。

以下列出 7 个已规划字段和 3 个后续候选，不含已有 item:tag、item:type、item:feature。数据来源决定读取方式，脚本查询需求决定返回 Set 还是领域 Map。

| 原始结构 | 字段 | 脚本需要的结果 |
|---|---|---|
| 固定字符串槽（1） | module:effects | 取非空值组成 Set，同时保留两个槽位 |
| 固定状态键（4） | gunmod:slot、animal:statuses、fish:statuses、chem:injector_issues | 取启用标签对应的成员 ID。注射器异常另需 C# 校验鉴定可见性 |
| 编号字符串（2） | document:permit_tags、recipe:required_machines | 取值组成 Set。机器要求还要并入无编号主键 |
| 编号材料明细（1） | recipe:ingredients | Map 按 ID 查 count 和 in_uses，支持成员检查 |
| 已注册键及数值（2） | plant:traits、item:parts | Map 取正值键，保留特性等级或成分量 |

**首版分工。** JSON 提供两种固定来源，均返回现有 FieldKind.Set。动态编号、原生方法、鉴定可见性和所有领域 Map 交给 C#。首版不引入 JSON Map、动态键模板或聚合表达式。

| 字段 | 取值方式 | 第 122 天样本 | 建议 |
|---|---|---|---|
| module:effects | 两个固定标签的 valueString | 344 件模组中，空 145、单效果 179、双效果 20。8 种不同 ID | JSON values，保留 effect1、effect2 |
| document:permit_tags | PERMIT_ITEM_TAG1 起，长度 PERMIT_ITEM_COUNT | 3 份许可证各有 2 类，均为 FIREARM 和 AMMUNITION | C# 编号读取，起点 1。无编号键是适用标志 |
| recipe:ingredients | REQUIRED_ITEM_ID_0 起，长度 REQUIRED_ITEM_TYPE_COUNT_TAG | 17 张芯片中，8 张用 1 种材料，9 张用 2 种 | C# 按下标配对后按 ID 查询 |
| recipe:required_machines | PROGRESS_ITEM_REQUIRED_MACHINE_TAG 加同名 _0 起的编号键，数量取 _COUNT | 17 张芯片中，13 张无要求、3 张单要求、1 张双要求 | C# 调用 MachineProgressHelper.GetRequiredMachineTags，只有独立键时也有效 |
| plant:traits | 已注册且等级为正的特性 ID | 94 个有特性的实例，每个 2–10 项 | C# 调用 PlantGeneticsHelper.GetTraits，保留每项等级 |
| gunmod:slot | 槽位白名单映射为成员 ID | 3 件配件均只命中 1 个槽，见弹匣及下挂 | JSON enabled，排除功能标签，允许多槽 |
| animal:statuses | 怀孕、患病、死亡标记 | 57 只中 42 只无上述标记、12 只单标记、3 只双标记 | JSON enabled，保留三个独立 Bool 字段 |

#### 原生读取细节与容易丢失的信息

- **许可证**。PermitHelper.InitPermitItem 按 1 至 PERMIT_ITEM_COUNT 写入类别字符串。无编号 PERMIT_ITEM_TAG 是物品标志，不能当作第一个类别。
- **机器要求**。MachineProgressHelper.GetRequiredMachineTags 先加入启用的无编号主键，再遍历 0 至 COUNT−1，跳过未启用的编号键。COUNT 仅指附加项。实测一张芯片主键为 Metal Printing Module、COUNT=1、_0 为 CNC Module，结果是两项。另有三张只有主键。
- **材料**。MachineProgressHelper.GetAdditionalRequiredItems 返回有序的 (string ID, int 数量) 列表。未启用 PROGRESS_ITEM_USE_ADDITIONAL_ITEMS 时返回空列表。按 REQUIRED_ITEM_TYPE_COUNT_TAG 遍历零基下标，忽略空 ID 或非正数量。原生写入和读取均未强制 ID 唯一。17 张芯片共 26 行，样本同配方内未见重复 ID。IsRequiredItemCountedInUses 还按 ID 检查 REQUIRED_ITEM_IN_USES_n，当前样本未出现该标记。保留明细时应保留原下标，不能用过滤后的列表位置代替。
- **按键查数量**。recipe:ingredients 保留材料 ID、数量与计量单位的对应关系。同 ID 同单位才求和，混合单位仅能确认键存在。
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
        "source": "values",
        "tags": ["MODULE_EFFECT1_TAG", "MODULE_EFFECT2_TAG"],
        "valueCatalog": "module/effect"
      },
      "additional_effect": { "kind": "string", "tag": "ADDITIONAL_EFFECT_STRING" }
    }
  }
]
```

下面是 animal.json 的状态字段子集。先注册 animal/status 值目录，成员 ID 与单独的布尔字段同名。

```json
[
  {
    "id": "animal",
    "supports": ["ANIMAL_ITEM_TAG"],
    "fields": {
      "statuses": {
        "kind": "set",
        "source": "enabled",
        "tags": {
          "dead": "ANIMAL_IS_DEAD_TAG",
          "diseased": "ANIMAL_DISEASED_TAG",
          "pregnant": "ANIMAL_PREGNANT_TAG"
        },
        "valueCatalog": "animal/status"
      }
    }
  }
]
```

- set 必须指定 source 和非空 tags。拒绝来源与结构不匹配、空键、重复键、通配符、成员表达式及嵌套来源。禁止 tag、amount、total 和 sortable=true。
- values 接受无重复的标签键数组。忽略缺失、禁用或 valueString 为空白的槽，以序数比较去重，保留原始值 ID。
- enabled 接受成员 ID 到原生标签键的映射。只收集标签启用的成员 ID，忽略 valueBool。例如 `animal:statuses has pregnant` 与 `animal:pregnant = true` 对应。可用 `animal:statuses has none (死亡, 患病)` 批量排除。
- 两者先检查 supports 和状态字典。适用但没有命中时返回空集，不适用或字典不可用时读取失败，所有直接成员检查均为假。集合不提供位次、计数或排序。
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

#### 后续候选集合与 Map

| 候选 | 成员与证据 | 是否值得新增 |
|---|---|---|
| fish:statuses（鱼类状态） | 单鱼的死亡、翻肚。52 条中 12 条同时命中，40 条均无 | 暂缓。后续可用 JSON enabled。受精仅在卵组生效 |
| chem:injector_issues（注射器异常） | 样本 2 件分别有 ISSUE_INDICATOR 和 ISSUE_SERIAL，程序集还含瓶体、颜色、标签问题 | 只允许玩家已发现的异常。需要 C# 核实可见性，不能直接枚举隐藏标签 |
| item:parts（所含成分） | 303 个实例至少有一个启用且为正的成分标签 | 暂缓。后续用 C# Map 复用 part 目录和适用条件，排除零含量，保留 part:水 |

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

固定 Percent 和两种固定来源的 Set 可用 JSON。其他计算、动态集合、领域 Map、鉴定可见性、需要同时满足多个条件或检查具体值的字段交给同名 C# Provider。新增组不能通过重复声明同一字段来模拟分支。

### fish:fertilized 的判定

| 实例 | 鱼卵组 Supports | TryGet 结果 |
|---|---|---|
| 1 组受精卵 | true | 成功，Bool true |
| 3 组未受精卵 | true | 成功，Bool false |
| 52 条单鱼、2 组鱼苗及其他物品 | false | 失败，无字段值 |

以上是对样本按拟议规则推演的结果。要选未受精卵用 `fish:fertilized = false`。不要用 `not fish:fertilized` 代替，因为读取失败的谓词取反后也可能成立。

## 4. 注册、派发和翻译

1. 已有 FieldRegistry.Register 支持相同 ProviderId、相同接收者 Kind 的多组扩展。完整键 `(接收者 Kind, ProviderId, FieldKey)` 必须唯一，即使支持条件互斥也拒绝重复。新物品组用 Register 扩展 Item，新增领域值类型才用 RegisterKind。
2. JSON 加载时生成 Provider.Supports 和各字段的读取委托。每次执行只读当前实例的 `.modifiedState ?? .state`，状态字典不可用时读取失败。禁止按 identifier 缓存适用性。ScriptBinder 绑定 BoundMember，BlockExecutor.Compiler 编译执行委托，执行时无需重新解析配置。
3. 限定键直接找到唯一读取器。fish:fertilized 只查卵组，fish:age 只查共用组。跨命名空间的裸名按第 1 节方案处理。
4. ScriptTranslations 已按 ProviderId 读取字段资源，各组共用 fish.fields.zh.properties。先用 RegisterCatalog 注册自定义值目录，再按完整目录名引用。复用现有结果 Kind、排序能力和目录校验。
5. 脚本加载和菜单使用 FieldRegistryFactory.Build()。由 FieldRegistryFactory 统一构建，先登记目录与 C# 实例，再登记 JSON 组。同一次加载的翻译、绑定、菜单和执行使用一致的定义。菜单按当前发布批次的配置文本重建临时注册表。
6. 拒绝路径越界、非法标识符、未知属性、重复 JSON 属性、未知 kind、目录不存在及字段定义冲突。错误指出文件、组下标和字段。配置包失败不发布半成品，保留基础 C# 注册表并报告错误。Core 保持纯定义与诊断，Game 负责读取配置及游戏状态。

## 5. 首轮验收

- 验证两种 Set 的配置校验、成员译名及空集与缺失的区别。覆盖效果槽互换和去重、动物多状态与独立布尔字段一致、枪械多槽及功能标签排除。
- 对调三个 fish 组的注册顺序，限定键结果不变。加入 animal 后验证裸 age 的条件和排序，覆盖单组适用、同时适用、均不适用及首个适用组字段缺失。回归 tag.X.valueInt、feature.X.identifier 和 part:水。
- 逐项验证上方受精判定。验证同一 identifier 的不同实例、标签启用状态改变、缺标签、禁用、零值、空串、valueBool=false 与 valueEnabled=true 同时存在。
- JSON 重复注册 C# 的 fish:weight 必须整包拒绝。验证多组翻译、排序和菜单插入。F11 检查注册表原始候选，Items02、Items10、Items11 检查实例分派，F13 检查关键字段。
- 验证错误定位、失败回退及玩家版无额外权限读取。实际覆盖见[测试记录](TESTING.md)。
