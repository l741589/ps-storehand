# 库存调查与物品 Provider 实施范围

逐字段的游戏本地化 key、中文短名、值目录及计算逻辑见[字段译名与计算规则](ITEM_FIELD_I18N.md)。下表是分组摘要，计算以逐字段表为准。

游戏 1.0.1.5，第 122 天。通过 PS Bridge Lite 对 roottree 的 12 个根递归分页 query_items，再逐件 get_item_details 读取标签。按实例编号去重后 1,694 件，247 个 itemId。inv 1,589、doc 63、vending_machine 29、showcase 7、trash 3、vending_fountain 2、back 1，其余根为空。计数是实例数，鱼群内部数量另计。不同标签可重叠。这是当前库存快照，不能穷举游戏资产。

共分 6 类，新增 21 个 Item 作用域命名空间，扩展 item。同一命名空间可由多个 JSON 和 C# Provider 分组提供，详见[注册设计草案](JSON_PROVIDER_DESIGN.md)。保留 world、inventory、part。下表是库存调查时的分组，当前脚本名见逐字段表，花括号表示按列表展开字段。★ 为从原生方法、组合或换算获得，需验证语义。其余来自实例标签，仍需核对值槽、单位、枚举和可见性。优先级按分拣收益和样本覆盖建议。

Percent 字段同时接受绝对量和百分比比较，合并原先单列的进度百分比与能量百分比。具体配对及适用条件见[配置草案](JSON_PROVIDER_DESIGN.md)。

## 1. 模组与设备

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P0 | module，344 件 MODULE_TAG，含节点，7 种 MODULE_TYPE | tier、module_type、efficiency_pct、performance_pct、quality_pct、temp_{efficiency,performance,quality}_pct、effect1、effect2、effects★、additional_effect、stuck、learning_max_{efficiency,performance,quality} |
| P1 | machine，MACHINE_STATE_TAG、MACHINE_PROGRESS_*、machinery_* | state、progress、target、base_speed、current_speed、efficiency_ratio、performance_ratio、quality_ratio、base_power、drawn_power、received_power、locked_working、target_temp、selected_chem_id |
| P1 | power，PowerHelper 通用电源 | energy、max_energy、bandwidth、recharge |
| P1 | battery，HypertechBatteryHelper 超科技能源单元 | output |
| P1 | turbo，MachineTurboBoosterAdv 涡轮增压器 | charge、charge_rate、ready |
| P1 | converter，CurrentConverterHelper 电流转换器 | on、rate、upgrades |

这四个 Provider 按原生职责划分，可在同一物品上同时生效。实测超科技能源单元和转换器都带 power_source_item，额外分别提供 battery 和 converter 字段。超科技涡轮增压器使用独立充能标签。避免以电量为零判断物品是否属于电池。

