# 字段译名与计算规则

对应[库存规划](ITEM_PROVIDER_PLAN.md)，基础样本来自游戏 1.0.1.5，以下译名与值目录补充核对至 1.0.2.2。按 Provider 分节，字段列给出字段路径，点号后是复合类型成员，完整脚本名为 `ProviderId:字段`。中文列给出脚本短名。已接入的字段及限制见下表，现有字段以 [当前实现](FIELDS_AND_I18N.md) 为准。

- 字段名优先复用游戏译文，在 `providers/<ProviderId>.fields.keys.properties` 中引用原生键。`providers/<ProviderId>.fields.zh.properties` 用于补缺，加载时同名的直接译文优先。表格中省略表名时指 Mechanic。资源文件中须显式写表名，例如 `Mechanic:liquid_water`。原文仅去掉首尾空白。
- 本地化 key 列列出可作译名依据的词条，包括同概念的其他界面用词和提示模板，不保证该物品直接调用该键。句子、同键多义、带占位符和派生字段采用中文短名，不能把整句直接绑定为字段名。“本地”标出了建议的文件及键（# 后是键名），表示未确认独立游戏键，使用所列 Storehand 中文名，不推断游戏一定没有文本。仅内部编号等可保留英文。
- 除标明的运算外，规划字段直接读取对应标签，不从显示名反推。布尔开关读实际布尔值，存在性标签读启用位。枚举翻译见末尾。已实现字段中的新增短名亦为建议，不能据此假定当前可用。

## 已接入的值目录示例

字段名和比较值分别翻译。下表中的中文条件可用于中文脚本，内部 ID 也可直接使用。

| 中文条件 | 值目录 | 内部 ID |
|---|---|---|
| `plant:口味="难以下咽"` | `enums/plant/trait` | `unappetizing` |
| `plant:作物编号="填料草种子"` | `items/name` | `fillerweed_seed` |
| `plant:收获物编号="填料草"` | `items/name` | `fillerweed` |
| `fish:鱼种="阴沟罗非鱼"` | `enums/fish/species` | `FISH_GUTTER_TILAPIA` |
| `animal:物种="老鼠"` | `enums/animal/species` | `ANIMAL_RAT` |
| `item:制造商="共和国海军"` | `items/manufacturer` | `republic_navy` |

`machine:dna_trait` 与 `plant:traits` 的键共用 `enums/plant/trait` 目录。`recipe:output_id` 与 `recipe:ingredients` 的键共用 `items/name` 目录。按物品生成的条件见[插入物品说明](SCRIPT_MANAGER.md)。

## 表格读法

类型是 Storehand.Core 的 FieldKind。Int、Long、Float 分别由 32 位整数、64 位整数、双精度数承载。Bool 是布尔值，String 是字符串。Set 的元素是字符串，Percent 保存原量和总量，Map 泛指按键查询的领域类型。下方各表紧接着列出集合成员、特殊值域和复合结构。枚举样本只说明实测范围。

读取列是实现路径和伪代码。点开头表示当前 GameItem，tag.KEY 表示从 .modifiedState ?? .state 查到的 TagState，feature 表示 .itemFeatures 中的单个 ItemFeature。valueEnabled 对应原生 IsTag 判定，valueBool 是独立的布尔值槽。先判断物品适用性，再读值，不能由数值为零推断字段不存在。尖括号是动态部分，不能逐字写入脚本。

**现有 Percent 结构** 见[JSON 配置与数值规则](JSON_PROVIDER_DESIGN.md)。Amount 和 Total 各自保留整数或浮点，HasPercentage 表示比例有效，Percentage 为 100 × Amount / Total。普通数字比较 Amount，百分数字面量比较 Percentage。分母非正时仅保留绝对量。规划字段与已有 part 均用 Percent 表示该组合。JSON 标量的 kind 显式指定，与来源列中 valueInt、valueFloat、valueDouble、valueBool、valueEnabled 等分别对应 int、float、double、bool、enabled。tag 只填原始键。

