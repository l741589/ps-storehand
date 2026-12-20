# 游戏译名探测附表

由 tools/ProbeFieldNames.ps1 生成。运行依赖本机游戏、语言导出和物品样本。仅记录资源与代码证据，采用范围见 [探测报告](FIELD_I18N_AUDIT.md)。

样本游戏版本 1.0.1.5，按 nativeUniqueId 去重后 1671 件，46 种物品类型，579 种启用标签。共检查 11 份语言表。

样本有 46 个类型能找到中文键。按启用标签检查，CONTRABAND 与 CONTRABAND_ITEM_TAG 的命中差异为 0 件。

## 类型及同名标签

中文表中有 64 个 type_ 键，其中 47 个后缀转大写后与样本启用标签同名。未见只表示样本未覆盖。导出缺译仅指本地导出表无文本。

| Mechanic 键 | 中文原文 | 样本类型 | 样本标签 | 导出缺译 |
|---|---|---|---|---|
| type_access_card | 钥匙卡 | 有 | 有 | it, ko, ptBR |
| type_alarm_module | 警报模组 | 未见 | 未见 | it, ko, ptBR |
| type_alcohol | 酒精 | 有 | 有 | it, ko, ptBR |
| type_all_type | 所有类型 | 未见 | 未见 | it, ko, ptBR |
| type_all_type_except_contraband | 除违禁品外的所有类型 | 未见 | 未见 | it, ko, ptBR |
| type_ammunition | 弹药 | 有 | 有 | it, ko, ptBR |
| type_armor | 护甲 | 未见 | 未见 | it, ko, ptBR |
| type_art | 艺术品 | 未见 | 未见 | it, ko, ptBR |
| type_basic_material | 基础材料 | 有 | 有 | it, ko, ptBR |
| type_brevage | 饮料 | 有 | 有 | it, ko, ptBR |
| type_chemical_supplies | 化学用品 | 有 | 有 | it, ko, ptBR |
| type_contraband | 违禁品 | 有 | 有 | it, ko, ptBR |
| type_document | 文档 | 有 | 有 | it, ko, ptBR |
| type_energy_cell | 能量电池 | 有 | 有 | it, ko, ptBR |
| type_evaporator_module | 蒸馏器模组 | 有 | 有 | it, ko, ptBR |
| type_farming_supplies | 农业用品 | 有 | 有 | it, ko, ptBR |
| type_filter | 过滤器 | 有 | 有 | it, ko, ptBR |
| type_firearm | 枪械 | 有 | 有 | it, ko, ptBR |
| type_food | 食物 | 有 | 有 | it, ko, ptBR |
| type_fresh_food | 新鲜食物 | 未见 | 未见 | it, ko, ptBR |
| type_gun_mod | 枪械模组 | 有 | 有 | it, ko, ptBR |
| type_highend | 高端 | 未见 | 未见 | it, ko, ptBR |
| type_household_good | 日用品 | 有 | 有 | it, ko, ptBR |
| type_hydroponic_module | 水培模组 | 有 | 有 | it, ko, ptBR |
| type_junk | 垃圾 | 有 | 有 | it, ko, ptBR |
| type_lottery | 彩票 | 未见 | 未见 | it, ko, ptBR |
| type_lowtech | 低科技 | 有 | 有 | it, ko, ptBR |
| type_luxury_item | 奢侈品 | 有 | 有 | it, ko, ptBR |
| type_machine | 机器 | 有 | 有 | it, ko, ptBR |
| type_makeshift | 简易自制 | 有 | 有 | it, ko, ptBR |
| type_material | 材料 | 有 | 有 | it, ko, ptBR |
| type_medical | 医疗品 | 有 | 有 | it, ko, ptBR |
| type_medical_supplies | 医疗用品 | 未见 | 未见 | it, ko, ptBR |
| type_medical_tool | 医疗工具 | 有 | 有 | it, ko, ptBR |
| type_melee_weapon | 近战武器 | 有 | 有 | it, ko, ptBR |
| type_midline | 中级 | 有 | 有 | it, ko, ptBR |
| type_moddable | 可改装 | 有 | 有 | it, ko, ptBR |
| type_modified_seed | 改良种子 | 有 | 有 | it, ko, ptBR |
| type_module | 模组 | 有 | 有 | it, ko, ptBR |
| type_munition | 军需品 | 有 | 有 | it, ko, ptBR |
| type_narcotic | 麻醉品 | 有 | 有 | it, ko, ptBR |
| type_node | 节点 | 有 | 有 | it, ko, ptBR |
| type_not_for_resale | 非卖品 | 未见 | 有 | it, ko, ptBR |
| type_organ | 器官 | 未见 | 未见 | it, ko, ptBR |
| type_oxygen_supply | 氧气供应 | 未见 | 未见 | it, ko, ptBR |
| type_poison | 毒药 | 有 | 有 | it, ko, ptBR |
| type_printer_module | 打印机模组 | 有 | 有 | it, ko, ptBR |
| type_processed_food | 加工食品 | 有 | 有 | it, ko, ptBR |
| type_rare | 稀有 | 未见 | 未见 | it, ko, ptBR |
| type_refined_material | 精炼材料 | 未见 | 未见 | it, ko, ptBR |
| type_restricted_1 | 一级管制 | 有 | 有 | it, ko, ptBR |
| type_restricted_2 | 二级管制 | 有 | 有 | it, ko, ptBR |
| type_restricted_3 | 三级管制 | 未见 | 未见 | it, ko, ptBR |
| type_security_supply | 安保用品 | 未见 | 未见 | it, ko, ptBR |
| type_seed | 种子 | 有 | 有 | it, ko, ptBR |
| type_storage | 储藏 | 有 | 有 | it, ko, ptBR |
| type_substance | 烟酒类 | 有 | 有 | it, ko, ptBR |
| type_supply_crate | 物资箱 | 未见 | 未见 | it, ko, ptBR |
| type_tool | 工具 | 有 | 有 | it, ko, ptBR |
| type_treat | 零食 | 有 | 有 | it, ko, ptBR |
| type_water | 水 | 有 | 有 | it, ko, ptBR |
| type_water_purification_supply | 净水用品 | 有 | 有 | it, ko, ptBR |
| type_water_ration | 水配给 | 未见 | 未见 | it, ko, ptBR |
| type_weapon | 武器 | 有 | 有 | it, ko, ptBR |