effects 合并两个效果槽的 ID，保留 effect1、effect2 和独立说明 additional_effect。参见[集合字段盘点](JSON_PROVIDER_DESIGN.md#set-fields)。

首版 JSON Set 用 values 收集 module:effects，用 enabled 映射 animal:statuses 和 gunmod:slot 的成员 ID。document:permit_tags、recipe:required_machines 和全部领域 Map 由 C# 实现。

模组类型实测为通用、水培、DNA 编辑、蒸发、打印、熔炉、化学。MODULE_EFFECT1_TAG 是效果 ID，不能当百分比。机器供电标志复用 item:powered。专机次期按需补 machine 下的 cage_health、cage_max_health、cage_size、tank_width_upgrades、tank_height_upgrades、stored_kcal、feed_target_pct、auto_blend、butcher_last_count、butcher_last_roe、dna_operation、dna_trait、dna_success、keep_disk。自动屠宰机的年龄、体重上下限和留种配置独立于动物实际属性。

## 2. 养殖

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P0 | animal，57 只老鼠，ANIMAL_ITEM_TAG | species、sex、age、weight、health、max_health、hunger、max_hunger、dead、diseased、mark、pregnant、statuses★、pregnancy_progress、gestation_period、mating_count、max_mating_count、current_fertility、fertility、growth_rate、hunger_rate、immunity、litter_size、litter_variance、longevity |
| P0 | fish，52 条单鱼、4 组卵、2 组鱼苗 | species、stage★、weight★、sex、age、growth_progress、group_count、fertilized、health、hunger、dead、belly_up、meat_diet、industrial_diet、kcal_{eaten,grown,industrial,pellet}、recent_{kcal,industrial,meat}、carcass_kcal、carcass_max_kcal |

- 保留 animal，原生 AnimalSpecies.Rat 表示老鼠，HusbandryHelper.ANIMAL_ITEM_TAG 是动物通用标记。老鼠性别原键拼作 ANIMAL_SEXE_TAG，体重为 float。育种再展开 fertility、growth_rate、hunger_rate、immunity、litter_size、longevity、max_health 各自的 _allele_a、_allele_b、_partner_allele_a、_partner_allele_b。缺失配偶数据不能当零。
- 鱼要联合 FISH_ITEM_TAG、FISH_ROE_TAG、FISH_FRY_TAG。单鱼有罗非鱼 30、阴沟罗非鱼 18、鳗鱼 4。阶段优先验证 AquacultureHelper.GetStage，枚举 Roe/Fry/Juvenile/Adolescent/Adult/Elder。group_count 只读群组。weight★ 调用 AquacultureHelper.GetWeightGrams，群组返回单体标准克重。倒肚和死亡分开。

## 3. 水培与遗传

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P1 | plant，76 件 SEED_ITEM_TAG，另见生长中植株 | plant_id、traits★、genetic_heat、harvest_id、harvest_quantity、water_rate、nutrient_rate、required_nutrient、nutrient_range、contaminant_mult、required_progress、growing、growth_progress、health、perennial_established、taste_pct、taste_text |
| P1 | dna，20 件 DNA_DISK_TAG | trait、rank、uses |
| P0 | berry，40 颗 BERRY_TAG | condition、visual_variant |

traits 从 PlantGeneticsHelper.GetTraits 收集已注册且等级为正的特性 ID，通过 traits Map 按 ID 读取等级，默认成员为 rank，先核对等级含义。DNA 盘要覆盖空盘。荧光莓实测 condition 仅 1、2，不能据此推定成熟顺序。莓种子走 plant。

## 4. 发酵、食品与化学

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P0 | wine，13 个 WINE_CONTAINER_TAG、11 件 WINE_YEAST_TAG | state、fermentation_remaining★、score、quality_tier★、age、age_value_per_day、yeast_power、reusable、illegal、counterfeit★、finished★、extract_per_mille★、contaminant_per_mille★ |
| P1 | food，肉、饲料、食品与饮料 | calories、meat_type、nutrition★、hygiene★、wellbeing★、thirst、alcohol_value、blendable |
| P1 | chem，2 件 CHEMICAL_PRODUCT_TAG，另有注射器、药物 | purity、narcotic_value、injector_model、injector_company、injector_label、injector_color、injector_body、injector_indicator、injector_serial |

酒瓶状态只见 1、2。核对 WineHelper 的 IsFinishedWine、GetWineQualityTier、GetWineExtractPerMille、GetWineContaminantPerMille 和 WINE_COUNTERFEIT_TAG。啤酒等普通酒类按 ALCOHOL_VALUE 读取，不假设有果酿评分。液体量、容量、成分继续用 item 和 part。化学纯度实测 double 99.05，读 int 会得到 0，转 FieldKind.Float 时需测试阈值。注射器异常线索先按鉴定可见性过滤。

## 5. 武器与冶金

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P0 | gun，5 件 ADV_GUN_TAG | caliber、gun_size、suppressed、accuracy、ergonomics、firepower、recoil、reliability、repairability、style，后七项各加 base_ 版本 |
| P1 | gunmod，弹匣、前握把等 WEAPON_MOD_TAG | slot★、accuracy、ergonomics、firepower、recoil、reliability、style，取 MOD_BASE_* |
| P1 | ammo，AMMO_TYPE_TAG、GUN_CALIBER_TAG | ammo_type、caliber，厂商复用 item:manufacturer |
| P2 | ingot，仅程序集确认，库存有 13 件 ORE_TAG，未见锭纯度标签 | purity★、purity_tier★、inconclusive★ |

枪械默认取 GUN_CURRENT_*，基础取 GUN_*，原键拼作 REPAIRBILITY。口径见 10 和 22，先保留原值。枪械配件与机器模组分开。金属锭需补已鉴定、未判定和伪造样本，对照 IngotPurityHelper.GetPurity、GetFakePurity、GetPurityConst 与界面，确定数值和等级映射。默认只读玩家可见结果，避免泄露隐藏真值。不要用矿石或打印机锭加成代替。

## 6. 加工、耗材与凭证

| 优先级 | Provider 与证据 | 建议字段 |
|---|---|---|
| P1 | recipe，17 件 PRINTER_CHIP_TAG，另有进度物品 | output_id、output_count、required_machines★、ingredients★（按 ID 查 count、in_uses）、ingredient_kinds、required_progress、additional_items |
| P1 | usage，7 件 USE_COUNT_ITEM_TAG，另有滤芯、工具 | uses、max_uses、refill_days、refill_progress、transferable、destroy_on_empty、durability、filter_size、cooldown_days |
| P2 | document，武器许可证、手册 | permit_level、permit_count、permit_tags★、book_id、page |
| P1 | 扩展 item，跨品类通用 | bought_price、stolen_value、manufacturer、pinned、custom_named、hidden、not_for_resale、toggle_on、lock_id、lock_status、scanned |

配方按 REQUIRED_ITEM_ID_n 与 REQUIRED_ITEM_COUNT_n 同下标配对，按 REQUIRED_ITEM_IN_USES_n 区分使用次数与件数，兼容单个及多项机器要求。manufacturer 建议最终只注册在 item，弹药复用。物品锁与 inventory:locked 的禁止放入语义分开。文档正文、第三方 MOD 私有配置和 UI 展示数据暂不纳入。

## 实施与验收

1. P0 先做 module、animal、fish、berry、wine、gun。字段归属按标签能力组合，同一物品允许多个 Provider。复用 item:type、tag、feature，避免把所有标签都再包装为布尔字段。
2. 优先读取有效实例状态。区分标签启用位和实际 bool 值。先判断物品适用性，再解释可选状态缺失是否代表 false。无关物品、缺失数值、隐藏属性均读取失败。保留合法的 0。Percent 分母非正时保留原量，比例不可用。
3. 数值支持排序，百分比按 100 × 当前量 / 总量计算，允许超出 100%，Set 做成员匹配，Map 另可按键读取。枚举保留原生 ID 并建值目录与中文译名。age、health、species、state 等重名字段用限定名，如 fish:age 与 animal:age，按[现行规则](JSON_PROVIDER_DESIGN.md)验证裸名选择首个适用者。
4. 首批回归覆盖节点与普通模组、怀孕与死亡老鼠、受精和未受精卵、鱼苗群、莓与种子、酒瓶与普通酒、枪械当前与基础值。P1 再覆盖空盘、电量零、纯度小数、多材料配方。P2 补金属锭鉴定样本。