[集合读取分工](JSON_PROVIDER_DESIGN.md#set-fields)已实现。JSON Set 的 values 收集固定槽的字符串值，enabled 收集启用标签映射的成员 ID。标量 enabled 返回 Bool，两者均按 tag has 判定启用。适用且状态字典有效时，缺失或禁用标记对应 false 或跳过该成员。不适用或字典不可用时字段缺失。动态编号、原生方法、鉴定过滤和领域 Map 使用 C#。


## 物品专属字段

### module

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `tier` | Int | 模组等级 | 本地 `providers/module.fields.zh.properties#tier` | — | `tag.MODULE_TIER_INT.valueInt` |
| `module_type` | String | 模组类型 | 本地 `providers/module.fields.zh.properties#module_type` | — | `tag.MODULE_TYPE.valueString` |
| `efficiency` | Int | 效率 | `mech_module_stat_efficiency` | 效率 | `tag.BONUS_PERCENTAGE_EFFICIENCY_INT.valueInt` |
| `efficiency.temp` | Int | 效率.临时加成 | `mech_module_stat_efficiency` | 效率 | `tag.TEMP_PERCENTAGE_EFFICIENCY_INT.valueInt` |
| `efficiency.learning_max` | Int | 效率.学习上限 | `mech_module_stat_efficiency` | 效率 | `tag.LEARNING_ALGO_MAX_EFFICIENCY_INT.valueInt` |
| `performance` | Int | 性能 | `mech_module_stat_performance` | 性能 | `tag.BONUS_PERCENTAGE_PERFORMANCE_INT.valueInt` |
| `performance.temp` | Int | 性能.临时加成 | `mech_module_stat_performance` | 性能 | `tag.TEMP_PERCENTAGE_PERFORMANCE_INT.valueInt` |
| `performance.learning_max` | Int | 性能.学习上限 | `mech_module_stat_performance` | 性能 | `tag.LEARNING_ALGO_MAX_PERFORMANCE_INT.valueInt` |
| `quality` | Int | 质量 | `mech_module_stat_quality` | 质量 | `tag.BONUS_PERCENTAGE_QUALITY_INT.valueInt` |
| `quality.temp` | Int | 质量.临时加成 | `mech_module_stat_quality` | 质量 | `tag.TEMP_PERCENTAGE_QUALITY_INT.valueInt` |
| `quality.learning_max` | Int | 质量.学习上限 | `mech_module_stat_quality` | 质量 | `tag.LEARNING_ALGO_MAX_QUALITY_INT.valueInt` |
| `effect1` | String | 特性一 | `mech_module_programmer_trait_1` | 特性1 | `tag.MODULE_EFFECT1_TAG.valueString` |
| `effect2` | String | 特性二 | `mech_module_programmer_trait_2` | 特性2 | `tag.MODULE_EFFECT2_TAG.valueString` |
| `effects` | Set | 模组效果 | `mech_module_effect_header` | 模组效果： | `tag.MODULE_EFFECT1_TAG.valueString` 与 `tag.MODULE_EFFECT2_TAG.valueString` 中启用且非空的 ID 去重 |
| `additional_effect` | String | 额外效果 | `mech_module_effect_header` | 模组效果： | `tag.ADDITIONAL_EFFECT_STRING.valueString` |
| `stuck` | Bool | 模组卡住 | `item_feature_module_stuck` | 模组卡住 | `tag.MODULE_STUCK_TAG.valueEnabled` |

**类型与来源**

effects 是字符串集合，最多两个不同 ID，无槽位、顺序或次数语义。effect1、effect2 保留原槽位。三个字段共用 module/effect 值目录，additional_effect 是独立说明文本。例：顶部挂载与优质同时存在时，集合包含 MODULE_EFFECT_TOP_MOUNT 和 MODULE_EFFECT_PREMIUM，交换槽位不会改变集合。

module_type 为 String，实测 MODULE_TYPE_ 后缀有 UNIVERSAL、HYDROPONIC、DNA_MANIPULATOR、EVAPORATOR、PRINTER、FURNACE、CHEM。effect1 与 effect2 各保存一个效果 ID。原生常量包括 NODE_EFFECT_SUPPORT 和 MODULE_EFFECT_ 加 PREMIUM、INFERIOR、RECEIVER、TOP_MOUNT、SIDE_MOUNT、OVERVOLTED、DEGRADING、LEARNING_ALGORITHM、NEGATIVE_FEEDBACK。additional_effect 另存文本。

### machine

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `state` | String | 机器状态 | 本地 `providers/machine.fields.zh.properties#state` | — | `tag.MACHINE_STATE_TAG.valueString` |
| `progress` | Percent | 进度 | `mech_machinery_progress` | 进度： | `Amount = tag.MACHINE_PROGRESS_CURRENT_TAG.valueInt，Total = tag.MACHINE_PROGRESS_TARGET_TAG.valueInt` |
| `target` | Int | 目标进度 | 本地 `providers/machine.fields.zh.properties#target` | — | `tag.MACHINE_PROGRESS_TARGET_TAG.valueInt` |
| `base_speed` | Int | 基础作业速度 | `mech_machinery_per_day_base` | （基础：{0}/天） | `tag.BASE_PROCESSING_SPEED_TAG.valueInt` |
| `current_speed` | Int | 作业速度 | `mech_machinery_progress_speed` | 作业速度： | `tag.CURRENT_PROCESSING_SPEED_TAG.valueInt` |
| `efficiency_ratio` | Int | 效率倍率 | `mech_module_stat_efficiency` | 效率 | `tag.MACHINE_EFFICIENCY_RATIO_INT.valueInt` |
| `performance_ratio` | Int | 性能倍率 | `mech_module_stat_performance` | 性能 | `tag.MACHINE_PERFORMANCE_RATIO_INT.valueInt` |
| `quality_ratio` | Int | 质量倍率 | `mech_module_stat_quality` | 质量 | `tag.MACHINE_QUALITY_RATIO_INT.valueInt` |
| `base_power` | Int | 基础耗能 | 本地 `providers/machine.fields.zh.properties#base_power` | — | `tag.MACHINERY_DRAWN_POWER_BASE.valueInt` |
| `drawn_power` | Int | 所需能量 | `mech_machinery_required_energy` | 所需能量： | `tag.machinery_drawn_power.valueInt` |
| `received_power` | Bool | 已收到供电 | 本地 `providers/machine.fields.zh.properties#received_power` | — | `tag.machinery_received_power.valueBool` |
| `locked_working` | Bool | 运行锁定 | `mech_tooltip_locked_machine` | [已锁定——机器正在运行] | `tag.LOCKED_WORKING_TAG.valueEnabled` |
| `target_temp` | Int | 目标温度 | 本地 `providers/machine.fields.zh.properties#target_temp` | — | `tag.CURRENT_TARGET_TEMP.valueInt` |
| `selected_chem_id` | String | 选定化学品 | 本地 `providers/machine.fields.zh.properties#selected_chem_id` | — | `tag.SELECTED_CHEM_ID_TAG.valueString` |
| `cage_health` | Percent | 笼子耐久度 | `husbandry_cage_durability` | 耐久度： | `Amount = tag.CAGE_HEALTH_TAG.valueInt，Total = tag.CAGE_MAX_HEALTH_TAG.valueInt` |
| `cage_max_health` | Int | 笼子最大耐久度 | `husbandry_cage_durability` | 耐久度： | `tag.CAGE_MAX_HEALTH_TAG.valueInt` |
| `cage_size` | Int | 笼子尺寸 | 本地 `providers/machine.fields.zh.properties#cage_size` | — | `tag.CAGE_SIZE_TAG.valueInt` |
| `tank_width_upgrades` | Int | 鱼缸宽度升级次数 | 本地 `providers/machine.fields.zh.properties#tank_width_upgrades` | — | `tag.RAS_WIDTH_UPGRADE_COUNT_TAG.valueInt` |
| `tank_height_upgrades` | Int | 鱼缸高度升级次数 | 本地 `providers/machine.fields.zh.properties#tank_height_upgrades` | — | `tag.RAS_HEIGHT_UPGRADE_COUNT_TAG.valueInt` |
| `stored_kcal` | Int | 热量储备 | `mech_feed_dispenser_stored` | 热量储备：{0}/{1}千卡 | `tag.STORED_KCAL_TAG.valueInt` |
| `feed_target_pct` | Int | 喂食目标 | `mech_feed_dispenser_feed_up_to` | 喂食至：饥饿度{0}% | `tag.FEED_DISPENSER_TARGET_PERCENT_INT.valueInt` |
| `auto_blend` | Bool | 自动混合 | `mech_feed_dispenser_auto_blend_on` | 自动混合：开 | `tag.FEED_DISPENSER_AUTO_BLEND_BOOL.valueBool` |
| `butcher_last_count` | Int | 上次屠宰数量 | `mech_auto_butcher_tooltip_last_run` | 上次运行：屠宰{0}只 | `tag.AUTO_BUTCHER_LAST_COUNT_INT.valueInt` |
| `butcher_last_roe` | Int | 上次收集鱼卵份数 | `mech_auto_butcher_tooltip_last_run_roe` | 上次运行：屠宰{0}只，收集鱼卵{1}份 | `tag.AUTO_BUTCHER_LAST_ROE_INT.valueInt` |
| `dna_operation` | String | 基因操作 | 本地 `providers/machine.fields.zh.properties#dna_operation` | — | `tag.DNA_OPERATION_STRING.valueString` |
| `dna_trait` | String | 目标特性 | 本地 `providers/machine.fields.zh.properties#dna_trait` | — | `tag.DNA_OPERATION_TRAIT_STRING.valueString` |
| `dna_success` | Int | 成功率 | `mech_dna_success_chance` | 成功率：{0}% | `tag.DNA_OPERATION_SUCCESS_INT.valueInt` |
| `keep_disk` | Bool | 保留数据盘 | 本地 `providers/machine.fields.zh.properties#keep_disk` | — | `tag.DNA_MANIPULATOR_KEEP_DISK_BOOL.valueBool` |

**Percent 内部结构** `progress`、`cage_health` 的 Amount 与 Total 来源见表内，valueInt 保留整数，valueFloat 保留小数。HasPercentage 为 Bool，Percentage 为双精度数。

**类型与来源**

state 为 String。程序集有 STATE_READY、STATE_WORKING、STATE_DESEQUENCING。received_power 是收到供电的布尔标志，drawn_power 才是数值。

### power

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `energy` | Percent | 能量 | `mech_power_energy_label` | -能量： | `Amount = tag.power_source_item_energy.valueInt，Total = tag.power_source_item_max_energy.valueInt` |
| `max_energy` | Int | 最大能量 | 本地 `providers/power.fields.zh.properties#max_energy` | — | `tag.power_source_item_max_energy.valueInt` |
| `bandwidth` | Int | 带宽 | 本地 `providers/power.fields.zh.properties#bandwidth` | — | `tag.power_source_item_bandwidth.valueInt` |
| `recharge` | Int | 自我充能 | `mech_power_self_recharge` | 自我充能（{0}） | `tag.power_source_item_recharge.valueInt` |

**Percent 内部结构** `energy` 的 Amount 与 Total 来源见表内，valueInt 保留整数，valueFloat 保留小数。HasPercentage 为 Bool，Percentage 为双精度数。

**类型与来源**

PowerHelper 管理 tag.power_source_item 标记的通用电源。样本中超科技能源单元和电流转换器都带这一标记，涡轮增压器没有。各字段单独判断标签，充电量上限为零时不返回百分比。

### battery

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `output` | Int | 输出功率 | 本地 `providers/battery.fields.zh.properties#output` | — | `tag.HYPERTECH_BATTERY_OUTPUT_INT.valueInt` |

**类型与来源**

HypertechBatteryHelper 管理 tag.HYPERTECH_BATTERY_TAG。output 是超科技能源单元专有输出，普通电池的储能仍由 power 提供。

### turbo

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `charge` | Int | 充能进度 | `mech_turbo_hypertech_charge` | 充能进度：{0}/{1} | `tag.CURRENT_CHARGE_TAG.valueInt` |
| `charge_rate` | Int | 充能速度 | `mech_turbo_hypertech_speed` | 充能速度：每周期{0}点（等级{1}），消耗能量电池{0}千焦 | `tag.HYPERTECH_CHARGE_RATE_TAG.valueInt` |
| `ready` | Bool | 涡轮就绪 | 本地 `providers/turbo.fields.zh.properties#ready` | — | `tag.TURBO_READY_TAG.valueEnabled` |

**类型与来源**

MachineTurboBoosterAdv 使用 tag.TURBO_BOOST_ADV 或 tag.TURBO_BOOST_HYPERTECH。charge_rate 来自超科技型号专用标签，不能用 power:recharge 代替。

### converter

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `on` | Bool | 转换器开启 | `mech_current_converter_status_on` | 状态：开启 | `tag.CURRENT_CONVERTER_ON_BOOL.valueBool` |
| `rate` | Float | 转换器效率 | `mech_current_converter_rate` | 效率：每千焦耗费{0}信用点 | `tag.CURRENT_CONVERTER_RATE_FLOAT.valueFloat` |
| `upgrades` | Int | 转换器升级次数 | 本地 `providers/converter.fields.zh.properties#upgrades` | — | `tag.CURRENT_CONVERTER_UPGRADE_COUNT_INT.valueInt` |

**类型与来源**

CurrentConverterHelper 使用 tag.CURRENT_CONVERTER_TAG。on 读开关值，rate 是每千焦花费的信用点。

### animal

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `species` | String | 物种 | 本地 `providers/animal.fields.zh.properties#species` | — | `tag.ANIMAL_SPECIES_TAG.valueString` |
| `sex` | String | 性别 | 本地 `providers/animal.fields.zh.properties#sex` | — | `tag.ANIMAL_SEXE_TAG.valueString` |
| `age` | Int | 年龄 | `mech_auto_butcher_harvest_age` | 年龄 | `tag.ANIMAL_AGE_TAG.valueInt` |
| `weight` | Float | 体重 | `mech_auto_butcher_harvest_weight` | 体重 | `tag.ANIMAL_WEIGHT_TAG.valueFloat` |
| `health` | Percent | 健康值 | `husbandry_tooltip_health` | 健康值： | `Amount = tag.ANIMAL_HEALTH_TAG.valueFloat，Total = tag.ANIMAL_MAX_HEALTH_TAG.valueFloat` |
| `max_health` | Float | 最大健康值 | `husbandry_stat_max_health` | 最大健康值 | `tag.ANIMAL_MAX_HEALTH_TAG.valueFloat` |
| `max_health.a` | Float | 最大健康值.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_MAX_HEALTH_TAG_ALLELE_A.valueFloat` |
| `max_health.partner_a` | Float | 最大健康值.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_MAX_HEALTH_TAG_PARTNER_ALLELE_A.valueFloat` |
| `max_health.b` | Float | 最大健康值.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_MAX_HEALTH_TAG_ALLELE_B.valueFloat` |
| `max_health.partner_b` | Float | 最大健康值.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_MAX_HEALTH_TAG_PARTNER_ALLELE_B.valueFloat` |
| `hunger` | Percent | 饥饿值 | `husbandry_tooltip_hunger` | 饥饿值： | `Amount = tag.ANIMAL_HUNGER_TAG.valueFloat，Total = tag.ANIMAL_MAX_HUNGER_TAG.valueFloat` |
| `max_hunger` | Float | 最大饥饿值 | 本地 `providers/animal.fields.zh.properties#max_hunger` | — | `tag.ANIMAL_MAX_HUNGER_TAG.valueFloat` |
| `dead` | Bool | 死亡 | `husbandry_status_dead` | 死亡 | `tag.ANIMAL_IS_DEAD_TAG.valueEnabled` |
| `diseased` | Bool | 患病 | `husbandry_status_diseased` | 患病 | `tag.ANIMAL_DISEASED_TAG.valueEnabled` |
| `mark` | String | 标记 | 本地 `providers/animal.fields.zh.properties#mark` | — | `tag.ANIMAL_MARK_STRING.valueString` |
| `pregnant` | Bool | 怀孕 | `husbandry_status_pregnant` | 怀孕 | `tag.ANIMAL_PREGNANT_TAG.valueEnabled` |
| `statuses` | Set | 动物状态 | 本地 `providers/animal.fields.zh.properties#statuses` | — | JSON enabled 映射 dead、diseased、pregnant 对应的三个标签。值目录 `animal/status` 使用死亡、患病、怀孕，保留各自 Bool 字段 |
| `pregnancy_progress` | Percent | 怀孕进度 | `husbandry_tooltip_pregnancy` | 怀孕期： | `限 ANIMAL_PREGNANT_TAG，Amount = tag.ANIMAL_PREGNANT_PROGRESS_TAG.valueFloat，Total = tag.ANIMAL_GESTATION_PERIOD_TAG.valueFloat` |
| `gestation_period` | Float | 怀孕期天数 | `husbandry_tooltip_pregnancy_days` | （{0}/{1}天） | `tag.ANIMAL_GESTATION_PERIOD_TAG.valueFloat` |
| `mating_count` | Percent | 交配次数 | 本地 `providers/animal.fields.zh.properties#mating_count` | — | `Amount = tag.ANIMAL_CURRENT_MATING_COUNT_TAG.valueInt，Total = tag.ANIMAL_MAX_MATING_COUNT_TAG.valueFloat` |
| `max_mating_count` | Float | 最大交配次数 | 本地 `providers/animal.fields.zh.properties#max_mating_count` | — | `tag.ANIMAL_MAX_MATING_COUNT_TAG.valueFloat` |
| `current_fertility` | Float | 当前繁殖力 | `husbandry_tooltip_fertility` | 繁殖力： | `tag.ANIMAL_CURRENT_FERTILITY_TAG.valueFloat` |
| `fertility` | Float | 基础繁殖力 | `husbandry_tooltip_fertility_mod` | {0}%（基础：{1}%） | `tag.ANIMAL_FERTILITY_TAG.valueFloat` |
| `fertility.a` | Float | 基础繁殖力.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_FERTILITY_TAG_ALLELE_A.valueFloat` |
| `fertility.partner_a` | Float | 基础繁殖力.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_FERTILITY_TAG_PARTNER_ALLELE_A.valueFloat` |
| `fertility.b` | Float | 基础繁殖力.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_FERTILITY_TAG_ALLELE_B.valueFloat` |
| `fertility.partner_b` | Float | 基础繁殖力.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_FERTILITY_TAG_PARTNER_ALLELE_B.valueFloat` |
| `growth_rate` | Float | 生长速度 | `husbandry_stat_growth_rate` | 生长速度 | `tag.ANIMAL_GROWTH_RATE_TAG.valueFloat` |
| `growth_rate.a` | Float | 生长速度.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_GROWTH_RATE_TAG_ALLELE_A.valueFloat` |
| `growth_rate.partner_a` | Float | 生长速度.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_GROWTH_RATE_TAG_PARTNER_ALLELE_A.valueFloat` |
| `growth_rate.b` | Float | 生长速度.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_GROWTH_RATE_TAG_ALLELE_B.valueFloat` |
| `growth_rate.partner_b` | Float | 生长速度.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_GROWTH_RATE_TAG_PARTNER_ALLELE_B.valueFloat` |
| `hunger_rate` | Float | 饥饿速度 | `husbandry_stat_hunger_rate` | 饥饿速度 | `tag.ANIMAL_HUNGER_RATE_TAG.valueFloat` |
| `hunger_rate.a` | Float | 饥饿速度.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_HUNGER_RATE_TAG_ALLELE_A.valueFloat` |
| `hunger_rate.partner_a` | Float | 饥饿速度.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_HUNGER_RATE_TAG_PARTNER_ALLELE_A.valueFloat` |
| `hunger_rate.b` | Float | 饥饿速度.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_HUNGER_RATE_TAG_ALLELE_B.valueFloat` |
| `hunger_rate.partner_b` | Float | 饥饿速度.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_HUNGER_RATE_TAG_PARTNER_ALLELE_B.valueFloat` |
| `immunity` | Float | 免疫力 | `husbandry_stat_immunity` | 免疫力 | `tag.ANIMAL_IMMUNITY_TAG.valueFloat` |
| `immunity.a` | Float | 免疫力.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_IMMUNITY_TAG_ALLELE_A.valueFloat` |
| `immunity.partner_a` | Float | 免疫力.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_IMMUNITY_TAG_PARTNER_ALLELE_A.valueFloat` |
| `immunity.b` | Float | 免疫力.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_IMMUNITY_TAG_ALLELE_B.valueFloat` |
| `immunity.partner_b` | Float | 免疫力.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_IMMUNITY_TAG_PARTNER_ALLELE_B.valueFloat` |
| `litter_size` | Float | 预期产仔数 | `husbandry_stat_litter_size` | 预期产仔数 | `tag.ANIMAL_LITTER_SIZE_TAG.valueFloat` |
| `litter_size.a` | Float | 预期产仔数.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_LITTER_SIZE_TAG_ALLELE_A.valueFloat` |
| `litter_size.partner_a` | Float | 预期产仔数.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_LITTER_SIZE_TAG_PARTNER_ALLELE_A.valueFloat` |
| `litter_size.b` | Float | 预期产仔数.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_LITTER_SIZE_TAG_ALLELE_B.valueFloat` |
| `litter_size.partner_b` | Float | 预期产仔数.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_LITTER_SIZE_TAG_PARTNER_ALLELE_B.valueFloat` |
| `litter_variance` | Float | 产仔数浮动 | 本地 `providers/animal.fields.zh.properties#litter_variance` | — | `tag.ANIMAL_LITTER_SIZE_VARIANCE_TAG.valueFloat` |
| `longevity` | Float | 寿命 | `husbandry_stat_longevity` | 寿命 | `tag.ANIMAL_LONGEVITY_TAG.valueFloat` |
| `longevity.a` | Float | 寿命.基因A | 本地 `gene.members.zh.properties#a` | — | `tag.ANIMAL_LONGEVITY_TAG_ALLELE_A.valueFloat` |
| `longevity.partner_a` | Float | 寿命.配偶基因A | 本地 `gene.members.zh.properties#partner_a` | — | `tag.ANIMAL_LONGEVITY_TAG_PARTNER_ALLELE_A.valueFloat` |
| `longevity.b` | Float | 寿命.基因B | 本地 `gene.members.zh.properties#b` | — | `tag.ANIMAL_LONGEVITY_TAG_ALLELE_B.valueFloat` |
| `longevity.partner_b` | Float | 寿命.配偶基因B | 本地 `gene.members.zh.properties#partner_b` | — | `tag.ANIMAL_LONGEVITY_TAG_PARTNER_ALLELE_B.valueFloat` |

**Percent 内部结构** `health`、`hunger`、`pregnancy_progress`、`mating_count` 的 Amount 与 Total 来源见表内，valueInt 保留整数，valueFloat 保留小数。HasPercentage 为 Bool，Percentage 为双精度数。

**类型与来源**

AnimalSpecies 的 speciesID 与 tag.ANIMAL_SPECIES_TAG.valueString 对应，当前样本为 ANIMAL_RAT。AnimalSpecies.Rat 是具体物种，HusbandryHelper 使用 ANIMAL_ITEM_TAG。sex 取 MALE 或 FEMALE。每个遗传性状拆为四个 Float 字段，分别对应自身 A、B 和配偶 A、B，表内均已展开。

### fish

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `species` | String | 鱼种 | 本地 `providers/fish.fields.zh.properties#species` | — | `tag.FISH_SPECIES_TAG.valueString` |
| `stage` | String | 生长阶段 | 本地 `providers/fish.fields.zh.properties#stage` | — | `AquacultureHelper.GetStage(item)，按 tag.FISH_SPECIES_TAG、tag.FISH_ROE_TAG、tag.FISH_FRY_TAG 和 tag.FISH_AGE_TAG 判定，返回枚举名` |
| `sex` | String | 性别 | 本地 `providers/fish.fields.zh.properties#sex` | — | `tag.FISH_SEX_TAG.valueString` |
| `age` | Int | 年龄 | `mech_auto_butcher_harvest_age` | 年龄 | `tag.FISH_AGE_TAG.valueInt` |
| `growth_progress` | Float | 生长进度 | 本地 `providers/fish.fields.zh.properties#growth_progress` | — | `tag.FISH_GROWTH_PROGRESS_TAG.valueFloat` |
| `group_count` | Int | 群体数量 | `aquaculture_roe_eggs`<br>`aquaculture_fry_count` | {0}枚鱼卵<br>{0}尾鱼苗，{1}天后长成幼鱼 | `tag.FISH_GROUP_COUNT_TAG.valueInt` |
| `fertilized` | Bool | 已受精 | `aquaculture_status_fertilized` | 已受精 | `仅 supports = [FISH_ROE_TAG] 时读 tag.FISH_FERTILIZED_TAG.valueEnabled` |
| `health` | Float | 健康值 | `husbandry_tooltip_health` | 健康值： | `tag.FISH_HEALTH_TAG.valueFloat` |
| `hunger` | Float | 饥饿值 | `husbandry_tooltip_hunger` | 饥饿值： | `tag.FISH_HUNGER_TAG.valueFloat` |
| `dead` | Bool | 死亡 | `husbandry_status_dead` | 死亡 | `tag.FISH_IS_DEAD_TAG.valueEnabled` |
| `belly_up` | Bool | 翻肚 | 本地 `providers/fish.fields.zh.properties#belly_up` | — | `tag.FISH_BELLY_UP_TAG.valueEnabled` |
| `meat_diet` | Float | 肉食记录 | 本地 `providers/fish.fields.zh.properties#meat_diet` | — | `tag.FISH_MEAT_DIET_TAG.valueFloat` |
| `industrial_diet` | Float | 工业饲料记录 | 本地 `providers/fish.fields.zh.properties#industrial_diet` | — | `tag.FISH_INDUSTRIAL_DIET_TAG.valueFloat` |
| `kcal_eaten` | Float | 摄入热量 | 本地 `providers/fish.fields.zh.properties#kcal_eaten` | — | `tag.FISH_KCAL_EATEN_TAG.valueFloat` |
| `kcal_grown` | Float | 生长热量 | 本地 `providers/fish.fields.zh.properties#kcal_grown` | — | `tag.FISH_KCAL_GROWN_TAG.valueFloat` |
| `kcal_industrial` | Float | 工业饲料热量 | 本地 `providers/fish.fields.zh.properties#kcal_industrial` | — | `tag.FISH_KCAL_INDUSTRIAL_TAG.valueFloat` |
| `kcal_pellet` | Float | 饲料粒热量 | 本地 `providers/fish.fields.zh.properties#kcal_pellet` | — | `tag.FISH_KCAL_PELLET_TAG.valueFloat` |
| `recent_kcal` | Float | 近期摄入热量 | 本地 `providers/fish.fields.zh.properties#recent_kcal` | — | `tag.FISH_RECENT_KCAL_TAG.valueFloat` |
| `recent_industrial` | Float | 近期工业饲料摄入 | 本地 `providers/fish.fields.zh.properties#recent_industrial` | — | `tag.FISH_RECENT_INDUSTRIAL_TAG.valueFloat` |
| `recent_meat` | Float | 近期肉类摄入 | 本地 `providers/fish.fields.zh.properties#recent_meat` | — | `tag.FISH_RECENT_MEAT_TAG.valueFloat` |
| `carcass_kcal` | Percent | 剩余肉量 | `aquaculture_carcass_meat` | 剩余肉量：{0}/{1}千卡 | `Amount = tag.FISH_CARCASS_KCAL_TAG.valueInt，Total = tag.FISH_CARCASS_MAX_KCAL_TAG.valueInt` |
| `carcass_max_kcal` | Int | 最大肉量 | `aquaculture_carcass_meat` | 剩余肉量：{0}/{1}千卡 | `tag.FISH_CARCASS_MAX_KCAL_TAG.valueInt` |
| `weight` | Int | 体重 | `mech_auto_butcher_harvest_weight` | 体重 | `AquacultureHelper.GetWeightGrams(item)，单体克重，详见下文` |

**Percent 内部结构** `carcass_kcal` 的 Amount 与 Total 来源见表内，valueInt 保留整数，valueFloat 保留小数。HasPercentage 为 Bool，Percentage 为双精度数。

**类型与来源**

species 实测 FISH_TILAPIA、FISH_GUTTER_TILAPIA、FISH_EEL。sex 有 MALE、FEMALE。stage 将原生 FishStage 映射为 String，按索引 0–5 依次为 Roe、Fry、Juvenile、Adolescent、Adult、Elder。群组数量不作为单鱼的默认值。

### plant

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `plant_id` | String | 作物编号 | 本地 `providers/plant.fields.zh.properties#plant_id` | — | `tag.PLANT_ID_STRING.valueString` |
| `traits` | Map | 植物特性 | 本地 `providers/plant.fields.zh.properties#traits` | — | PlantGeneticsHelper.GetTraits 中已注册的正等级特性，按 ID 取 rank（Int） |
| `genetic_heat` | Int | 基因热度 | `mech_dna_readout_header_heat` | 基因（复杂度{0}，热度+{1}）： | `tag.GENETIC_HEAT_INT.valueInt` |
| `harvest_id` | String | 收获物编号 | 本地 `providers/plant.fields.zh.properties#harvest_id` | — | `tag.HARVEST_ITEM_ID.valueString` |
| `harvest_quantity` | Int | 收获数量 | `plant_stat_harvest_quantity` | 收获数量 | `tag.HARVEST_QUANTITY.valueInt` |
| `water_rate` | Int | 耗水率 | `mech_seed_water_use_rate` | 耗水率：{0}毫升/天 | `tag.WATER_USE_RATE.valueInt` |
| `nutrient_rate` | Int | 矿物质消耗 | `mech_seed_nutrient_use` | 矿物质消耗：{0}毫升/生长阶段 | `tag.NUTRIMENT_USE_RATE.valueInt` |
| `required_nutrient` | Int | 所需养分浓度 | 本地 `providers/plant.fields.zh.properties#required_nutrient` | — | `tag.REQUIRED_NUTRIMENT_LEVEL_TAG.valueInt` |
| `nutrient_range` | Int | 养分耐受度 | `plant_stat_nutriment_range` | 养分耐受度 | `tag.REQUIRED_NUTRIMENT_RANGE_TAG.valueInt` |
| `contaminant_mult` | Float | 污染物敏感度 | `plant_stat_contaminant_sensitivity` | 污染物敏感度 | `tag.CONTAMINANT_EFFECT_MULT.valueDouble` |
| `required_progress` | Int | 需求工作量 | `mech_seed_required_work` | 需求工作量：{0} | `tag.REQUIRED_PROGRESS.valueInt` |
| `growing` | Bool | 生长中 | `mech_hydroponic_status_growing` | 生长中…… | `tag.GROWING_TAG.valueEnabled` |
| `growth_progress` | Int | 生长进度 | 本地 `providers/plant.fields.zh.properties#growth_progress` | — | `tag.GROWING_PROGRESS.valueInt` |
| `health` | Int | 植物健康值 | 本地 `providers/plant.fields.zh.properties#health` | — | `tag.PLANT_HEALTH_INT.valueInt` |
| `perennial_established` | Int | 多年生已成株 | 本地 `providers/plant.fields.zh.properties#perennial_established` | — | `tag.PERENNIAL_ESTABLISHED_INT.valueInt` |
| `taste_pct` | Int | 口味百分比 | 本地 `providers/plant.fields.zh.properties#taste_pct` | — | `tag.PLANT_TASTE_PERCENT_INT.valueInt` |
| `taste_text` | String | 口味 | 本地 `providers/plant.fields.zh.properties#taste_text` | — | `tag.PLANT_TASTE_DISPLAY_STRING.valueString` |

**类型与来源**

traits 与 DNA 共用 plant/trait 键目录。`plant:traits.bountiful >= 2` 默认比较等级，等价于 `plant:traits.bountiful.rank >= 2`。等级来源为 `tag.PLANT_TRAIT_<id>.valueInt`。

### dna

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `trait` | String | 特性 | 本地 `providers/dna.fields.zh.properties#trait` | — | `tag.DNA_DISK_TRAIT_STRING.valueString` |
| `rank` | Int | 特性等级 | 本地 `providers/dna.fields.zh.properties#rank` | — | `tag.DNA_DISK_RANK_INT.valueInt` |
| `uses` | Int | 剩余使用次数 | `mech_dna_disk_uses_remaining` | 剩余使用次数：{0} | `tag.DNA_DISK_USES_INT.valueInt` |

**类型与来源**

trait 是单个植物特性 ID，例如 bountiful。空白盘可有空字符串，rank 与 uses 分别保存等级和剩余次数。

### berry

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `condition` | Int | 荧光莓状态 | 本地 `providers/berry.fields.zh.properties#condition` | — | `tag.BERRY_CONDITION_INT.valueInt` |
| `visual_variant` | Int | 外观变体 | 本地 `providers/berry.fields.zh.properties#visual_variant` | — | `tag.BERRY_VISUAL_VARIANT_INT.valueInt` |

**类型与来源**

condition 与 visual_variant 均是 Int。−2 为发霉，−1 根据变体选取图像，2 为较小，其他值显示正常。变体的显示分支见后文。

### wine

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `state` | Int | 发酵状态 | 本地 `providers/wine.fields.zh.properties#state` | — | `tag.WINE_CONTAINER_STATE.valueInt` |
| `fermentation_remaining` | Int | 发酵剩余天数 | `mech_wine_fermenting_remaining` | 发酵中……距离完成还有{0}天。 | `仅 state = 1，p = max(1, tag.WINE_YEAST_POWER_INT.valueInt)，(tag.FERMENTATION_TIME_REMAINING_INT.valueInt + p − 1) 整除 p` |
| `score` | Int | 果酿评分 | 本地 `providers/wine.fields.zh.properties#score` | — | `tag.WINE_SCORE_INT.valueInt` |
| `quality_tier` | Int | 果酿品质 | 本地 `providers/wine.fields.zh.properties#quality_tier` | — | `tag.WINE_SCORE_INT.valueInt ≤0、1、2、3–4、5、≥6 依次映射至 0、1、2、3、4、5` |
| `age` | Int | 陈化期 | `mech_wine_age` | 陈化期：{0}天 | `tag.AGE_INT.valueInt` |
| `age_value_per_day` | Int | 每日陈化增值 | `mech_aging_item_tooltip` | 该物品会随着时间推移而升值。 | `tag.AGE_VALUE_MOD_PER_DAY_INT.valueInt` |
| `yeast_power` | Int | 酵母效力 | 本地 `providers/wine.fields.zh.properties#yeast_power` | — | `tag.WINE_YEAST_POWER_INT.valueInt` |
| `reusable` | Bool | 可重复使用 | 本地 `providers/wine.fields.zh.properties#reusable` | — | `tag.WINE_YEAST_REUSABLE_TAG.valueEnabled` |
| `illegal` | Bool | 非法酵母 | 本地 `providers/wine.fields.zh.properties#illegal` | — | `tag.WINE_YEAST_ILLEGAL_TAG.valueEnabled` |
| `counterfeit` | Bool | 赝品 | `mech_condition_counterfeit` | 赝品 | `tag.WINE_COUNTERFEIT_TAG.valueEnabled，仅成酒且酒质特性已揭露，或危险品标记与公开的原生假酒名称同时匹配且未改名时返回。两个千分比字段共用此限制` |
| `finished` | Bool | 发酵完成 | 本地 `providers/wine.fields.zh.properties#finished` | — | `tag.WINE_CONTAINER_TAG.valueEnabled 且 tag.WINE_CONTAINER_STATE.valueInt = 2` |
| `extract_per_mille` | Int | 果酿萃取液千分比 | `liquid_wine_extract` | 果酿萃取液 | `tag.WINE_COUNTERFEIT_TAG.valueEnabled 时为 8，否则 wine:quality_tier × 4` |
| `contaminant_per_mille` | Int | 污染物千分比 | 本地 `providers/wine.fields.zh.properties#contaminant_per_mille` | — | `tag.WINE_COUNTERFEIT_TAG.valueEnabled 时为 8，否则 0` |

**类型与来源**

state 为 Int，1 表示发酵中，2 表示成品。quality_tier 为 Int，按评分映射为 0–5。判断实际浓度应使用 part。

### food

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `calories` | Int | 热量 | `plant_stat_calories` | 热量 | `tag.CALORIE_VALUE_TAG.valueInt` |
| `meat_type` | String | 肉类种类 | 本地 `providers/food.fields.zh.properties#meat_type` | — | `tag.MEAT_TYPE_TAG.valueString` |
| `nutrition` | Int | 营养 | 本地 `providers/food.fields.zh.properties#nutrition` | — | `tag.amenities_type.valueString = amenities_nutrition 时取 AmenitiesManager.GetAmenitiesItemValue(item)，即 tag.amenities.valueInt × tag.amenities_use.valueInt 整除 2，其他类别缺失` |
| `hygiene` | Int | 卫生 | 本地 `providers/food.fields.zh.properties#hygiene` | — | `tag.amenities_type.valueString = amenities_hygene 时取 AmenitiesManager.GetAmenitiesItemValue(item)，即 tag.amenities.valueInt × tag.amenities_use.valueInt 整除 2，其他类别缺失` |
| `wellbeing` | Int | 幸福感 | 本地 `providers/food.fields.zh.properties#wellbeing` | — | `tag.amenities_type.valueString = amenities_wellbeing 时取 AmenitiesManager.GetAmenitiesItemValue(item)，即 tag.amenities.valueInt × tag.amenities_use.valueInt 整除 2，其他类别缺失` |
| `thirst` | Int | 口渴变化 | 本地 `providers/food.fields.zh.properties#thirst` | — | `tag.add_thirst.valueInt` |
| `alcohol_value` | Int | 酒精值 | `type_alcohol` | 酒精 | `tag.ALCOHOL_VALUE.valueInt` |
| `blendable` | Bool | 可混合 | 本地 `providers/food.fields.zh.properties#blendable` | — | `tag.BLENDABLE_TAG.valueEnabled` |

**类型与来源**

营养、卫生、幸福感采用原生生活用品计分值。amenities_type 指定类别，匹配时才取分。卫生标识原文拼作 amenities_hygene。生活用品也包含非食品，例如卫生棉条，不能把 FOOD 标签设为这三项的必要条件。

### chem

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `purity` | Float | 化学纯度 | `item_feature_category_chemical_purity` | 化学纯度 | `tag.CHEMICAL_PRODUCT_PURITY_TAG.valueDouble` |
| `narcotic_value` | Int | 麻醉值 | 本地 `providers/chem.fields.zh.properties#narcotic_value` | — | `tag.NARCOTIC_VALUE.valueInt` |
| `injector_model` | String | 注射器型号 | 本地 `providers/chem.fields.zh.properties#injector_model` | — | `tag.INJECTOR_MODEL.valueString` |
| `injector_company` | String | 注射器厂商 | 本地 `providers/chem.fields.zh.properties#injector_company` | — | `tag.INJECTOR_COMPANY.valueString` |
| `injector_label` | Int | 标签 | `ins_inj_issue_label` | 标签 | 仅 CATEGORY_GENUINE_INJECTOR 可见且已揭露时读 `tag.INJECTOR_LABEL.valueInt`，其余六个外观字段按 InjectorUI.OnInit 读取 |
| `injector_color` | Int | 注射器颜色 | 本地 `providers/chem.fields.zh.properties#injector_color` | — | `tag.INJECTOR_COLOR.valueInt` |
| `injector_body` | Int | 瓶体 | `ins_inj_issue_body` | 瓶体 | `tag.INJECTOR_BODY.valueInt` |
| `injector_indicator` | Int | 指示灯 | `ins_inj_issue_indicator` | 指示灯 | `tag.INJECTOR_INDICATOR.valueInt` |
| `injector_serial` | String | 序列号 | `ins_inj_issue_serial` | 序列号 | `tag.INJECTOR_SERIAL.valueString` |

### gun

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `caliber` | Int | 口径 | `mech_gun_caliber` | 口径 | `tag.GUN_CALIBER_TAG.valueInt` |
| `gun_size` | Int | 大小 | `mech_gun_size` | 大小 | `tag.GUN_SIZE_TAG.valueInt` |
| `suppressed` | Int | 压制值 | `mech_gun_suppressed` | 受到压制 | `tag.GUN_SUPPRESSED_TAG.valueInt` |
| `accuracy` | Int | 精准度 | `mech_gun_accuracy` | 精准度 | `tag.GUN_CURRENT_ACCURACY_TAG.valueInt` |
| `accuracy.base` | Int | 精准度.基础值 | `mech_gun_accuracy` | 精准度 | `tag.GUN_ACCURACY_TAG.valueInt` |
| `ergonomics` | Int | 人机工效 | `mech_gun_ergonomics` | 人机工效 | `tag.GUN_CURRENT_ERGONOMICS_TAG.valueInt` |
| `ergonomics.base` | Int | 人机工效.基础值 | `mech_gun_ergonomics` | 人机工效 | `tag.GUN_ERGONOMICS_TAG.valueInt` |
| `firepower` | Int | 火力 | `mech_gun_firepower` | 火力 | `tag.GUN_CURRENT_FIREPOWER_TAG.valueInt` |
| `firepower.base` | Int | 火力.基础值 | `mech_gun_firepower` | 火力 | `tag.GUN_FIREPOWER_TAG.valueInt` |
| `recoil` | Int | 后坐力控制 | `mech_gun_recoil` | 后坐力控制 | `tag.GUN_CURRENT_RECOIL_TAG.valueInt` |
| `recoil.base` | Int | 后坐力控制.基础值 | `mech_gun_recoil` | 后坐力控制 | `tag.GUN_RECOIL_TAG.valueInt` |
| `reliability` | Int | 可靠性 | `mech_gun_reliability` | 可靠性 | `tag.GUN_CURRENT_RELIABILITY_TAG.valueInt` |
| `reliability.base` | Int | 可靠性.基础值 | `mech_gun_reliability` | 可靠性 | `tag.GUN_RELIABILITY_TAG.valueInt` |
| `repairability` | Int | 可维修性 | 本地 `providers/gun.fields.zh.properties#repairability` | — | `tag.GUN_CURRENT_REPAIRBILITY_TAG.valueInt` |
| `repairability.base` | Int | 可维修性.基础值 | 本地 `gun_attribute.members.zh.properties#base` | — | `tag.GUN_REPAIRBILITY_TAG.valueInt` |
| `style` | Int | 风格 | `mech_gun_style` | 风格 | `tag.GUN_CURRENT_STYLE_TAG.valueInt` |
| `style.base` | Int | 风格.基础值 | `mech_gun_style` | 风格 | `tag.GUN_STYLE_TAG.valueInt` |

**类型与来源**

caliber 为 Int，实测 10、22。每组指标有当前值与基础值，REPAIRBILITY 是原始键的拼写。suppressed 按原生 GetInt 读取。

### gunmod

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `slot` | Set | 配件槽位 | 本地 `providers/gunmod.fields.zh.properties#slot` | — | JSON enabled 按下方白名单收集已启用的槽位成员 ID |
| `accuracy` | Int | 精准度 | `mech_gun_accuracy` | 精准度 | `tag.MOD_BASE_ACCURACY_TAG.valueInt` |
| `ergonomics` | Int | 人机工效 | `mech_gun_ergonomics` | 人机工效 | `tag.MOD_BASE_ERGONOMICS_TAG.valueInt` |
| `firepower` | Int | 火力 | `mech_gun_firepower` | 火力 | `tag.MOD_BASE_FIREPOWER_TAG.valueInt` |
| `recoil` | Int | 后坐力控制 | `mech_gun_recoil` | 后坐力控制 | `tag.MOD_BASE_RECOIL_TAG.valueInt` |
| `reliability` | Int | 可靠性 | `mech_gun_reliability` | 可靠性 | `tag.MOD_BASE_RELIABILITY_TAG.valueInt` |
| `style` | Int | 风格 | `mech_gun_style` | 风格 | `tag.MOD_BASE_STYLE_TAG.valueInt` |

**类型与来源**

slot 的值目录为 `gunmod/slot`。建议成员映射为 rail → MOD_RAIL_TAG、underbarrel → MOD_UNDER_RAIL_TAG、barrel → MOD_BARREL_TAG、magazine → MOD_MAGAZINE_TAG、stock → MOD_STOCK_TAG、special → MOD_SPECIAL_TAG。实测有弹匣和下挂，特殊槽编号待实物核对。MOD_SUPPRESSOR_TAG 是功能标志，排除在槽位白名单外。

### ammo

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `ammo_type` | String | 弹药类型 | 本地 `providers/ammo.fields.zh.properties#ammo_type` | — | `tag.AMMO_TYPE_TAG.valueString` |
| `caliber` | Int | 口径 | `mech_gun_caliber` | 口径 | `tag.GUN_CALIBER_TAG.valueInt` |

**类型与来源**

ammo_type 为 String，实测 NORMAL_AMMO、ARMOR_PIERCING_AMMO、NON_LETHAL_AMMO。caliber 与 gun 使用同一整数口径。

### ingot

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `purity` | String | 金属锭纯度 | `item_feature_category_ingot_purity` | 金属锭纯度 | `鉴定可见后读 tag.INGOT_PURITY_TAG.valueString，未经确认不返回隐藏真值` |
| `purity_tier` | Int | 金属锭纯度等级 | `item_feature_category_ingot_purity` | 金属锭纯度 | `IngotPurityHelper.ingotPurities[ingot:purity].PurityLevel` |
| `inconclusive` | Bool | 纯度未判定 | 本地 `providers/ingot.fields.zh.properties#inconclusive` | — | `检查可见且已揭露的 .itemFeatures 中的 ItemFeature.identifier 是否为 INGOT_PURITY_INCONCLUSIVE，未鉴定时缺失` |

**类型与来源**

purity 为 String。INGOT_PURITY_ 后缀 VERY_LOW、LOW、FAIR、HIGH、VERY_HIGH、PERFECT 分别对应 purity_tier 整数 5–10。未判定不能当作最低等级。

### recipe

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `output_id` | String | 产出物 | `mech_printer_label_output` | 输出 | `tag.PROGRESS_ITEM_TARGET_ITEM_ID_TAG.valueString` |
| `output_count` | Int | 产出数量 | 本地 `providers/recipe.fields.zh.properties#output_count` | — | `tag.PROGRESS_ITEM_TARGET_ITEM_COUNT_TAG.valueInt` |
| `required_machines` | Set | 所需机器 | 本地 `providers/recipe.fields.zh.properties#required_machines` | — | `MachineProgressHelper.GetRequiredMachineTags(item) 合并启用的 tag.PROGRESS_ITEM_REQUIRED_MACHINE_TAG.valueString 与 tag.PROGRESS_ITEM_REQUIRED_MACHINE_TAG_<n>.valueString，n 从 0 至 tag.PROGRESS_ITEM_REQUIRED_MACHINE_TAG_COUNT.valueInt − 1，去空去重` |
| `ingredients` | Map | 配方材料 | 本地 `providers/recipe.fields.zh.properties#ingredients` | — | 按物品 ID 取 count（Int，默认）与 in_uses（Bool） |
| `ingredient_kinds` | Int | 材料种类数 | 本地 `providers/recipe.fields.zh.properties#ingredient_kinds` | — | `tag.REQUIRED_ITEM_TYPE_COUNT_TAG.valueInt` |
| `required_progress` | Int | 需求工作量 | `mech_seed_required_work` | 需求工作量：{0} | `tag.PROGRESS_ITEM_TARGET_TAG.valueInt` |
| `additional_items` | Bool | 需要额外材料 | 本地 `providers/recipe.fields.zh.properties#additional_items` | — | `tag.PROGRESS_ITEM_USE_ADDITIONAL_ITEMS.valueEnabled` |

**类型与来源**

required_machines 是 Set，元素为原生要求字符串，样本包括 CNC Module 和 Metal Printing Module。ingredients 按零基下标配对 REQUIRED_ITEM_ID_n、REQUIRED_ITEM_COUNT_n 和 REQUIRED_ITEM_IN_USES_n，仅保留非空 ID 且数量为正的行。ingredient_kinds 是原始行数。同 ID 同单位求和，溢出时 count 不可读。混合单位仍能用 has 查键，count 与 in_uses 均不可读。下标用于核对原始明细。

### usage

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `uses` | Percent | 剩余使用次数 | `mech_use_count_use_left` | 剩余使用次数： | `Amount = tag.CURRENT_USE_COUNT_INT.valueInt，Total = tag.MAX_USE_COUNT_INT.valueInt` |
| `max_uses` | Int | 最大使用次数 | 本地 `providers/usage.fields.zh.properties#max_uses` | — | `tag.MAX_USE_COUNT_INT.valueInt` |
| `refill_days` | Int | 补充间隔 | `mech_use_count_refill` | 每{0}天补充1次用量 | `tag.USE_COUNT_REFILL_DAYS_INT.valueInt` |
| `refill_progress` | Int | 补充进度 | 本地 `providers/usage.fields.zh.properties#refill_progress` | — | `tag.USE_COUNT_REFILL_PROGRESS_INT.valueInt` |
| `transferable` | Bool | 可转移 | 本地 `providers/usage.fields.zh.properties#transferable` | — | `tag.USE_COUNT_TRANSFERABLE_BOOL.valueBool` |
| `destroy_on_empty` | Bool | 耗尽销毁 | 本地 `providers/usage.fields.zh.properties#destroy_on_empty` | — | `tag.USE_COUNT_DESTROY_ON_EMPTY_BOOL.valueBool` |
| `durability` | Int | 耐久度 | `mech_durability_display` | 耐久度：{0}/{1} | `tag.DURABILITY_TAG.valueInt` |
| `filter_size` | Int | 滤芯尺寸 | 本地 `providers/usage.fields.zh.properties#filter_size` | — | `tag.FILTER_SIZE_TAG.valueInt` |
| `cooldown_days` | Int | 冷却剩余天数 | `mech_mind_reprogrammer_cooldown` | 冷却：剩余{0}天 | `tag.MIND_REPROGRAMMER_COOLDOWN_DAYS_INT.valueInt` |

**Percent 内部结构** `uses` 的 Amount 与 Total 来源见表内，valueInt 保留整数，valueFloat 保留小数。HasPercentage 为 Bool，Percentage 为双精度数。

### document

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `permit_level` | Int | 许可证等级 | 本地 `providers/document.fields.zh.properties#permit_level` | — | `tag.PERMIT_ITEM_LEVEL.valueInt` |
| `permit_count` | Int | 许可数量 | 本地 `providers/document.fields.zh.properties#permit_count` | — | `tag.PERMIT_ITEM_COUNT.valueInt` |
| `permit_tags` | Set | 许可类别 | 本地 `providers/document.fields.zh.properties#permit_tags` | — | `tag.PERMIT_ITEM_TAG 是适用标志。按 1 至 tag.PERMIT_ITEM_COUNT.valueInt 读取 tag.PERMIT_ITEM_TAG<n>.valueString，去空去重` |
| `book_id` | String | 书籍编号 | 本地 `providers/document.fields.zh.properties#book_id` | — | `tag.BOOK_ID.valueString` |
| `page` | Int | 当前页码 | 本地 `providers/document.fields.zh.properties#page` | — | `tag.CURRENT_BOOK_PAGE.valueInt` |

**类型与来源**

permit_tags 是 Set，元素为 String 类型的许可类别 ID。样本中 PERMIT_ITEM_COUNT 为 2，PERMIT_ITEM_TAG1 为 FIREARM，PERMIT_ITEM_TAG2 为 AMMUNITION。该组下标从 1 开始。

### item

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `bought_price` | Int | 购买价格 | `mech_tooltip_bought_at` | 购买价格：{0} | `tag.BOUGHT_PRICE_TAG.valueInt` |
| `stolen_value` | Int | 赃物价值 | 本地 `providers/item.fields.zh.properties#stolen_value` | — | `tag.STOLEN_VALUE_INT.valueInt` |
| `manufacturer` | String | 制造商 | 本地 `providers/item.fields.zh.properties#manufacturer` | — | `tag.manufacturer.valueString` |
| `pinned` | Bool | 已固定 | `mech_pinned_tooltip` | 已固定：整理或卸载物品时保持原位 | `tag.PINNED_TAG.valueEnabled` |
| `custom_named` | Bool | 已改名 | 本地 `providers/item.fields.zh.properties#custom_named` | — | `tag.CUSTOM_NAME_TAG.valueEnabled` |
| `hidden` | Bool | 已隐藏 | 本地 `providers/item.fields.zh.properties#hidden` | — | `tag.ITEM_HIDDEN_TAG.valueEnabled` |
| `not_for_resale` | Bool | 禁止转售 | 本地 `providers/item.fields.zh.properties#not_for_resale` | — | `tag.NOT_FOR_RESALE.valueEnabled` |
| `toggle_on` | Bool | 已开启 | 本地 `providers/item.fields.zh.properties#toggle_on` | — | `tag.IS_ITEM_TOGGLE_ON_TAG.valueEnabled` |
| `lock_id` | String | 锁编号 | 本地 `providers/item.fields.zh.properties#lock_id` | — | `tag.LOCK_ID.valueString` |
| `lock_status` | Bool | 锁定状态 | `mech_lock_locked` | [已锁定] | `tag.LOCK_STATUS.valueBool` |
| `scanned` | Bool | 已扫描 | 本地 `providers/item.fields.zh.properties#scanned` | — | `tag.LOOT_CRATE_SCANNED_TAG.valueEnabled` |

**类型与来源**

lock_id 实测 LOCK_ID_SEC、LOCK_ID_ENG。lock_status 是布尔值，与 inventory:locked 分属物品锁和容器插入限制。

## 已有 Provider（含建议补译）

### world（已有）

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `day` | Int | 天数 | 本地 `providers/world.fields.zh.properties#day` | — | `StoreStation.GetDayCounter()` |
| `cash` | Int | 信用点 | 本地 `providers/world.fields.zh.properties#cash` | — | `PlayerStore.Instance.playerCash` |
| `open` | Bool | 营业中 | 本地 `providers/world.fields.zh.properties#open` | — | `!StoreShutterButton.Instance.isClosed（ModReflect 读取）` |

### inventory（已有）

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `locked` | Bool | 禁止放入 | 本地 `providers/inventory.fields.zh.properties#locked` | — | `ctx.Inventory.IsInsertLocked()` |
| `kind` | String | 空间种类 | 本地 `providers/inventory.fields.zh.properties#kind` | — | `ctx.Inventory 是 GameGridInventory → grid，槽位 → slot` |
| `free` | Int | 空余格数 | 本地 `providers/inventory.fields.zh.properties#free` | — | `ctx.Inventory.inventoryShape.width × height − Σ childItems[i].GetItemSize()，下限 0，缺形状为 0。槽位无子项为 1，否则 0` |

**类型与来源**

kind 是 String，取 grid 或 slot。free 表示格数，无法保证连续空间能容纳特定形状。

### item（已有）

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `id` | String | 物品编号 | 本地 `providers/item.fields.zh.properties#id` | — | `.identifier` |
| `name` | String | 名称 | 本地 `providers/item.fields.zh.properties#name` | — | `.GetDisplayName(true)` |
| `uid` | Int | 实例编号 | 本地 `providers/item.fields.zh.properties#uid` | — | `.uniqueId` |
| `value` | Long | 物品价值 | `mech_tooltip_est_value` | 预估价值：{0}，基础价值：{1} | `.GetCurrentValue(false,false,false,false,0L)` |
| `base_value` | Long | 基础价值 | `mech_tooltip_est_value` | 预估价值：{0}，基础价值：{1} | `.GetBaseValue()` |
| `size` | Int | 占用格数 | 本地 `providers/item.fields.zh.properties#size` | — | `.GetItemSize()` |
| `depth` | Int | 搜索深度 | 本地 `providers/item.fields.zh.properties#depth` | — | `ctx.Depth` |
| `tag` | TagMap | 标签 | 本地 `providers/item.fields.zh.properties#tag` | — | `tag.*.valueEnabled 为真时收集该键` |
| `type` | Set | 类型 | 本地 `providers/item.fields.zh.properties#type` | — | `.itemTypes` |
| `feature` | FeatureMap | 特性 | 本地 `providers/item.fields.zh.properties#feature` | — | `遍历 .itemFeatures，ItemQuery.Visible(item, feature) 为真时收集 feature.category` |
| `stolen` | Bool | 赃物 | 本地 `providers/item.fields.zh.properties#stolen` | — | `tag.STOLEN_TAG.valueEnabled` |
| `contraband` | Bool | 违禁品 | `type_contraband` | 违禁品 | `tag.CONTRABAND_ITEM_TAG.valueEnabled` |
| `owned` | Bool | 已拥有 | 本地 `providers/item.fields.zh.properties#owned` | — | `tag.IS_OWNED_TAG.valueEnabled` |
| `is_container` | Bool | 是容器 | 本地 `providers/item.fields.zh.properties#is_container` | — | `tag.CONTAINER_TAG.valueEnabled` |
| `is_machine` | Bool | 是机器 | `type_machine` | 机器 | `tag.MACHINE.valueEnabled 或 .itemTypes 含 MACHINE` |
| `broken` | Bool | 已报废 | `mech_item_ruined` | 已报废 | `tag.BROKEN_MACHINE_TAG.valueEnabled` |
| `powered` | Bool | 已供电 | 本地 `providers/item.fields.zh.properties#powered` | — | `tag.is_machinery_powered.valueEnabled` |
| `contraband_level` | Int | 违禁品等级 | 本地 `providers/item.fields.zh.properties#contraband_level` | — | `tag.CONTRABAND_LEVEL.valueInt，缺省 0` |
| `liquid` | Long | 液体量 | 本地 `providers/item.fields.zh.properties#liquid` | — | `LiquidOps.Total(item) = Σ tag.CURRENT_PART_*.valueInt（Long 累加）` |
| `capacity` | Long | 容量 | 本地 `providers/item.fields.zh.properties#capacity` | — | `tag.LIQUID_CONTAINER_CAPACITY.valueInt → Long` |

**类型与来源**

type 使用字符串 Set。tag 和 feature 分别使用 TagMap 和 FeatureMap，持有当前物品引用，由 ItemQuery 处理成员检查、键查找和多值读取。

| 成员路径 | 类型 | 含义与来源 |
|---|---|---|
| tag.X.valueEnabled | Bool | 标签启用位 |
| tag.X.valueBool | Bool | 布尔值槽，与启用位分开 |
| tag.X.valueInt | Int | 32 位整数 |
| tag.X.valueLong | Long | 64 位整数 |
| tag.X.valueFloat | Float | 单精度数转双精度 |
| tag.X.valueDouble | Float | 双精度数 |
| tag.X.valueString | String | 字符串，null 归为空串 |
| feature.X | String | X 匹配 feature.category。无状态时取 GetBaseCurrentDisplay()，有状态时匹配状态 ID、译名或显示文本 |
| feature.X.identifier | String | feature.GetCurrentItemCondition().identifier，区别于外层 ItemFeature.identifier |
| feature.X.modValue | Int | 当前 ItemCondition.modValue |
| feature.X.modValueDisplay | Int | 当前 ItemCondition.modValueDisplay |
| feature.X.customValue | Int | 当前 ItemCondition.customValue |
| feature.X.compareValue | Int | 当前 ItemCondition.compareValue |

可见性先排除禁用、空类别、空液体容器水质以及需要状态却无当前状态的特性，再检查 feature.IsExposed() 或非 feature.GetPublicHidden()。水质默认比较还会用 customValue 查询 waterId 映射。type 的元素是字符串，没有子成员。

### part

| 字段 | 类型 | 中文短名 | 本地化 key | 游戏中文原文 | 计算或读取说明 |
|---|---|---|---|---|---|
| `WATER` | Percent | 水 | `liquid_water` | 水 | `tag.CURRENT_PART_WATER.valueInt → Amount，Total 见表后` |
| `HEAVY_METAL` | Percent | 重金属 | `liquid_heavy_metal` | 重金属 | `tag.CURRENT_PART_HEAVY_METAL.valueInt → Amount，Total 见表后` |
| `ORGANIC_WASTE` | Percent | 有机废物 | `liquid_organic_waste` | 有机废物 | `tag.CURRENT_PART_ORGANIC_WASTE.valueInt → Amount，Total 见表后` |
| `MICROPLASTIC` | Percent | 微塑料 | `liquid_microplastic` | 微塑料 | `tag.CURRENT_PART_MICROPLASTIC.valueInt → Amount，Total 见表后` |
| `MICROBE` | Percent | 微生物 | `liquid_microbes` | 微生物 | `tag.CURRENT_PART_MICROBE.valueInt → Amount，Total 见表后` |
| `CHEMICAL_CONTAMINANT` | Percent | 化学污染物 | `liquid_chemical_contaminant` | 化学污染物 | `tag.CURRENT_PART_CHEMICAL_CONTAMINANT.valueInt → Amount，Total 见表后` |
| `PHYSICAL_CONTAMINANT` | Percent | 物理污染物 | `liquid_physical_contaminant` | 物理污染物 | `tag.CURRENT_PART_PHYSICAL_CONTAMINANT.valueInt → Amount，Total 见表后` |
| `MINERAL` | Percent | 矿物质 | `liquid_mineral` | 矿物质 | `tag.CURRENT_PART_MINERAL.valueInt → Amount，Total 见表后` |
| `DREAM_CAP_MUSH` | Percent | 梦帽菇糊 | `liquid_dream_cap_mush` | 梦帽菇糊 | `tag.CURRENT_PART_DREAM_CAP_MUSH.valueInt → Amount，Total 见表后` |
| `DREAM_CAP_EXTRACT` | Percent | 梦帽菇萃取液 | `liquid_dream_cap_extract` | 梦帽菇萃取液 | `tag.CURRENT_PART_DREAM_CAP_EXTRACT.valueInt → Amount，Total 见表后` |
| `PLANT_MATTER` | Percent | 植物质 | `liquid_plant_matter` | 植物质 | `tag.CURRENT_PART_PLANT_MATTER.valueInt → Amount，Total 见表后` |
| `ALCOHOL` | Percent | 酒精 | `liquid_alcohol` | 酒精 | `tag.CURRENT_PART_ALCOHOL.valueInt → Amount，Total 见表后` |
| `CAFFEINE` | Percent | 咖啡因 | `liquid_caffeine` | 咖啡因 | `tag.CURRENT_PART_CAFFEINE.valueInt → Amount，Total 见表后` |
| `PROTEIN` | Percent | 蛋白质 | `liquid_protein` | 蛋白质 | `tag.CURRENT_PART_PROTEIN.valueInt → Amount，Total 见表后` |
| `FAT` | Percent | 脂肪/油脂 | `liquid_fat_oil` | 脂肪/油脂 | `tag.CURRENT_PART_FAT.valueInt → Amount，Total 见表后` |
| `STARCH` | Percent | 淀粉 | `liquid_starch` | 淀粉 | `tag.CURRENT_PART_STARCH.valueInt → Amount，Total 见表后` |
| `SUGAR` | Percent | 糖 | `liquid_sugar` | 糖 | `tag.CURRENT_PART_SUGAR.valueInt → Amount，Total 见表后` |
| `COFFEE_MUSH` | Percent | 咖啡豆糊 | `liquid_coffee_bean_mush` | 咖啡豆糊 | `tag.CURRENT_PART_COFFEE_MUSH.valueInt → Amount，Total 见表后` |
| `CONTRACEPTIVE` | Percent | 避孕激素 | `liquid_contraceptive_hormones` | 避孕激素 | `tag.CURRENT_PART_CONTRACEPTIVE.valueInt → Amount，Total 见表后` |
| `ZYANIDE` | Percent | 山奈德 | `liquid_zyanide` | 山奈德 | `tag.CURRENT_PART_ZYANIDE.valueInt → Amount，Total 见表后` |
| `NIGHTMARE_EXTRACT` | Percent | 梦魇帽菇萃取液 | `liquid_nightmare_extract` | 梦魇帽菇萃取液 | `tag.CURRENT_PART_NIGHTMARE_EXTRACT.valueInt → Amount，Total 见表后` |
| `NIGHTMARE_CAP_MUSH` | Percent | 梦魇帽菇糊 | `liquid_nightmare_cap_mush` | 梦魇帽菇糊 | `tag.CURRENT_PART_NIGHTMARE_CAP_MUSH.valueInt → Amount，Total 见表后` |
| `CHLORINE` | Percent | 氯 | `liquid_chlorine` | 氯 | `tag.CURRENT_PART_CHLORINE.valueInt → Amount，Total 见表后` |
| `SYNAPREST` | Percent | 赛纳普斯 | `liquid_synaprest` | 赛纳普斯 | `tag.CURRENT_PART_SYNAPREST.valueInt → Amount，Total 见表后` |
| `FANTA` | Percent | 芬太 | `liquid_fanta` | 芬太 | `tag.CURRENT_PART_FANTA.valueInt → Amount，Total 见表后` |
| `METHYLOL` | Percent | N-羟甲基碱 | `liquid_n_methylol_base` | N-羟甲基碱 | `tag.CURRENT_PART_METHYLOL.valueInt → Amount，Total 见表后` |
| `REDUCING_AGENT` | Percent | 还原剂 | `liquid_reducing_agent` | 还原剂 | `tag.CURRENT_PART_REDUCING_AGENT.valueInt → Amount，Total 见表后` |
| `ACID` | Percent | 酸 | `liquid_acid` | 酸 | `tag.CURRENT_PART_ACID.valueInt → Amount，Total 见表后` |
| `BASE` | Percent | 碱 | `liquid_base` | 碱 | `tag.CURRENT_PART_BASE.valueInt → Amount，Total 见表后` |
| `STABILIZING_AGENT` | Percent | 稳定剂 | `liquid_stabilizing_agent` | 稳定剂 | `tag.CURRENT_PART_STABILIZING_AGENT.valueInt → Amount，Total 见表后` |
| `DEBRIS` | Percent | 不溶性碎屑 | `liquid_insoluble_debris` | 不溶性碎屑 | `tag.CURRENT_PART_DEBRIS.valueInt → Amount，Total 见表后` |
| `LIPOBOND_AGENT` | Percent | 脂合剂 | `liquid_lipobond_agent` | 脂合剂 | `tag.CURRENT_PART_LIPOBOND_AGENT.valueInt → Amount，Total 见表后` |
| `LIVESTOCK_STEROID` | Percent | 牲畜类固醇血清 | `liquid_livestock_steroid` | 牲畜类固醇血清 | `tag.CURRENT_PART_LIVESTOCK_STEROID.valueInt → Amount，Total 见表后` |
| `LIVESTOCK_IMMUNITY` | Percent | 牲畜免疫血清 | `liquid_livestock_immunity` | 牲畜免疫血清 | `tag.CURRENT_PART_LIVESTOCK_IMMUNITY.valueInt → Amount，Total 见表后` |
| `WINE_EXTRACT` | Percent | 果酿萃取液 | `liquid_wine_extract` | 果酿萃取液 | `tag.CURRENT_PART_WINE_EXTRACT.valueInt → Amount，Total 见表后` |
| `NOMORE` | Percent | 奥克莫吸 | `liquid_nomore` | 奥克莫吸 | `tag.CURRENT_PART_NOMORE.valueInt → Amount，Total 见表后` |
| `CHAR` | Percent | 木炭 | `liquid_char` | 木炭 | `tag.CURRENT_PART_CHAR.valueInt → Amount，Total 见表后` |
| `SALTPETER` | Percent | 硝石 | `liquid_saltpeter` | 硝石 | `tag.CURRENT_PART_SALTPETER.valueInt → Amount，Total 见表后` |
| `CATALYTIC_CULTURE` | Percent | 催化菌种 | `liquid_catalytic_culture` | 催化菌种 | `tag.CURRENT_PART_CATALYTIC_CULTURE.valueInt → Amount，Total 见表后` |
| `SULFUR` | Percent | 硫磺 | `liquid_sulfur` | 硫磺 | `tag.CURRENT_PART_SULFUR.valueInt → Amount，Total 见表后` |
| `BLACK_POWDER` | Percent | 火药 | `liquid_gunpowder` | 火药 | `tag.CURRENT_PART_BLACK_POWDER.valueInt → Amount，Total 见表后` |

**类型与来源**

part 命名空间已使用 PercentValue。下表为成分的内部值。PercentProvider.Get 提供 amount、total、percentage 三个成员，比例无效时 percentage 读取失败。

| 成员 | 类型 | 来源或公式 |
|---|---|---|
| Amount | Long | .ReadTagInt("CURRENT_PART_" + 字段键) 拓宽为 Long |
| Total | Long | WaterHelper.GetTotalVolume(item)，同一轮候选收集和排序按实例缓存 |
| HasPercentage | Bool | Total > 0 |
| Percentage | Float | HasPercentage 时为 Amount × 100.0 / Total，否则 double.NaN |

排序先比 Amount，再比是否具有有效占比，最后比 Percentage。

## 计算边界

- **鱼类**。AquacultureHelper.GetStage 先取物种，原生物种缺失回退 Juvenile，建议脚本对无效物种返回缺失。有卵标签取 Roe，有鱼苗标签取 Fry，否则从后向前找最后一个 stageStartDays[i] ≤ age 的阶段，找不到取 0。顺序为 Roe、Fry、Juvenile、Adolescent、Adult、Elder。
- **鱼重**。调用 AquacultureHelper.GetWeightGrams。群组直接取 stageWeightGrams[stage]，不乘群体数量。单鱼以 GetGrownBodyKcal 返回的身体生长热量在 GetFullyFedCurve 定位。低于或等于曲线首点取幼鱼标准重，区间内按热量比例在相邻日龄体重之间线性插值，用 Mathf.RoundToInt 取整，零宽区间取右端。日龄体重由 GetWeightAtAge 在相邻阶段起始日和标准重之间插值取整。超出曲线按老年标准重加超出热量除以 growthKcalPerGram，取整。
- **荧光莓**。InsBerryUI.OnInit 将 −2 显示为发霉，−1 按 visual_variant 为 1、2、其他分别选 under2、over1、under1，2 显示为较小，其余显示正常。手册未给 over1 单独的中文名。保留原始条件与变体，不能把数值大小当成成熟度排序。
- **果酿**。按 WineHelper.CreateTooltip 换算发酵剩余天数，剩余工作量来自 FERMENTATION_TIME_REMAINING_INT。品质、成品、萃取液和污染物分别按 GetWineQualityTier、IsFinishedWine、GetWineExtractPerMille、GetWineContaminantPerMille。两项千分比描述原生配方，实际瓶内浓度用 part；鉴定受限时同步限制会泄露真伪的派生值。例：剩余工作量 7、酵母效力 3 得 3 天，正品评分 4 得品质 3、萃取液 12‰。
- **金属锭**。IngotPurityHelper 静态表中 INGOT_PURITY_ 后缀 VERY_LOW、LOW、FAIR、HIGH、VERY_HIGH、PERFECT 对应 5、6、7、8、9、10。GetPurityConst 是调整档位用的，不能拿来返回数值纯度。未判定特性可能隐藏，若没有玩家可见的判据就暂缓开放。
- **成分**。按 Liquid.Liquids 的 currentPart 去掉 CURRENT_PART_ 前缀创建字段。绝对量读对应标签，比例为 100 × 成分量 / WaterHelper.GetTotalVolume(item)，总量非正时没有百分比。以上列出仓库配置的键，额外动态成分以运行时注册表为准。
- **动态字段**。配方材料和植物特性通过 Map 的键目录绑定译名，成员名固定为英文。标签集合、配方、槽位与许可的合并规则为 Storehand 方案，需实测后注册。机器与电池的百分比用浮点除法，不提前取整。枪械当前值直接读取游戏已结算值，避免重复计算配件。

## 玩家可见的值与相关文本

下列是值或上下文用词，不能直接作字段名。原生值 ID 到文本的绑定仍需分别核对，尤其是模组效果、弹药和许可类别。物品 ID 使用对应 Item 表名称，动态生产特性用产出模板代入成分名。

| 适用字段 | 游戏 key | 中文原文 |
|---|---|---|
| animal.sex / fish.sex | `husbandry_sex_male` | 雄性 |
| animal.sex / fish.sex | `husbandry_sex_female` | 雌性 |
| fish.stage | `husbandry_stage_elder` | 老年 |
| fish.stage | `husbandry_stage_adult` | 成年 |
| fish.stage | `husbandry_stage_adolescent` | 亚成年 |
| fish.stage | `husbandry_stage_juvenile` | 幼年 |
| fish.stage | `husbandry_stage_roe` | 鱼卵 |
| fish.stage | `husbandry_stage_fry` | 鱼苗 |
| fish.fertilized | `aquaculture_status_fertilized` | 已受精 |
| fish.fertilized | `aquaculture_status_unfertilized` | 未受精 |
| module.effect1 / effect2 / effects | `mech_module_effect_premium_name` | 优质 |
| module.effect1 / effect2 / effects | `mech_module_effect_inferior_name` | 劣质 |
| module.effect1 / effect2 / effects | `mech_module_effect_receiver_name` | 接收器 |
| module.effect1 / effect2 / effects | `mech_module_effect_top_mount_name` | 顶部挂载 |
| module.effect1 / effect2 / effects | `mech_module_effect_side_mount_name` | 侧边挂载 |
| module.effect1 / effect2 / effects | `mech_module_effect_overvolted_name` | 过载 |
| module.effect1 / effect2 / effects | `mech_module_effect_degrading_name` | 退化 |
| module.effect1 / effect2 / effects | `mech_module_effect_learning_algorithm_name` | 自学习算法 |
| module.effect1 / effect2 / effects | `mech_module_effect_negative_feedback_name` | 负反馈 |
| module.effect1 / effect2 / effects | `mech_module_effect_support_node_name` | 辅助节点 |
| module.module_type | `type_module` | 模组 |
| module.module_type | `type_hydroponic_module` | 水培模组 |
| module.module_type | `type_alarm_module` | 警报模组 |
| module.module_type | `type_printer_module` | 打印机模组 |
| module.module_type | `type_evaporator_module` | 蒸馏器模组 |
| plant.traits / dna.trait | `mech_dna_production_name` | 产出{0} |
| plant.traits / dna.trait | `plant_trait_edible_name` | 可食用 |
| plant.traits / dna.trait | `plant_trait_nutritious_name` | 营养丰富 |
| plant.traits / dna.trait | `plant_trait_nutrient_poor_name` | 营养匮乏 |
| plant.traits / dna.trait | `plant_trait_fast_grower_name` | 生长迅速 |
| plant.traits / dna.trait | `plant_trait_slow_grower_name` | 生长缓慢 |
| plant.traits / dna.trait | `plant_trait_bountiful_name` | 高产 |
| plant.traits / dna.trait | `plant_trait_sparse_name` | 低产 |
| plant.traits / dna.trait | `plant_trait_delicious_name` | 美味 |
| plant.traits / dna.trait | `plant_trait_unappetizing_name` | 难以下咽 |
| plant.traits / dna.trait | `plant_trait_drought_resistant_name` | 耐旱 |
| plant.traits / dna.trait | `plant_trait_thirsty_name` | 耗水量大 |
| plant.traits / dna.trait | `plant_trait_hardy_name` | 生命力顽强 |
| plant.traits / dna.trait | `plant_trait_frail_name` | 脆弱 |
| plant.traits / dna.trait | `plant_trait_fertile_name` | 繁殖力强 |
| plant.traits / dna.trait | `plant_trait_infertile_name` | 不育 |
| plant.traits / dna.trait | `plant_trait_simple_genome_name` | 简单基因组 |
| plant.traits / dna.trait | `plant_trait_complex_genome_name` | 复杂基因组 |
| plant.traits / dna.trait | `plant_trait_perennial_name` | 多年生 |
| plant.traits / dna.trait | `plant_trait_purifying_name` | 净化水质 |
| plant.traits / dna.trait | `plant_trait_polluting_name` | 污染水质 |
| plant.traits / dna.trait | `plant_trait_dense_name` | 质地紧实 |
| plant.traits / dna.trait | `plant_trait_potent_name` | 效力强 |
| plant.traits / dna.trait | `plant_trait_weak_name` | 效力弱 |
| wine.quality_tier | `mech_condition_wine_master_vintage` | 琼浆玉液 |
| wine.quality_tier | `mech_condition_wine_reserve` | 臻品窖藏 |
| wine.quality_tier | `mech_condition_wine_production` | 量产酒液 |
| wine.quality_tier | `mech_condition_wine_homebrew` | 手工自酿 |
| wine.quality_tier | `mech_condition_wine_bucket_brew` | 粗桶劣酿 |
| wine.quality_tier | `mech_condition_wine_undrinkable` | 难以下咽 |
| ingot.purity | `mech_condition_perfect_purity` | 完美纯度 |
| ingot.purity | `mech_condition_very_high_purity` | 极高纯度 |
| ingot.purity | `mech_condition_high_purity` | 高纯度 |
| ingot.purity | `mech_condition_fair_purity` | 中等纯度 |
| ingot.purity | `mech_condition_low_purity` | 低纯度 |
| ingot.purity | `mech_condition_very_low_purity` | 极低纯度 |
| gunmod.slot | `mech_gun_tag_rail` | 导轨 |
| gunmod.slot | `mech_gun_tag_barrel` | 枪管 |
| gunmod.slot | `mech_gun_tag_magazine` | 弹匣 |
| gunmod.slot | `mech_gun_tag_underbarrel` | 下挂 |
| gunmod.slot | `mech_gun_tag_stock` | 枪托 |
| gunmod.slot | `mech_gun_tag_special1` | 特殊槽位1 |
| gunmod.slot | `mech_gun_tag_special2` | 特殊槽位2 |
| gunmod.slot | `mech_gun_tag_special3` | 特殊槽位3 |
| gun.caliber / ammo.caliber | `mech_caliber_22sr` | .22 SR |
| gun.caliber / ammo.caliber | `mech_caliber_10mm` | 10毫米 |
| gun.caliber / ammo.caliber | `mech_caliber_45afp` | .45 AFP |
| gun.caliber / ammo.caliber | `mech_caliber_12gauge` | 12号口径 |
| gun.caliber / ammo.caliber | `mech_caliber_25mm` | 25毫米 |
| wine.state | `mech_wine_fermenting_status` | 发酵中…… |
| machine.auto_blend | `mech_feed_dispenser_auto_blend_on` | 自动混合：开 |
| machine.auto_blend | `mech_feed_dispenser_auto_blend_off` | 自动混合：关 |
| converter.on | `mech_current_converter_status_on` | 状态：开启 |
| converter.on | `mech_current_converter_status_off` | 状态：关闭 |
| item.contraband_level | `mech_contraband_low` | 低级违禁品 |
| item.contraband_level | `mech_contraband_mid` | 中级违禁品 |
| item.contraband_level | `mech_contraband_high` | 高级违禁品 |
| item.contraband_level | `mech_contraband_critical` | 高危级违禁品 |
| berry.condition | `UI.book_wine_p3_s1` | 正常 |
| berry.condition | `UI.book_wine_p3_s2` | 未熟 |
| berry.condition | `UI.book_wine_p3_s3` | 发霉 |
| berry.condition | `UI.book_wine_p3_s4` | 较小 |
| animal.species | `Item.husbandry_rat_name` | 老鼠 |
| fish.species | `Item.item_tilapia_name` | 罗非鱼 |
| fish.species | `Item.item_gutter_tilapia_name` | 阴沟罗非鱼 |
| fish.species | `Item.item_eel_name` | 鳗鱼 |