## 特性 ID 与显示键

提取 64 个 ID，共 66 组 ID 与显示键。

提取同一方法内向 set_identifier 直接传入单个字符串常量且引用 item_feature_* 非类别键的候选。多键表示同一方法存在多个译名；同名表示反查会命中多个候选 ID。未包含动态生成的 ID，单一候选仍须按生效语言检查冲突。

| ID | Mechanic 键 | 中文原文 | 反查 | 来源方法 | 导出缺译 |
|---|---|---|---|---|---|
| bargainDiscount | item_feature_bargain_discount | 提供折扣 | 单一候选 | ItemFeatureList.BargainDiscount | it, ko, ptBR |
| bargainMarkup | item_feature_bargain_markup | 抬高售价 | 单一候选 | ItemFeatureList.BargainMarkup | it, ko, ptBR |
| blackmailDiscount | item_feature_blackmail | 敲诈勒索 | 同名 | ItemFeatureList.BlackmailDiscount | it, ko, ptBR |
| blackmailMarkup | item_feature_blackmail | 敲诈勒索 | 同名 | ItemFeatureList.BlackmailMarkup | it, ko, ptBR |
| bargainBuyingDiscount | item_feature_buying_discount_demand | 要求折扣 | 单一候选 | ItemFeatureList.BargainBuyingDiscount | it, ko, ptBR |
| bargainBuyingMarkup | item_feature_buying_markup_offer | 提出加价 | 单一候选 | ItemFeatureList.BargainBuyingMarkup | it, ko, ptBR |
| chilled | item_feature_chilled | 冰镇 | 单一候选 | MachineFridge.CreateChilledFeature | it, ko, ptBR |
| discountedBuy | item_feature_clearance_discount | 清仓折扣 | 同名 | ItemFeatureList.DiscountedBuy | it, ko, ptBR |
| discountedBuy20 | item_feature_clearance_discount | 清仓折扣 | 同名 | ItemFeatureList.DiscountedBuy20 | it, ko, ptBR |
| merchantDiscountBuy | item_feature_clearance_discount | 清仓折扣 | 同名 | ItemFeatureList.MerchantDiscountBuy | it, ko, ptBR |
| discount | item_feature_client_discount | 顾客折扣 | 单一候选 | ItemFeatureList.Discount | it, ko, ptBR |
| contrabandCriticalMarkUp | item_feature_contraband_critical | 高危级违禁品加价 | 单一候选 | ItemFeatureList.ContrabandCriticalMarkUp | it, ko, ptBR |
| contrabandHighMarkUp | item_feature_contraband_high | 高级违禁品加价 | 单一候选 | ItemFeatureList.ContrabandHighMarkUp | it, ko, ptBR |
| contrabandLowMarkUp | item_feature_contraband_low | 低级违禁品加价 | 单一候选 | ItemFeatureList.ContrabandLowMarkUp | it, ko, ptBR |
| contrabandMidMarkUp | item_feature_contraband_mid | 中级违禁品加价 | 单一候选 | ItemFeatureList.ContrabandMidMarkUp | it, ko, ptBR |
| discountBuy15 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountBuy15 | it, ko, ptBR |
| discountedBuy100 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy100 | it, ko, ptBR |
| discountedBuy200 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy200 | it, ko, ptBR |
| discountedBuy25 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy25 | it, ko, ptBR |
| discountedBuy30 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy30 | it, ko, ptBR |
| discountedBuy400 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy400 | it, ko, ptBR |
| discountedBuy50 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedBuy50 | it, ko, ptBR |
| discountedCriticalContraband | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedCriticalContraband | it, ko, ptBR |
| discountedHighContraband | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedHighContraband | it, ko, ptBR |
| discountedLowContraband | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedLowContraband | it, ko, ptBR |
| discountedMidContraband | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountedMidContraband | it, ko, ptBR |
| discountSell50 | item_feature_discount | 折扣 | 同名 | ItemFeatureList.DiscountSell50 | it, ko, ptBR |
| inventorEventPrice | item_feature_discount | 折扣 | 多键 | ItemFeatureList.InventorEventPrice | it, ko, ptBR |
| inventorMarkup | item_feature_discount | 折扣 | 多键 | ItemFeatureList.InventorMarkup | it, ko, ptBR |
| bribeDonation | item_feature_donation | “捐赠” | 单一候选 | ItemFeatureList.Donation | it, ko, ptBR |
| stolenBonusBuyingLow | item_feature_five_finger_i | 顺手牵羊 I | 单一候选 | ItemFeatureList.StolenBonusBuyingLow | it, ko, ptBR |
| stolenBonusBuyingMid | item_feature_five_finger_ii | 顺手牵羊 II | 单一候选 | ItemFeatureList.StolenBonusBuyingMid | it, ko, ptBR |
| stolenBonusBuyingHigh | item_feature_five_finger_iii | 顺手牵羊 III | 单一候选 | ItemFeatureList.StolenBonusBuyingHigh | it, ko, ptBR |
| stolenBonusBuying | item_feature_five_finger_iv | 顺手牵羊 IV | 单一候选 | ItemFeatureList.StolenBonusBuying | it, ko, ptBR |
| frozen | item_feature_frozen | 冷冻 | 单一候选 | MachineFridge.CreateFrozenFeature | it, ko, ptBR |
| confrontSucessDiscount | item_feature_good_inspection_discount | 检查成功降价 | 单一候选 | ItemFeatureList.ConfrontSucessDiscount | it, ko, ptBR |
| iceCold | item_feature_ice_cold | 冰凉 | 单一候选 | MachineFridge.CreateIceColdFeature | it, ko, ptBR |
| moduleStuck | item_feature_module_stuck | 模组卡住 | 单一候选 | ItemFeatureList.ModuleStuckFeature | it, ko, ptBR |
| addictionBuyPenalty | item_feature_negotiation_penalty_addiction | 谈判惩罚（成瘾） | 同名 | ItemFeatureList.AddictionBuyPenalty | it, ko, ptBR |
| addictionSellPenalty | item_feature_negotiation_penalty_addiction | 谈判惩罚（成瘾） | 同名 | ItemFeatureList.AddictionSellPenalty | it, ko, ptBR |
| awfulNegotiatorBuyPenalty | item_feature_negotiation_penalty_awful_negotiator | 议价惩罚（不善议价） | 同名 | ItemFeatureList.AwfulNegotiatorBuyPenalty | it, ko, ptBR |
| awfulNegotiatorSellPenalty | item_feature_negotiation_penalty_awful_negotiator | 议价惩罚（不善议价） | 同名 | ItemFeatureList.AwfulNegotiatorSellPenalty | it, ko, ptBR |
| neuroActivePerfumeBuying | item_feature_neuro_active_perfume | 神经活性香水加成 | 同名 | ItemFeatureList.NeuroActivePerfumeBuying | it, ko, ptBR |
| neuroActivePerfumeSelling | item_feature_neuro_active_perfume | 神经活性香水加成 | 同名 | ItemFeatureList.NeuroActivePerfumeSelling | it, ko, ptBR |
| firstTimeDiscount | item_feature_new_customer_discount | 新客折扣 | 单一候选 | ItemFeatureList.FirstTimeDiscount | it, ko, ptBR |
| pheromonePerfumeBuying | item_feature_pheromone_perfume | 费洛蒙香水加成 | 同名 | ItemFeatureList.PheromonePerfumeBuying | it, ko, ptBR |
| pheromonePerfumeSelling | item_feature_pheromone_perfume | 费洛蒙香水加成 | 同名 | ItemFeatureList.PheromonePerfumeSelling | it, ko, ptBR |
| restrictedLowMarkUp | item_feature_restricted_class_i | I级管制品加价 | 单一候选 | ItemFeatureList.RestrictedLowMarkUp | it, ko, ptBR |
| restrictedMidMarkUp | item_feature_restricted_class_ii | II级管制品加价 | 单一候选 | ItemFeatureList.RestrictedMidMarkUp | it, ko, ptBR |
| restrictedHighMarkUp | item_feature_restricted_class_iii | III级管制品加价 | 单一候选 | ItemFeatureList.RestrictedHighMarkUp | it, ko, ptBR |
| retailMarkUp | item_feature_retail_markup | 零售加价 | 同名 | ItemFeatureList.RetailMarkUp | it, ko, ptBR |
| retailMarkupBuy | item_feature_retail_markup | 零售加价 | 同名 | ItemFeatureList.RetailMarkupBuy | it, ko, ptBR |
| supplierDiscount | item_feature_supplier_discount | 供应商折扣 | 单一候选 | ItemFeatureList.SupplierDiscount | it, ko, ptBR |
| inventorEventPrice | item_feature_supplier_markup | 供货商加价 | 多键 | ItemFeatureList.InventorEventPrice | it, ko, ptBR |
| inventorMarkup | item_feature_supplier_markup | 供货商加价 | 多键 | ItemFeatureList.InventorMarkup | it, ko, ptBR |
| premiumBuy | item_feature_supplier_markup | 供货商加价 | 同名 | ItemFeatureList.PremiumBuy | it, ko, ptBR |
| premiumBuy15 | item_feature_supplier_markup | 供货商加价 | 同名 | ItemFeatureList.PremiumBuy15 | it, ko, ptBR |
| premiumBuyHypertech | item_feature_supplier_markup | 供货商加价 | 同名 | ItemFeatureList.PremiumBuyHypertech | it, ko, ptBR |
| scalperMarkup | item_feature_supplier_markup | 供货商加价 | 同名 | ItemFeatureList.ScalperMarkup | it, ko, ptBR |
| threatenDiscount | item_feature_threaten | 威胁 | 同名 | ItemFeatureList.ThreatenDiscount | it, ko, ptBR |
| threatenMarkup | item_feature_threaten | 威胁 | 同名 | ItemFeatureList.ThreatenMarkup | it, ko, ptBR |
| tips | item_feature_tips | 小费 | 单一候选 | ItemFeatureList.Pourboire | it, ko, ptBR |
| touristTax | item_feature_tourist_tax | 游客税 | 单一候选 | ItemFeatureList.TouristTax | it, ko, ptBR |
| trash_grade | item_feature_trash_grade | 废品级 | 单一候选 | GutterflowPelletHelper.ApplyTrashGrade | it, ko, ptBR |
| varietyBuyerBonus | item_feature_variety_buyer_bonus | 多样化买家加成 | 单一候选 | ItemFeatureList.VarietyBuyerBonus | it, ko, ptBR |
| vendingMachineBonus | item_feature_vending_machine_bonus | 自动售货机加成 | 单一候选 | ItemFeatureList.VendingMachineBonus | it, ko, ptBR |

## 违禁等级

| 数值 | 原始字符串 | 物品数 |
|---|---|---|
| 1 | CONTRABAND_LEVEL_LOW | 26 |
| 2 | CONTRABAND_LEVEL_MID | 30 |
| 3 | CONTRABAND_LEVEL_HIGH | 8 |
| 4 | CONTRABAND_LEVEL_CRITICAL | 8 |
