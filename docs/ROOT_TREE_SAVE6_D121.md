# 当前场景的根 / 栏位 / 标签 / 物品树

> **已废弃（仅供结构参考）**：这是按 itemId 折叠的概览版，且“标签”指 item tags。
> 需要**不折叠的逐物品实例树 + 标签页（tab）**，请用 `tools/roottree/roottree.cmd`；
> 示例输出见 `test-results/roottree-save6-d121/tree.txt`、`items.tsv`、`containers.tsv`。

> 实机：`saveSlot 6`，第 121 天，商店已打烊，`playerLocation=IN_STORE`；MCP `query_items` + `get_item_details` 只读扫描。

> 树按**实际容器链**（`ancestorContainers` 里的 GameItem 祖先）合并同名容器；同名容器合并为一个节点并标 `×N`。

> 标签取 `get_item_details(include_tags=true)` 的全部启用标签；叶节点只显示 `SEMANTIC_TAGS` 里的关键标签，`+N` 表示还有 N 个未显示。

> 口径：`递归件数` 包含容器物品本身；`内部 N 件` 只算该容器下面的物品。`store_closed 默认` 是计划里 store_closed 的 default 列表，不是桥接根枚举。

## 0. 场景与根速览

```text
InventoryScene · store_closed · saveSlot 6 / day 121
├─ inv [24×10] — 1550 件
│  ├─ 超科技储藏区 ×4 (1046)
│  ├─ 生产 ×5 (385)
│  ├─ 走私者暗格（改进） ×2 (31)
│  ├─ 化学师储藏区 ×1 (28)
│  ├─ 背包（大） ×1 (22)
│  ├─ 机器区（扩建） ×2 (14)
│  ├─ 儿童背包 ×1 (4)
│  ├─ 挎包（小） ×1 (2)
│  └─ ……另有 1 个容器
├─ back [18×4] — 3 件
├─ back_counter [18×4] — 0 件
├─ front [18×4] — 0 件
├─ doc [槽 1 格 / 内部 10×10] — 63 件
│  └─ 档案箱 ×1 (62)
├─ showcase [7×5] — 10 件
├─ trash [槽 1 格 / 内部 10×10（升级 17×10）] — 10 件
│  └─ 垃圾桶 ×1 (9)
├─ trashcan [读档后为空] — 0 件
├─ hidden [2×2] — 0 件
├─ afterhours [ground 12×9 / pocket1 1 / backpack 3×3 / pocket2 1] — 0 件
├─ vending_machine [槽 1 格 / 内部 ?] — 33 件
│  └─ 自动售货机 ×1 (32)
└─ vending_fountain [槽 1 格 / 内部 ?] — 2 件
   └─ 自动售水机 ×1 (1)
```

## 0.1 总览图（Mermaid）

```mermaid
flowchart TB
  R_inv["inv<br/>24×10<br/>1550 件"]:::root
  R_back["back<br/>18×4<br/>3 件"]:::root
  R_back_counter["back_counter<br/>18×4<br/>0 件"]:::root
  R_front["front<br/>18×4<br/>0 件"]:::root
  R_doc["doc<br/>槽 1 格 / 内部 10×10<br/>63 件"]:::root
  R_showcase["showcase<br/>7×5<br/>10 件"]:::root
  R_trash["trash<br/>槽 1 格 / 内部 10×10（升级 17×10）<br/>10 件"]:::root
  R_trashcan["trashcan<br/>读档后为空<br/>0 件"]:::root
  R_hidden["hidden<br/>2×2<br/>0 件"]:::root
  R_afterhours["afterhours<br/>ground 12×9 / pocket1 1 / backpack 3×3 / pocket2 1<br/>0 件"]:::root
  R_vending_machine["vending_machine<br/>槽 1 格 / 内部 ?<br/>33 件"]:::root
  R_vending_fountain["vending_fountain<br/>槽 1 格 / 内部 ?<br/>2 件"]:::root
  C_inv_hypertech_bay_0["超科技储藏区<br/>×4 · 1046 件"]
  R_inv --> C_inv_hypertech_bay_0
  C_inv_storage_bay_large_1["生产<br/>×5 · 385 件"]
  R_inv --> C_inv_storage_bay_large_1
  C_inv_smuggler_bay_mod_2["走私者暗格（改进）<br/>×2 · 31 件"]
  R_inv --> C_inv_smuggler_bay_mod_2
  C_inv_storage_bay_chem_3["化学师储藏区<br/>×1 · 28 件"]
  R_inv --> C_inv_storage_bay_chem_3
  C_inv_backpack_large_4["背包（大）<br/>×1 · 22 件"]
  R_inv --> C_inv_backpack_large_4
  C_inv_machine_bay_ext_5["机器区（扩建）<br/>×2 · 14 件"]
  R_inv --> C_inv_machine_bay_ext_5
  C_inv_kids_backpack_6["儿童背包<br/>×1 · 4 件"]
  R_inv --> C_inv_kids_backpack_6
  C_inv_satchel_7["挎包（小）<br/>×1 · 2 件"]
  R_inv --> C_inv_satchel_7
  C_inv_kids_backpack_large_8["儿童背包（大）<br/>×1 · 0 件"]
  R_inv --> C_inv_kids_backpack_large_8
  C_doc_dossier_0["档案箱<br/>×1 · 62 件"]
  R_doc --> C_doc_dossier_0
  C_trash_trashcan_0["垃圾桶<br/>×1 · 9 件"]
  R_trash --> C_trash_trashcan_0
  C_vending_machine_vending_machine_0["自动售货机<br/>×1 · 32 件"]
  R_vending_machine --> C_vending_machine_vending_machine_0
  C_vending_fountain_vending_fountain_0["自动售水机<br/>×1 · 1 件"]
  R_vending_fountain --> C_vending_fountain_vending_fountain_0
  classDef root fill:#dbeafe,stroke:#2563eb,stroke-width:2px;
```

## 1. 根总览

| 根 | 游戏成员 | 类型 / 尺寸 | 直接节点 / 件 | 递归件数 | store_closed 默认 | 说明 |
|---|---|---|---:|---:|---|---|
| `inv` | `invElement` | GameGridInventory 24×10 | 9 / 18 | 1550 | 是 | 随身/背包主网格 |
| `back` | `backInvinvElement` | GameGridInventory 18×4 | 2 / 3 | 3 | 是 | 后仓柜台 |
| `back_counter` | `backInvinvElementCounter` | GameGridInventory 18×4 | 0 / 0 | 0 | 否 | 无窗口；inventor 的 back 临时缓冲 |
| `front` | `frontInvinvElement` | GameGridInventory 18×4 | 0 / 0 | 0 | 否 | 前台；store_closed 默认不含 |
| `doc` | `docInvElement（槽）→ dossier.contentWindow.child` | GameSlotInventory → GameGridInventory 槽 1 格 / 内部 10×10 | 1 / 1 | 63 | 是 | 档案箱家具内部 |
| `showcase` | `showcaseElement` | GameGridInventory 7×5 | 8 / 10 | 10 | 是 | 展示柜 |
| `trash` | `trashInvElement（槽）→ trashcan.contentWindow.child` | GameSlotInventory → GameGridInventory 槽 1 格 / 内部 10×10（升级 17×10） | 1 / 1 | 10 | 是 | 垃圾桶家具内部；不是 trashcanInvElement |
| `trashcan` | `trashcanInvElement` | GameGridInventory（失效引用） 读档后为空 | 0 / 0 | 0 | 否 | 实机为空，不可作为存储/判升级 |
| `hidden` | `hiddenElement` | GameGridInventory 2×2 | 0 / 0 | 0 | 是 | 暗格 |
| `afterhours` | `afterhourWindow` | PixelWindow（4 个面板） ground 12×9 / pocket1 1 / backpack 3×3 / pocket2 1 | 0 / 0 | 0 | 否 | 店内隐藏；当前为空 |
| `vending_machine` | `vendingMachineElement（槽）→ vending_machine.contentWindow.child` | GameSlotInventory → 机器内部 槽 1 格 / 内部 ? | 1 / 1 | 33 | 否 | 商店打烊默认不含 |
| `vending_fountain` | `vendingFountainElement（槽）→ vending_fountain.contentWindow.child` | GameSlotInventory → 机器内部 槽 1 格 / 内部 ? | 1 / 1 | 2 | 否 | 商店打烊默认不含 |

## 2. 树状图（ASCII，按根）

### `inv`

```text
inv  [GameGridInventory 24×10]  — 9 个直接节点 / 18 件, 递归 1550 件
├─ hypertech_bay 超科技储藏区 ×4 uid=184092..  #CONTAINER_TAG #STORAGE +8  (内部 1046 件)  栏位声明: 机器/模组/养殖/净水 +2
│  └─ 栏位: 内部栏  (1046 件)
│     ├─ hydroponic 水培系统 ×8 uid=2880..  #CONTAINER_TAG #MACHINE +22  (内部 177 件)
│     │  └─ 栏位: 内部栏  (177 件)
│     │     ├─ fillerweed 填料草 ×32 [FOOD] #FOOD +42
│     │     ├─ node_medium 节点（中） ×26 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ coffee_bean 正在生长：咖啡豆 ×19 [HOUSEHOLD_GOOD,SEED] #HOUSEHOLD_GOOD +53
│     │     ├─ system_module_quality 质量模组 ×13 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +15
│     │     ├─ system_module_fineness 精炼模组 ×12 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +15
│     │     ├─ postit 水培系统说明 ×8 [DOCUMENT] #DOCUMENT #MACHINE_MANUAL_TAG +2
│     │     ├─ system_module_performance 性能模组 ×8 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ system_module_overclock 超频模组 ×7 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +16
│     │     ├─ water_jug 桶装水 ×7 [WATER] #WATER +43
│     │     ├─ wine_berry 荧光莓 ×7 [FOOD] #FOOD +7
│     │     ├─ energy_credit 能量电池 ×5 [ENERGY_CELL] #ENERGY_CELL #PINNED_TAG +7
│     │     ├─ hydroreed_filter 水培芦苇滤芯 ×4 [FILTER,HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD #FILTER +5
│     │     ├─ dream_cap_seed 正在生长：梦帽菇孢子 ×3 [CONTRABAND,MODIFIED_SEED,SEED] #CONTRABAND_ITEM_TAG #SEED_ITEM_TAG #CONTRABAND #MODIFIED_SEED #SEED +21
│     │     ├─ energy_credit_ext 能量电池（2型） ×3 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ fillerweed_seed 填料草种子 ×3 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +24
│     │     ├─ kotton_seed 韧棉种子 ×3 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +19
│     │     ├─ nutrifruit_seed 营养果种子 ×3 [SEED] #SEED_ITEM_TAG #SEED +20
│     │     ├─ hydroreed_seed 正在生长：水培芦苇种子 ×2 [SEED] #SEED_ITEM_TAG #SEED +21
│     │     ├─ intake_hopper #8 ×2  #CUSTOM_NAME_TAG #PINNED_TAG +11
│     │     ├─ system_module_efficiancy 效率模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ system_uncapped_neural_core 神经核心模组（无限制） ×2 [CONTRABAND,MODULE] #CONTRABAND_ITEM_TAG #MODULE_TAG #SHIP_MODULE_TAG #CONTRABAND +11
│     │     ├─ bloomberry_seed 正在生长：荧光莓种子 ×1 [SEED] #SEED_ITEM_TAG #SEED +23
│     │     ├─ farm_module_hydroreed_filter 水培芦苇滤芯模组 ×1 [HYDROPONIC_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ farm_module_kotton_loom 韧棉自动织造水培模组 ×1 [HYDROPONIC_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ farm_module_smuggler 水培走私模组 ×1 [HYDROPONIC_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ system_module_eco 环保模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +14
│     │     └─ water_tank 储水罐 ×1 [WATER] #WATER +45
│     ├─ water_tablet_container 一瓶净水药片 ×16 uid=259780..  #HOUSEHOLD_GOOD #PRE_CONTAINER_TAG +5  (内部 134 件)
│     │  └─ 栏位: 内部栏  (134 件)
│     │     └─ water_tablet 净水药片 ×134 [HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD +43
│     ├─ recharger 充能器 ×18 uid=4136..  #CONTAINER_TAG #MACHINE +4  (内部 69 件)
│     │  └─ 栏位: 内部栏  (69 件)
│     │     ├─ energy_credit 能量电池 ×52 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ energy_credit_ext 能量电池（2型） ×15 [ENERGY_CELL] #ENERGY_CELL +7
│     │     └─ energy_credit_breeder 自充电能量电池 ×2 [ENERGY_CELL] #ENERGY_CELL +9
│     ├─ ras 循环水养殖系统 ×3 uid=223825..  #MACHINE #PINNED_TAG +14  (内部 69 件)
│     │  └─ 栏位: 内部栏  (69 件)
│     │     ├─ auto_butcher 自动屠宰机 ×3 uid=226166..  #MACHINE +31  (内部 12 件)
│     │     │  └─ 栏位: 内部栏  (12 件)
│     │     │     ├─ tilapia 罗非鱼 ×8   +21
│     │     │     └─ gutter_tilapia 阴沟罗非鱼 ×4   +20
│     │     ├─ tilapia 罗非鱼 ×22   +17
│     │     ├─ gutter_tilapia 阴沟罗非鱼 ×14   +16
│     │     ├─ eel 鳗鱼 ×4   +17
│     │     ├─ livestock_feed_dispenser 牲畜饲料分配器 ×3 [MACHINE] #MACHINE +12
│     │     ├─ ras_water_tank 循环水养殖系统水箱 ×3 [WATER] #WATER +44
│     │     ├─ energy_credit_breeder 自充电能量电池 ×2 [ENERGY_CELL] #ENERGY_CELL +9
│     │     ├─ gutter_tilapia_roe 阴沟罗非鱼卵（受精） ×2 [FOOD] #FOOD +10
│     │     ├─ water_filter_adv 高级滤水器 ×2 [FILTER,HOUSEHOLD_GOOD,LUXURY_ITEM] #LUXURY_ITEM #HOUSEHOLD_GOOD #FILTER +7
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +6
│     │     └─ tilapia_roe 罗非鱼卵（受精） ×1   +10
│     ├─ animal_cage 育婴 ×4 uid=215573..  #CONTAINER_TAG #CUSTOM_NAME_TAG #PINNED_TAG +8  (内部 58 件)
│     │  └─ 栏位: 内部栏  (58 件)
│     │     ├─ auto_butcher 自动屠宰机 ×4 uid=247618..  #MACHINE +31  (内部 2 件)
│     │     │  └─ 栏位: 内部栏  (2 件)
│     │     │     └─ rat 老鼠 ×2  #ANIMAL_ITEM_TAG +52
│     │     ├─ rat 老鼠 ×45  #ANIMAL_ITEM_TAG #CUSTOM_NAME_TAG +56
│     │     ├─ livestock_feed_dispenser 牲畜饲料分配器 ×4 [MACHINE] #MACHINE +8
│     │     └─ vacuum_robot 清洁机器人 ×3   +5
│     ├─ wine_rack 催陈器 ×2 uid=28266..  #CONTAINER_TAG #MACHINE +14  (内部 34 件)
│     │  └─ 栏位: 内部栏  (34 件)
│     │     ├─ wine_bottle 荧光莓果酿 ×12 [ALCOHOL,LUXURY_ITEM,SUBSTANCE] #LUXURY_ITEM +50
│     │     ├─ system_module_efficiancy 效率模组 ×6 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     │     ├─ system_module_performance 性能模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +14
│     │     ├─ node_medium 节点（中） ×2 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ postit 催陈器说明 ×2 [DOCUMENT] #DOCUMENT #MACHINE_MANUAL_TAG +2
│     │     ├─ system_module_overclock 超频模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ system_module_quality 质量模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +6
│     │     ├─ energy_credit_hyp 超科技能源单元 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     │     ├─ system_module_fineness 精炼模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     └─ system_uncapped_neural_core 神经核心模组（无限制） ×1 [CONTRABAND,MODULE] #CONTRABAND_ITEM_TAG #MODULE_TAG #SHIP_MODULE_TAG #CONTRABAND +11
│     ├─ plant_dna_manipulator DNA编辑器 ×2 uid=20383..  #CONTAINER_TAG #MACHINE +28  (内部 30 件)
│     │  └─ 栏位: 内部栏  (30 件)
│     │     ├─ node_medium 节点（中） ×12 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ system_module_fineness 精炼模组 ×3 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ dna_manipulator_module_stabilizer 基因稳定模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ energy_credit_ext 能量电池（2型） ×2 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ plant_dna_disk 难以下咽 ×2  #CUSTOM_NAME_TAG +9
│     │     ├─ postit DNA编辑器说明 ×2 [DOCUMENT] #DOCUMENT #MACHINE_MANUAL_TAG +2
│     │     ├─ system_module_overclock 超频模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +10
│     │     ├─ fillerweed_seed 填料草种子 ×1 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +25
│     │     ├─ hydroreed_seed 水培芦苇种子 ×1 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +18
│     │     ├─ system_module_performance 性能模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +10
│     │     ├─ system_module_quality 质量模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     │     └─ system_uncapped_neural_core 神经核心模组（无限制） ×1 [CONTRABAND,MODULE] #CONTRABAND_ITEM_TAG #MODULE_TAG #SHIP_MODULE_TAG #CONTRABAND +11
│     ├─ desequencer 密码解序器 ×2 uid=79233..  #CONTAINER_TAG #MACHINE #CONTRABAND_ITEM_TAG #CONTRABAND +22  (内部 24 件)
│     │  └─ 栏位: 内部栏  (24 件)
│     │     ├─ system_module_efficiancy 效率模组 ×8 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     │     ├─ node_medium 节点（中） ×6 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ blank_keycard 一次性钥匙卡（空白） ×2 [ACCESS_CARD] #ACCESS_CARD +2
│     │     ├─ crypto_module_cmd 密码解序器芯片（指挥） ×2 [CONTRABAND] #CONTRABAND_ITEM_TAG #CONTRABAND +8
│     │     ├─ system_module_overclock 超频模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +6
│     │     ├─ energy_credit_ext 能量电池（2型） ×1 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ system_module_eco 环保模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     └─ system_module_performance 性能模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     ├─ printer 3D打印机 ×2 uid=313062..  #CONTAINER_TAG #MACHINE +24  (内部 22 件)
│     │  └─ 栏位: 内部栏  (22 件)
│     │     ├─ combat_knife 战斗匕首 ×5 [MELEE_WEAPON,WEAPON] #WEAPON #MELEE_WEAPON +2
│     │     ├─ system_module_efficiancy 效率模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     │     ├─ postit 3D打印机说明 ×2 [DOCUMENT] #DOCUMENT +2
│     │     ├─ system_module_overclock 超频模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +14
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +6
│     │     ├─ energy_credit_breeder 自充电能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     │     ├─ node_medium 节点（中） ×1 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ printed_gun “解放者”3D打印手枪 ×1 [FIREARM,MAKESHIFT,MODDABLE] #WEAPON +24
│     │     ├─ printer_chip_combat_knife 3D打印机芯片（战斗匕首×5） ×1   +14
│     │     ├─ printer_chip_pistol .22手枪3D打印机芯片 ×1   +11
│     │     ├─ printer_module_metal 金属打印模组 ×1 [MODULE,PRINTER_MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ printer_plastic 3D打印耗材 ×1 [BASIC_MATERIAL,MATERIAL] #MATERIAL +4
│     │     └─ system_module_performance 性能模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +10
│     ├─ furnace 熔炉 ×2 uid=3814..  #CONTAINER_TAG #MACHINE +12  (内部 21 件)
│     │  └─ 栏位: 内部栏  (21 件)
│     │     ├─ system_module_efficiancy 效率模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ system_module_eco 环保模组 ×3 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ advanced_flux_agent 助熔剂（高级） ×2 [MATERIAL] #MATERIAL +4
│     │     ├─ furnace_module_blast 熔炉模组（高炉） ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ node_medium 节点（中） ×2 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ outlet_hopper #2 ×2  #CUSTOM_NAME_TAG +5
│     │     ├─ postit 使用说明：熔炉 ×2 [DOCUMENT] #DOCUMENT +2
│     │     ├─ common_ore 金属矿石 ×1 [BASIC_MATERIAL,MATERIAL] #MATERIAL +4
│     │     ├─ energy_credit_ext 能量电池（2型） ×1 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ energy_credit_hyp 超科技能源单元 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     │     └─ furnace_module_junk 熔炉模组（垃圾处理） ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     ├─ water_purifier 净水器 ×2 uid=995..  #CONTAINER_TAG #MACHINE #PINNED_TAG +14  (内部 20 件)
│     │  └─ 栏位: 内部栏  (20 件)
│     │     ├─ system_module_performance 性能模组 ×6 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ system_module_overclock 超频模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +15
│     │     ├─ node_medium 节点（中） ×2 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ postit 净水器说明 ×2 [DOCUMENT] #DOCUMENT +2
│     │     ├─ system_module_quality 质量模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ water_jug 桶装水 ×2 [WATER] #WATER +43
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +7
│     │     └─ energy_credit_breeder 自充电能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     ├─ mirage_projector 幻影投影仪 ×1 uid=7963  #MACHINE +14  (内部 15 件)
│     │  └─ 栏位: 内部栏  (15 件)
│     │     ├─ node_medium 节点（中） ×8 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ system_module_efficiancy 效率模组 ×3 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +7
│     │     ├─ postit 使用说明：投影仪 ×1 [DOCUMENT] #DOCUMENT +2
│     │     ├─ system_module_eco 环保模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     └─ system_uncapped_neural_core 神经核心模组（无限制） ×1 [CONTRABAND,MODULE] #CONTRABAND_ITEM_TAG #MODULE_TAG #SHIP_MODULE_TAG #CONTRABAND +11
│     ├─ moisture_farm 水分收集器 ×1 uid=1986  #CONTAINER_TAG #MACHINE +12  (内部 15 件)
│     │  └─ 栏位: 内部栏  (15 件)
│     │     ├─ node_medium 节点（中） ×7 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ system_module_overclock 超频模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ system_module_performance 性能模组 ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     ├─ energy_credit_breeder 自充电能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     │     ├─ postit 使用说明：水分收集器 ×1 [DOCUMENT] #DOCUMENT +2
│     │     ├─ system_uncapped_neural_core 神经核心模组（无限制） ×1 [CONTRABAND,MODULE] #CONTRABAND_ITEM_TAG #MODULE_TAG #SHIP_MODULE_TAG #CONTRABAND +11
│     │     └─ water_tank 纯水 ×1 [WATER] #WATER #CUSTOM_NAME_TAG #PINNED_TAG +47
│     ├─ evaporator 蒸发器 ×1 uid=5699  #CONTAINER_TAG #MACHINE +10  (内部 11 件)
│     │  └─ 栏位: 内部栏  (11 件)
│     │     ├─ node_medium 节点（中） ×6 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     │     ├─ water_jug 桶装水 ×2 [HOUSEHOLD_GOOD,WATER] #WATER #HOUSEHOLD_GOOD +45
│     │     ├─ energy_credit_breeder 自充电能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     │     ├─ evaporator_module_solvent_recovery 蒸发器溶剂回收模组 ×1 [EVAPORATOR_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     │     └─ postit 蒸发器说明 ×1 [DOCUMENT] #DOCUMENT +2
│     ├─ water_pitcher 棉 ×5 uid=631..  #WATER #HOUSEHOLD_GOOD #CUSTOM_NAME_TAG +48  (内部 5 件)
│     │  └─ 栏位: 内部栏  (5 件)
│     │     ├─ water_filter_adv 高级滤水器 ×3 [FILTER,HOUSEHOLD_GOOD,LUXURY_ITEM] #STOLEN_TAG #LUXURY_ITEM #HOUSEHOLD_GOOD #FILTER +7
│     │     └─ kotton_fabric 韧棉织物 ×2 [FILTER,FOOD,MATERIAL] #FOOD #MATERIAL #FILTER +7
│     ├─ fridge 冰箱 ×2 uid=1932..  #CONTAINER_TAG #MACHINE #FRIDGE_TAG +13  (内部 6 件)
│     │  └─ 栏位: 内部栏  (6 件)
│     │     ├─ red_beer 红魔鬼啤酒 ×4 [ALCOHOL,BREVAGE,SUBSTANCE]  +7
│     │     └─ energy_credit 能量电池 ×2 [ENERGY_CELL] #ENERGY_CELL +7
│     ├─ blender 搅拌机 ×1 uid=5697  #CONTAINER_TAG #MACHINE +2  (内部 5 件)
│     │  └─ 栏位: 内部栏  (5 件)
│     │     ├─ chem_module 化学设备模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     └─ water_jug 桶装水 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +43
│     ├─ chem_finisher 化学制剂成型机 ×1 uid=5702  #CONTAINER_TAG #MACHINE +3  (内部 5 件)
│     │  └─ 栏位: 内部栏  (5 件)
│     │     ├─ chem_module 化学设备模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     └─ water_jug 梦尘 ×1 [WATER] #WATER #CUSTOM_NAME_TAG +46
│     ├─ heating_plate 加热板 ×1 uid=5698  #CONTAINER_TAG #MACHINE +6  (内部 5 件)
│     │  └─ 栏位: 内部栏  (5 件)
│     │     ├─ chem_module 化学设备模组 ×4 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     │     └─ water_tank 储水罐 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +47
│     ├─ mouse_trap 捕鼠夹 ×2 uid=648..  #CONTAINER_TAG +3  (内部 2 件)
│     │  └─ 栏位: 内部栏  (2 件)
│     │     └─ processed_cheese 合成奶酪 ×2 [FOOD,PROCESSED_FOOD] #FOOD +9
│     ├─ bottle_printer 水瓶打印机 ×1 uid=698  #CONTAINER_TAG #PINNED_TAG +5  (内部 1 件)
│     │  └─ 栏位: 内部栏  (1 件)
│     │     └─ energy_credit_hyp 超科技能源单元 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     ├─ water_filter 滤水器 ×36 [FILTER,HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD #FILTER +9
│     ├─ system_module_quality 质量模组 ×32 [MODULE] #STOLEN_TAG #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ powerblock 能量阵列 ×29 [MACHINE] #MACHINE +3
│     ├─ system_module_performance 性能模组 ×29 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +14
│     ├─ kotton_fabric 韧棉织物 ×28 [FILTER,FOOD,MATERIAL] #FOOD #MATERIAL #FILTER +7
│     ├─ system_module_efficiancy 效率模组 ×25 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     ├─ system_module_eco 环保模组 ×14 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ system_module_fineness 精炼模组 ×13 [MODULE] #STOLEN_TAG #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ hydroreed_filter 水培芦苇滤芯 ×11 [FILTER,HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD #FILTER +5
│     ├─ water_filter_adv 高级滤水器 ×6 [FILTER,HOUSEHOLD_GOOD,LUXURY_ITEM] #STOLEN_TAG #LUXURY_ITEM #HOUSEHOLD_GOOD #FILTER +7
│     ├─ system_module_overclock 超频模组 ×4 [MODULE] #STOLEN_TAG #MODULE_TAG #SHIP_MODULE_TAG +16
│     ├─ water_tank 储水罐 ×4 [HOUSEHOLD_GOOD,WATER] #WATER #HOUSEHOLD_GOOD #CUSTOM_NAME_TAG #PINNED_TAG +48
│     ├─ intake_hopper #9 ×2  #CUSTOM_NAME_TAG #PINNED_TAG +11
│     ├─ outlet_hopper #7 ×2  #CUSTOM_NAME_TAG #PINNED_TAG +5
│     ├─ serum_green 牲畜免疫血清 ×2   +10
│     ├─ energy_credit 能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +6
│     ├─ energy_credit_hyp 超科技能源单元 ×1 [ENERGY_CELL] #ENERGY_CELL +9
│     ├─ serum_red 牲畜类固醇血清 ×1   +10
│     └─ storage_coordinator 储物协调器 ×1 [MACHINE] #MACHINE +5
├─ storage_bay_large 生产 ×5 uid=2864..  #CONTAINER_TAG #STORAGE #CUSTOM_NAME_TAG #PINNED_TAG +12  (内部 385 件)  栏位声明: 材料/矿石/酿酒/农业 +9
│  └─ 栏位: 内部栏  (385 件)
│     ├─ water_test_container 水质检测试剂盒 ×2 uid=484498..  #HOUSEHOLD_GOOD #PRE_CONTAINER_TAG +5  (内部 20 件)
│     │  └─ 栏位: 内部栏  (20 件)
│     │     └─ water_test_strip 水质检测试纸 ×20 [HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD +5
│     ├─ nutrifruit_seed_packet 一包营养果种子 ×4 uid=6054..  #CONTAINER_TAG #SEED +5  (内部 11 件)
│     │  └─ 栏位: 内部栏  (11 件)
│     │     ├─ fillerweed_seed 填料草种子 ×5 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +24
│     │     ├─ hydroreed_seed 水培芦苇种子 ×3 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED #PINNED_TAG +18
│     │     └─ kotton_seed 韧棉种子 ×3 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +20
│     ├─ water_pitcher 水罐 ×2 uid=484520..  #WATER #HOUSEHOLD_GOOD +46  (空)
│     ├─ node_medium 节点（中） ×30 [NODE] #MODULE_TAG #SHIP_MODULE_TAG #NODE +13
│     ├─ wine_berry 荧光莓 ×26 [FOOD] #FOOD +7
│     ├─ plant_dna_disk DNA数据盘 ×18  #CUSTOM_NAME_TAG #PINNED_TAG +9
│     ├─ module_bay_expansion_kit 模组舱扩建套件 ×15 [TOOL] #TOOL +2
│     ├─ toilet_paper 一卷厕纸 ×13 [HOUSEHOLD_GOOD] #STOLEN_TAG #HOUSEHOLD_GOOD +3
│     ├─ common_ore 金属矿石 ×12 [BASIC_MATERIAL,MATERIAL] #MATERIAL +4
│     ├─ current_converter 电流转换器 ×12 [TOOL] #TOOL +11
│     ├─ heavy_pistol_ammo 10毫米弹药 ×10 [AMMUNITION,RESTRICTED_1]  +7
│     ├─ combat_knife 战斗匕首 ×8 [MELEE_WEAPON,WEAPON] #WEAPON #MELEE_WEAPON +2
│     ├─ nutrifruit 营养果 ×8 [FOOD] #FOOD +45
│     ├─ toothpaste 一支牙膏 ×8 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +3
│     ├─ energy_drink 能量饮料 ×7 [BREVAGE,FOOD,TREAT] #FOOD +12
│     ├─ fillerweed_seed 填料草种子 ×7 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +25
│     ├─ shampoo 一瓶四合一洗涤剂 ×7 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +3
│     ├─ hydroreed_seed 水培芦苇种子 ×6 [SEED] #SEED_ITEM_TAG #SEED +17
│     ├─ box_tampon 一盒帕克斯卫生棉条 ×5 [HOUSEHOLD_GOOD,LUXURY_ITEM] #STOLEN_TAG #LUXURY_ITEM #HOUSEHOLD_GOOD +10
│     ├─ common_electronic 电子元件（普通） ×5 [MATERIAL] #MATERIAL +5
│     ├─ heavy_pistol_ammo_p 10毫米弹药（穿甲弹） ×5 [AMMUNITION,RESTRICTED_2]  +7
│     ├─ kotton_seed 韧棉种子 ×5 [SEED] #SEED_ITEM_TAG #SEED +19
│     ├─ pink_injector 奥克西莫注射器 ×5 [MEDICAL,NARCOTIC,SUBSTANCE] #STOLEN_TAG #MEDICAL +10
│     ├─ processed_juice 代糖果汁 ×5 [BREVAGE,FOOD,PROCESSED_FOOD] #FOOD +5
│     ├─ processed_meat “泥炭”合成肉 ×5 [FOOD,PROCESSED_FOOD] #STOLEN_TAG #FOOD +8
│     ├─ processed_milk 碳酸代乳 ×5 [BREVAGE,FOOD,PROCESSED_FOOD] #FOOD +5
│     ├─ bloomberry_seed 荧光莓种子 ×4 [SEED] #SEED_ITEM_TAG #SEED +18
│     ├─ scrap_metal 废金属 ×4 [BASIC_MATERIAL,JUNK,MATERIAL] #MATERIAL +5
│     ├─ smoke_grenade 烟雾弹 ×4 [CONTRABAND,MUNITION,WEAPON] #CONTRABAND_ITEM_TAG #WEAPON #CONTRABAND +6
│     ├─ wine_yeast 酵母 ×4 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +4
│     ├─ wine_yeast_red 合成酵母 ×4 [CONTRABAND,HOUSEHOLD_GOOD] #CONTRABAND_ITEM_TAG #HOUSEHOLD_GOOD #CONTRABAND +6
│     ├─ heavy_pistol_ammo_nl 10毫米弹药（非致命） ×3 [AMMUNITION]  +6
│     ├─ large_purple_injector 免疫宁注射器 ×3 [MEDICAL] #STOLEN_TAG #MEDICAL #CUSTOM_NAME_TAG +17
│     ├─ printer_plastic 3D打印耗材 ×3 [BASIC_MATERIAL,MATERIAL] #MATERIAL +4
│     ├─ processed_cheese 合成奶酪 ×3 [FOOD,PROCESSED_FOOD] #FOOD +10
│     ├─ raw_meat 生肉（标准） ×3 [FOOD,LUXURY_ITEM] #LUXURY_ITEM #FOOD +6
│     ├─ unlicensed_phagimycin_pill 无证噬菌霉素片 ×3 [CONTRABAND,MEDICAL] #CONTRABAND_ITEM_TAG #MEDICAL #CONTRABAND +4
│     ├─ wire 线缆 ×3 [BASIC_MATERIAL,MATERIAL] #MATERIAL +3
│     ├─ bottled_water_premium 瓶装泉水 ×2 [LUXURY_ITEM,WATER] #LUXURY_ITEM #WATER +3
│     ├─ crypto_module_eng 密码解序器芯片（工程） ×2 [CONTRABAND] #CONTRABAND_ITEM_TAG #CONTRABAND +7
│     ├─ dream_dust 一小瓶“梦尘” ×2 [CONTRABAND,MEDICAL,NARCOTIC] #CONTRABAND_ITEM_TAG #MEDICAL #CONTRABAND +47
│     ├─ fanta_pill 芬太片 ×2 [CONTRABAND,MEDICAL,NARCOTIC] #CONTRABAND_ITEM_TAG #MEDICAL #CONTRABAND +47
│     ├─ furnace_module_blast 熔炉模组（高炉） ×2 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +10
│     ├─ handmade_pistol “巢火”紧凑型手枪 ×2 [FIREARM,LOWTECH,MODDABLE] #WEAPON +25
│     ├─ intake_hopper #3 ×2  #CUSTOM_NAME_TAG +11
│     ├─ kitchen_knife 厨刀 ×2 [HOUSEHOLD_GOOD,MELEE_WEAPON,WEAPON] #HOUSEHOLD_GOOD #WEAPON #MELEE_WEAPON +2
│     ├─ nuts_metal 金属螺丝 ×2 [MATERIAL] #MATERIAL +4
│     ├─ outlet_hopper #12 ×2  #CUSTOM_NAME_TAG #PINNED_TAG +5
│     ├─ pack_condom 一盒瑞克斯避孕套 ×2 [HOUSEHOLD_GOOD] #STOLEN_TAG #HOUSEHOLD_GOOD +10
│     ├─ printer_module_melee_batch 近战武器批量打印模组 ×2 [MODULE,PRINTER_MODULE] #MODULE_TAG #SHIP_MODULE_TAG +13
│     ├─ small_pistol_ammo .22 SR弹药 ×2 [AMMUNITION,RESTRICTED_1]  +7
│     ├─ small_pistol_ammo_p .22 SR弹药（穿甲） ×2 [AMMUNITION,RESTRICTED_2]  +7
│     ├─ stun_gun “脉冲卫士”电击枪 ×2 [MIDLINE,WEAPON] #WEAPON +4
│     ├─ topical_bandage_item 外用药膏绷带 ×2 [MEDICAL] #MEDICAL +3
│     ├─ water_filter 滤水器 ×2 [FILTER,HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD #FILTER +8
│     ├─ wine_superyeast 超级酵母 ×2 [HOUSEHOLD_GOOD] #STOLEN_TAG #HOUSEHOLD_GOOD +5
│     ├─ crowbar 撬棍 ×1 [MELEE_WEAPON,TOOL,WEAPON] #TOOL #WEAPON #MELEE_WEAPON +1
│     ├─ crypto_module_med 密码解序器芯片（医疗） ×1 [CONTRABAND] #CONTRABAND_ITEM_TAG #CONTRABAND +7
│     ├─ crypto_module_sec 密码解序器芯片（治安） ×1 [CONTRABAND] #CONTRABAND_ITEM_TAG #CONTRABAND +7
│     ├─ crypto_module_ser 密码解序器芯片（服务） ×1 [CONTRABAND] #CONTRABAND_ITEM_TAG #CONTRABAND +7
│     ├─ dna_manipulator_module_negative_filter 负面特性筛选模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     ├─ dna_manipulator_module_positive_filter 正面特性筛选模组 ×1 [MODULE] #MODULE_TAG #SHIP_MODULE_TAG +11
│     ├─ dream_cap_seed 梦帽菇孢子 ×1 [CONTRABAND,SEED] #CONTRABAND_ITEM_TAG #SEED_ITEM_TAG #CONTRABAND #SEED +18
│     ├─ evaporator_module_solvent_recovery 蒸发器溶剂回收模组 ×1 [EVAPORATOR_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ farm_module_kotton_loom 韧棉自动织造水培模组 ×1 [HYDROPONIC_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ farm_module_smuggler 水培走私模组 ×1 [HYDROPONIC_MODULE,MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ flashbang_grenade 闪光弹 ×1 [CONTRABAND,MUNITION,WEAPON] #CONTRABAND_ITEM_TAG #WEAPON #CONTRABAND +6
│     ├─ flux_agent 助熔剂（基础） ×1 [MATERIAL] #MATERIAL +3
│     ├─ gene_scanner 基因扫描仪 ×1 [TOOL] #TOOL +3
│     ├─ glock_receiver 哨兵3型。 ×1 [FIREARM,MIDLINE,MODDABLE] #WEAPON +24
│     ├─ grip 前握把 ×1 [GUN_MOD]  +17
│     ├─ kitchen_cleaver 切肉刀 ×1 [HOUSEHOLD_GOOD,MELEE_WEAPON,WEAPON] #HOUSEHOLD_GOOD #WEAPON #MELEE_WEAPON +4
│     ├─ mag_10mm_smg 10毫米冲锋枪弹匣 ×1 [GUN_MOD]  +18
│     ├─ mag_10mm_smg_high 大容量10毫米冲锋枪弹匣 ×1 [GUN_MOD]  +18
│     ├─ mind_reprogrammer 心智重编程器 ×1 [TOOL] #TOOL +7
│     ├─ portable_water_purifier 海德拉科技微型净水器 ×1 [HOUSEHOLD_GOOD,LUXURY_ITEM,WATER_PURIFICATION_SUPPLY] #STOLEN_TAG #LUXURY_ITEM #HOUSEHOLD_GOOD +7
│     ├─ printed_gun “解放者”3D打印手枪 ×1 [FIREARM,MAKESHIFT,MODDABLE] #WEAPON +24
│     ├─ printer_chip_10_mag 3D打印机芯片（x2 10毫米弹匣） ×1   +13
│     ├─ printer_chip_10_mag_high 3D打印机芯片（x1 大容量10毫米弹匣） ×1   +13
│     ├─ printer_chip_22_mag 3D打印机芯片（x2 .22弹匣） ×1   +12
│     ├─ printer_chip_box_cutter 3D打印机芯片（美工刀×3） ×1   +15
│     ├─ printer_chip_hatchet 3D打印机芯片（短柄斧×4） ×1   +15
│     ├─ printer_chip_heavy_handmade_pistol_frame 3D打印机芯片（“铁铸10”手枪框架） ×1   +18
│     ├─ printer_chip_internal_springs_improved 3D打印机芯片（改良内部弹簧组×4） ×1   +12
│     ├─ printer_chip_kitchen_cleaver 3D打印机芯片（切肉刀×4） ×1   +15
│     ├─ printer_chip_kitchen_knife 3D打印机芯片（厨刀×4） ×1   +15
│     ├─ printer_chip_laser_sight 3D打印机芯片（x2 激光瞄准器） ×1   +14
│     ├─ printer_chip_makeshift_rds 3D打印机芯片（x4 简易红点瞄准镜） ×1   +14
│     ├─ printer_chip_makeshift_toy_laser 3D打印机芯片（x4 玩具激光笔） ×1   +14
│     ├─ printer_chip_rds 3D打印机芯片（x2 红点瞄准镜） ×1   +14
│     ├─ printer_chip_silencer 3D打印机芯片（x2 消音器） ×1   +12
│     ├─ printer_chip_small_bottle 3D打印机芯片（x6 小塑料瓶） ×1   +12
│     ├─ printer_module_cnc 计算机数控模组 ×1 [MODULE,PRINTER_MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ printer_module_metal 金属打印模组 ×1 [MODULE,PRINTER_MODULE] #MODULE_TAG #SHIP_MODULE_TAG +12
│     ├─ skincare_cream “永恒”焕活精华液 ×1 [LUXURY_ITEM] #STOLEN_TAG #LUXURY_ITEM +4
│     ├─ wine_bottle 酒瓶 ×1   +46
│     ├─ wine_yeast_infinite 酵母生物反应器 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +5
│     └─ zyanide_pill 山奈德片 ×1 [CONTRABAND,POISON] #CONTRABAND_ITEM_TAG #CONTRABAND +47
├─ smuggler_bay_mod 走私者暗格（改进） ×2 uid=5755..  #CONTAINER_TAG #STORAGE +5  (内部 31 件)
│  └─ 栏位: smuggler_bay  (31 件)
│     ├─ sec_keycard 一次性钥匙卡（治安） ×11 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #STOLEN_TAG #ACCESS_CARD #CONTRABAND +4
│     ├─ ser_keycard 一次性钥匙卡（服务） ×11 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #STOLEN_TAG #ACCESS_CARD #CONTRABAND +4
│     ├─ cmd_keycard 一次性钥匙卡（指挥） ×3 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #ACCESS_CARD #CONTRABAND +2
│     ├─ eng_keycard 一次性钥匙卡（工程） ×3 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #ACCESS_CARD #CONTRABAND +2
│     └─ med_keycard 一次性钥匙卡（医疗） ×3 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #STOLEN_TAG #ACCESS_CARD #CONTRABAND +4
├─ storage_bay_chem 化学师储藏区 ×1 uid=6606  #CONTAINER_TAG #STORAGE #PINNED_TAG +9  (内部 28 件)  栏位声明: 化学/成品/原材料/废料 +1
│  └─ 栏位: 内部栏  (28 件)
│     ├─ water_jug 蒸馏水 ×10 [HOUSEHOLD_GOOD,WATER] #WATER #HOUSEHOLD_GOOD #CUSTOM_NAME_TAG #PINNED_TAG +46
│     ├─ water_tank 酒精 ×10 [HOUSEHOLD_GOOD,WATER] #WATER #HOUSEHOLD_GOOD #CUSTOM_NAME_TAG #PINNED_TAG +47
│     ├─ 100ml_cylinder 100毫升量筒 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +43
│     ├─ 1ml_dropper 1毫升滴管 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +44
│     ├─ 25ml_cylinder 25毫升量筒 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +43
│     ├─ 50ml_cylinder 50毫升量筒 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +44
│     ├─ 5ml_dropper 5毫升滴管 ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +44
│     ├─ common_chemical 化学用品（普通） ×1 [CHEMICAL_SUPPLIES]  +2
│     ├─ large_bottled_water 未提纯  脂合剂 ×1 [WATER] #WATER #CUSTOM_NAME_TAG +44
│     └─ mini_bottle 瓶装水（微型） ×1 [HOUSEHOLD_GOOD] #HOUSEHOLD_GOOD +42
├─ backpack_large 背包（大） ×1 uid=5178  #BACKPACK_TAG #CONTAINER_TAG #PINNED_TAG +6  (内部 22 件)
│  └─ 栏位: 内部栏  (22 件)
│     ├─ toolbox 工具箱 ×1 uid=2371  #CONTAINER_TAG #STORAGE +9  (内部 20 件)
│     │  ├─ 栏位: toolbox_slot_8  (2 件)
│     │  │  └─ turbo_booster_hypertech 超科技涡轮增压器 ×1 uid=148871  #TOOL +10  (内部 1 件)
│     │  │     └─ 栏位: 内部栏  (1 件)
│     │  │        └─ current_converter 电流转换器 ×1 [TOOL] #TOOL +12
│     │  ├─ 栏位: toolbox_slot_0  (1 件)
│     │  │  └─ aquascan 水质扫描仪 ×1 [HOUSEHOLD_GOOD,WATER_PURIFICATION_SUPPLY] #HOUSEHOLD_GOOD +5
│     │  ├─ 栏位: toolbox_slot_1  (1 件)
│     │  │  └─ plant_analyser 植物分析仪 ×1 [FARMING_SUPPLIES,TOOL] #TOOL #FARMING_SUPPLIES +3
│     │  ├─ 栏位: toolbox_slot_10  (1 件)
│     │  │  └─ chem_scanner 成分光谱仪 ×1   +3
│     │  ├─ 栏位: toolbox_slot_11  (1 件)
│     │  │  └─ surgery_tool 外科手术工具套装 ×1 [MEDICAL,MEDICAL_TOOL] #MEDICAL +3
│     │  ├─ 栏位: toolbox_slot_12  (1 件)
│     │  │  └─ hatchet 短柄斧 ×1 [MELEE_WEAPON,TOOL,WEAPON] #TOOL #WEAPON #MELEE_WEAPON +3
│     │  ├─ 栏位: toolbox_slot_13  (1 件)
│     │  │  └─ kitchen_cleaver 切肉刀 ×1 [HOUSEHOLD_GOOD,MELEE_WEAPON,WEAPON] #HOUSEHOLD_GOOD #WEAPON #MELEE_WEAPON +2
│     │  ├─ 栏位: toolbox_slot_14  (1 件)
│     │  │  └─ module_extractor_advanced 模组提取器（高级） ×1 [TOOL] #TOOL +2
│     │  ├─ 栏位: toolbox_slot_15  (1 件)
│     │  │  └─ kitchen_knife 厨刀 ×1 [HOUSEHOLD_GOOD,MELEE_WEAPON,WEAPON] #HOUSEHOLD_GOOD #WEAPON #MELEE_WEAPON +3
│     │  ├─ 栏位: toolbox_slot_18  (1 件)
│     │  │  └─ metal_scanner 拾荒扫描仪 ×1 [TOOL] #TOOL +4
│     │  ├─ 栏位: toolbox_slot_19  (1 件)
│     │  │  └─ welder 等离子切割机 ×1 [TOOL] #TOOL +2
│     │  ├─ 栏位: toolbox_slot_2  (1 件)
│     │  │  └─ uv_filter 紫外线灯 ×1 [WATER_PURIFICATION_SUPPLY]  +5
│     │  ├─ 栏位: toolbox_slot_20  (1 件)
│     │  │  └─ flashlight 手电筒 ×1 [TOOL] #TOOL +2
│     │  ├─ 栏位: toolbox_slot_3  (1 件)
│     │  │  └─ labeler_blue 蓝色标签打印机 ×1   +4
│     │  ├─ 栏位: toolbox_slot_4  (1 件)
│     │  │  └─ labeler 标签打印机 ×1   +5
│     │  ├─ 栏位: toolbox_slot_5  (1 件)
│     │  │  └─ skinning_knife 剥皮刀 ×1 [MELEE_WEAPON,WEAPON] #WEAPON #MELEE_WEAPON +3
│     │  ├─ 栏位: toolbox_slot_6  (1 件)
│     │  │  └─ screwdriver 螺丝刀 ×1 [TOOL] #TOOL +2
│     │  ├─ 栏位: toolbox_slot_7  (1 件)
│     │  │  └─ wire_cutter 剪线钳 ×1 [TOOL] #TOOL +2
│     │  └─ 栏位: toolbox_slot_9  (1 件)
│     │     └─ magnifier 放大镜 ×1   +4
│     └─ hemostatic_bandage_item 止血绷带 ×1 [MEDICAL] #MEDICAL +4
├─ machine_bay_ext 机器区（扩建） ×2 uid=2865..  #CONTAINER_TAG #STORAGE #PINNED_TAG +6  (内部 14 件)
│  └─ 栏位: 内部栏  (14 件)
│     ├─ evidence_box 治安部物证柜 ×2 uid=491362..  #CONTAINER_TAG +10  (空)
│     ├─ eng_box 工程铸造厂物资箱 ×1 uid=495040  #CONTAINER_TAG +8  (空)
│     ├─ blank_keycard 一次性钥匙卡（空白） ×9 [ACCESS_CARD] #ACCESS_CARD +2
│     ├─ cmd_keycard 一次性钥匙卡（指挥） ×1 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #STOLEN_TAG #ACCESS_CARD #CONTRABAND +4
│     └─ med_keycard 一次性钥匙卡（医疗） ×1 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #STOLEN_TAG #ACCESS_CARD #CONTRABAND +4
├─ kids_backpack 儿童背包 ×1 uid=2901  #BACKPACK_TAG #CONTAINER_TAG #PINNED_TAG +5  (内部 4 件)
│  └─ 栏位: 内部栏  (4 件)
│     ├─ neuroactive_perfume “同步”神经活性香水 ×2 [LUXURY_ITEM] #STOLEN_TAG #LUXURY_ITEM +12
│     ├─ pheromone_perfume “本源”费洛蒙香水 ×1 [CONTRABAND,LUXURY_ITEM] #CONTRABAND_ITEM_TAG #LUXURY_ITEM #CONTRABAND +13
│     └─ self_refilling_neuroactive_perfume “同步”自动补充神经活性香水 ×1 [LUXURY_ITEM] #LUXURY_ITEM +10
├─ satchel 挎包（小） ×1 uid=549  #BACKPACK_TAG #CONTAINER_TAG #PINNED_TAG +5  (内部 2 件)
│  └─ 栏位: 内部栏  (2 件)
│     ├─ lou_bomb 假塑性炸药 ×1   +2
│     └─ republic_transmitter 共和国发射器 ×1   +3
└─ kids_backpack_large 儿童背包（大） ×1 uid=430  #BACKPACK_TAG #CONTAINER_TAG #PINNED_TAG +6  (空)
```

### `back`

```text
back  [GameGridInventory 18×4]  — 2 个直接节点 / 3 件, 递归 3 件
├─ pheromone_perfume “本源”费洛蒙香水 ×2 [CONTRABAND,LUXURY_ITEM] #CONTRABAND_ITEM_TAG #LUXURY_ITEM #CONTRABAND +13
└─ neuroactive_perfume “同步”神经活性香水 ×1 [LUXURY_ITEM] #LUXURY_ITEM +12
```

### `back_counter`

```text
back_counter  [GameGridInventory 18×4]  — 0 个直接节点 / 0 件, 递归 0 件
```

### `front`

```text
front  [GameGridInventory 18×4]  — 0 个直接节点 / 0 件, 递归 0 件
```

### `doc`

```text
doc  [GameSlotInventory → GameGridInventory 槽 1 格 / 内部 10×10]  — 1 个直接节点 / 1 件, 递归 63 件
└─ dossier 档案箱 ×1 uid=-101  #CONTAINER_TAG +2  (内部 62 件)
   ├─ 栏位: 内部栏  (55 件)
   │  ├─ document_shelf 立式档案架 ×1 uid=88970  #CONTAINER_TAG #DOCUMENT #PINNED_TAG +9  (内部 28 件)
   │  │  └─ 栏位: 内部栏  (28 件)
   │  │     ├─ tutorial_book 导师手册 ×1 uid=12  #CONTAINER_TAG #DOCUMENT +3  (内部 17 件)
   │  │     │  └─ 栏位: 内部栏  (17 件)
   │  │     │     └─ tutorial_page 导师笔记：交易 ×17 [DOCUMENT] #DOCUMENT #TUTORIAL_PAPER_TAG +5
   │  │     ├─ chemistry_guide 化学手册 ×2 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +4
   │  │     ├─ fuel_guide 等离子燃料匣鉴定指南 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  │     ├─ hand_guide 仿生机械手鉴定指南 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  │     ├─ hydroponic_guide 水培农业手册 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  │     ├─ ingot_book 冶金手册 ×1 [DOCUMENT] #DOCUMENT +7
   │  │     ├─ intel_sec 治安部档案 ×1 [DOCUMENT] #DOCUMENT +2
   │  │     ├─ ribwich_guide 肋明治鉴定指南 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  │     ├─ water_guide 水资源交易手册 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  │     └─ wine_book 荧光莓果酿发酵指南 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  ├─ handnote 手写便签 ×10 [DOCUMENT] #DOCUMENT +7
   │  ├─ marking_pen 标记笔 ×2   +4
   │  ├─ business_permit 营业许可证 ×1 [DOCUMENT] #DOCUMENT +2
   │  ├─ cigarette_color 海明威色卡 ×1 [DOCUMENT] #DOCUMENT +3
   │  ├─ document_memo 文档备忘录 ×1 [DOCUMENT] #DOCUMENT #PINNED_TAG +9
   │  ├─ gamblers_coin 赌徒硬币 ×1   +3
   │  ├─ logo_checker 共和国标志校验卡 ×1 [DOCUMENT] #DOCUMENT #GUIDE_PAPER_TAG +3
   │  ├─ permit_gun_1 I级武器许可证 ×1 [DOCUMENT] #DOCUMENT #PERMIT_ITEM_TAG +6
   │  ├─ permit_gun_2 II级武器许可证 ×1 [DOCUMENT] #DOCUMENT #PERMIT_ITEM_TAG +6
   │  ├─ permit_gun_3 III级武器许可证 ×1 [DOCUMENT] #DOCUMENT #PERMIT_ITEM_TAG +6
   │  ├─ sign_firearm 枪械霓虹灯牌 ×1   +3
   │  ├─ sign_firearm_heavy 重型枪械霓虹灯牌 ×1   +3
   │  ├─ sign_food 食品霓虹灯牌 ×1   +4
   │  ├─ sign_material 材料霓虹灯牌 ×1   +4
   │  ├─ sign_medical 医疗霓虹灯牌 ×1   +4
   │  └─ sign_water 水霓虹灯牌 ×1   +3
   └─ 栏位: document_memo_archive_v1  (7 件)
      ├─ handnote 手写便签 ×4 [DOCUMENT] #DOCUMENT +6
      ├─ exchange_directive 地下交易所清单 ×1 [DOCUMENT] #DOCUMENT +2
      ├─ slip 暗号清单 ×1 [DOCUMENT] #DOCUMENT +4
      └─ wanted_paper 治安部通缉名单 ×1 [DOCUMENT] #DOCUMENT +2
```

### `showcase`

```text
showcase  [GameGridInventory 7×5]  — 8 个直接节点 / 10 件, 递归 10 件
├─ raw_meat 生肉（标准） ×3 [FOOD,LUXURY_ITEM] #LUXURY_ITEM #FOOD +6
├─ black_injector 赛纳普斯注射器 ×1 [LUXURY_ITEM,MEDICAL] #LUXURY_ITEM #MEDICAL +2
├─ black_lamp 暗灯 ×1   +4
├─ cert4 鉴定委员会大师认证证书 ×1 [DOCUMENT] #DOCUMENT +2
├─ energy_credit_hyp 超科技能源单元 ×1 [ENERGY_CELL] #ENERGY_CELL +9
├─ large_bottled_water 瓶装水（大） ×1 [WATER] #WATER +42
├─ scav_token 拾荒者信物 ×1   +3
└─ sign_household 日用品霓虹灯牌 ×1   +4
```

### `trash`

```text
trash  [GameSlotInventory → GameGridInventory 槽 1 格 / 内部 10×10（升级 17×10）]  — 1 个直接节点 / 1 件, 递归 10 件
└─ trashcan 垃圾桶 ×1 uid=-102  #CONTAINER_TAG +2  (内部 9 件)
   └─ 栏位: 内部栏  (9 件)
      ├─ kotton_seed 韧棉种子 ×5 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +19
      ├─ slip 鉴定单 ×2 [DOCUMENT] #DOCUMENT +3
      ├─ cmd_keycard 一次性钥匙卡（指挥） ×1 [ACCESS_CARD,CONTRABAND] #CONTRABAND_ITEM_TAG #ACCESS_CARD #CONTRABAND +2
      └─ newspaper 报纸 ×1 [DOCUMENT] #DOCUMENT +2
```

### `trashcan`

```text
trashcan  [GameGridInventory（失效引用） 读档后为空]  — 0 个直接节点 / 0 件, 递归 0 件
```

### `hidden`

```text
hidden  [GameGridInventory 2×2]  — 0 个直接节点 / 0 件, 递归 0 件
```

### `afterhours`

```text
afterhours  [PixelWindow（4 个面板） ground 12×9 / pocket1 1 / backpack 3×3 / pocket2 1]  — 0 个直接节点 / 0 件, 递归 0 件
```

### `vending_machine`

```text
vending_machine  [GameSlotInventory → 机器内部 槽 1 格 / 内部 ?]  — 1 个直接节点 / 1 件, 递归 33 件
└─ vending_machine 自动售货机 ×1 uid=38142  #MACHINE +10  (内部 32 件)
   └─ 栏位: 内部栏  (32 件)
      ├─ nutrifruit_seed 营养果种子 ×13 [SEED] #SEED_ITEM_TAG #SEED +20
      ├─ kotton_seed 韧棉种子 ×8 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +20
      ├─ fillerweed_seed 填料草种子 ×4 [MODIFIED_SEED,SEED] #SEED_ITEM_TAG #MODIFIED_SEED #SEED +24
      ├─ nutrient_tablet 水培营养片 ×4 [FARMING_SUPPLIES] #FARMING_SUPPLIES +41
      ├─ energy_credit_breeder 自充电能量电池 ×1 [ENERGY_CELL] #ENERGY_CELL +9
      ├─ flashlight 手电筒 ×1 [TOOL] #TOOL +1
      └─ vending_machine_core 自动售货机核心 ×1   +1
```

### `vending_fountain`

```text
vending_fountain  [GameSlotInventory → 机器内部 槽 1 格 / 内部 ?]  — 1 个直接节点 / 1 件, 递归 2 件
└─ vending_fountain 自动售水机 ×1 uid=479164  #MACHINE +10  (内部 1 件)
   └─ 栏位: 内部栏  (1 件)
      └─ vending_fountain_core 自动售水机核心 ×1   +1
```

## 3. 虚拟根 / 不可达根

| 名字 | 展开规则 | 当前结果 |
|---|---|---|
| `default` | store_closed 计划：inv、back、showcase、doc、hidden、trashbin、faucet、drain、cassette_player、backpack | inv(1550)、back(3)、showcase(10)、doc(63)、hidden(0)、trashbin(10)、backpack(28)；faucet/drain/cassette_player 桥接未覆盖（见下） |
| `trashbin` | `trash` 槽 → `trashcan` 家具内部 | 10 件；**不是** `trashcanInvElement`（0 件、失效） |
| `counter` | `[back, front]` | back 3 件；front 0 件 |
| `backpack` | default 中 BACKPACK_TAG 且带内部栏的容器 | `backpack_large`×1（22 件）；`kids_backpack`×1（4 件）；`satchel`×1（2 件）；`kids_backpack_large`×1（0 件）；非自有背包由 owned 过滤 |
| `trashcan` | `trashcanInvElement` | **0 件，失效引用**；不可作为存储/判升级（见 P0 记录） |
| `back_counter` | `backInvinvElementCounter` | 0 件；无窗口，inventor 的 back 临时缓冲 |
| `afterhours` | `afterhourWindow` 的 4 个面板 | 当前 0 件（店内隐藏） |
| `sold` | `soldElement` | 已售缓冲区；无玩家窗口，不作脚本根 |
| `bazar_left` | `bazarLeftinvElement` | 24×4 网格 + 窗口；当前场景无入口，桥接未暴露 |
| `swap_buffer` | `swapBufferElement` | 隐藏交换缓冲；`GraphUtils.SwapItemsInPlace` 内部用，不作脚本根 |
| `faucet` / `drain` / `cassette_player` | `*Element` 家具槽 | 桥接未暴露根，未读取；静态为槽位 + 家具 content |

### `afterhours` 的静态栏位（当前全空）

```text
afterhours  [PixelWindow]  — 店内隐藏，4 个独立面板
├─ 栏位: ground    地面       12×9     (空)
├─ 栏位: pocket1   口袋 #1    1 格      (空)
├─ 栏位: backpack  背包槽     3×3，BACKPACK_TAG (空)
└─ 栏位: pocket2   口袋 #2    1 格      (空)
```

## 4. 标签统计（每根 Top 20，全部启用标签）

### `inv`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 1542 |
| `BOUGHT_PRICE_TAG` | 869 |
| `ITEM_TYPE_STRING` | 513 |
| `manufacturer` | 427 |
| `BONUS_PERCENTAGE_EFFICIENCY_INT` | 369 |
| `BONUS_PERCENTAGE_PERFORMANCE_INT` | 369 |
| `BONUS_PERCENTAGE_QUALITY_INT` | 369 |
| `MODULE_TAG` | 369 |
| `MODULE_TIER_INT` | 369 |
| `MODULE_TYPE` | 369 |
| `SHIP_MODULE_TAG` | 369 |
| `MODULE_TYPE_UNIVERSAL` | 336 |
| `HOUSEHOLD_GOOD` | 333 |
| `CURRENT_PART_LIVESTOCK_IMMUNITY` | 269 |
| `CURRENT_PART_ACID` | 268 |
| `CURRENT_PART_ALCOHOL` | 268 |
| `CURRENT_PART_BASE` | 268 |
| `CURRENT_PART_CAFFEINE` | 268 |
| `CURRENT_PART_CHEMICAL_CONTAMINANT` | 268 |
| `CURRENT_PART_CHLORINE` | 268 |

### `back`

| 标签 | 出现件数 |
|---|---:|
| `BOUGHT_PRICE_TAG` | 3 |
| `CURRENT_USE_COUNT_INT` | 3 |
| `IS_OWNED_TAG` | 3 |
| `LUXURY_ITEM` | 3 |
| `MAX_USE_COUNT_INT` | 3 |
| `STOLEN_VALUE_INT` | 3 |
| `USE_COUNT_AUTO_VALUE_BOOL` | 3 |
| `USE_COUNT_BASE_VALUE_INT` | 3 |
| `USE_COUNT_DESTROY_ON_EMPTY_BOOL` | 3 |
| `USE_COUNT_ITEM_TAG` | 3 |
| `USE_COUNT_TRANSFERABLE_BOOL` | 3 |
| `USE_COUNT_VALUE_PER_USE_INT` | 3 |
| `manufacturer` | 3 |
| `CONTRABAND` | 2 |
| `CONTRABAND_ITEM_TAG` | 2 |
| `CONTRABAND_LEVEL` | 2 |

### `doc`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 63 |
| `IMPORTANT_TAG` | 60 |
| `DOCUMENT` | 53 |
| `TUTORIAL_PAGE_BODY` | 17 |
| `TUTORIAL_PAGE_SIGNATURE` | 17 |
| `TUTORIAL_PAGE_TITLE` | 17 |
| `TUTORIAL_PAPER_TAG` | 17 |
| `HANDNOTE_BODY` | 14 |
| `HANDNOTE_FONT` | 14 |
| `HANDNOTE_SIGN` | 14 |
| `HANDNOTE_TITLE` | 14 |
| `DOC_THICKNESS_FLAT_V2` | 10 |
| `BOUGHT_PRICE_TAG` | 9 |
| `GUIDE_PAPER_TAG` | 9 |
| `SHOWCASE_SPECIAL_ITEM_TAG` | 6 |
| `CONTAINER_TAG` | 3 |
| `PERMIT_ITEM_COUNT` | 3 |
| `PERMIT_ITEM_LEVEL` | 3 |
| `PERMIT_ITEM_TAG` | 3 |
| `PERMIT_ITEM_TAG1` | 3 |

### `showcase`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 10 |
| `IMPORTANT_TAG` | 4 |
| `LUXURY_ITEM` | 4 |
| `BOUGHT_PRICE_TAG` | 3 |
| `BIO_PRINTABLE_TAG` | 3 |
| `BIO_PRINTING_REQUIRED_WORK_INT` | 3 |
| `CALORIE_VALUE_TAG` | 3 |
| `FOOD` | 3 |
| `MEAT_FOOD_TAG` | 3 |
| `MEAT_TYPE_TAG` | 3 |
| `manufacturer` | 2 |
| `DOCUMENT` | 1 |
| `LAMP_TARGET_TAG` | 1 |
| `CHEMICAL_INTENT_TAG` | 1 |
| `CONTAINER_TEMP_TAG` | 1 |
| `CURRENT_PART_ACID` | 1 |
| `CURRENT_PART_ALCOHOL` | 1 |
| `CURRENT_PART_BASE` | 1 |
| `CURRENT_PART_CAFFEINE` | 1 |
| `CURRENT_PART_CHEMICAL_CONTAMINANT` | 1 |

### `trash`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 10 |
| `CONTAMINANT_EFFECT_MULT` | 5 |
| `GENETIC_HEAT_INT` | 5 |
| `HARVEST_ITEM_ID` | 5 |
| `HARVEST_QUANTITY` | 5 |
| `ITEM_TYPE_STRING` | 5 |
| `MODIFIED_SEED` | 5 |
| `NUTRIMENT_USE_RATE` | 5 |
| `PLANT_ID_STRING` | 5 |
| `PLANT_TRAIT_bountiful` | 5 |
| `PLANT_TRAIT_edible` | 5 |
| `PLANT_TRAIT_frail` | 5 |
| `PLANT_TRAIT_thirsty` | 5 |
| `PROGRESS_ITEM_TAG` | 5 |
| `PROGRESS_ITEM_TARGET_TAG` | 5 |
| `REQUIRED_NUTRIMENT_LEVEL_TAG` | 5 |
| `REQUIRED_NUTRIMENT_RANGE_TAG` | 5 |
| `REQUIRED_PROGRESS` | 5 |
| `SEED` | 5 |
| `SEED_ITEM_TAG` | 5 |

### `vending_machine`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 33 |
| `ITEM_TYPE_STRING` | 26 |
| `CONTAMINANT_EFFECT_MULT` | 25 |
| `GENETIC_HEAT_INT` | 25 |
| `HARVEST_ITEM_ID` | 25 |
| `HARVEST_QUANTITY` | 25 |
| `NUTRIMENT_USE_RATE` | 25 |
| `PLANT_ID_STRING` | 25 |
| `PLANT_TRAIT_bountiful` | 25 |
| `PROGRESS_ITEM_TAG` | 25 |
| `PROGRESS_ITEM_TARGET_TAG` | 25 |
| `REQUIRED_NUTRIMENT_LEVEL_TAG` | 25 |
| `REQUIRED_NUTRIMENT_RANGE_TAG` | 25 |
| `REQUIRED_PROGRESS` | 25 |
| `SEED` | 25 |
| `SEED_ITEM_TAG` | 25 |
| `WATER_USE_RATE` | 25 |
| `manufacturer` | 22 |
| `PLANT_TRAIT_fast_grower` | 17 |
| `PLANT_TRAIT_hardy` | 17 |

### `vending_fountain`

| 标签 | 出现件数 |
|---|---:|
| `IS_OWNED_TAG` | 2 |
| `IMPORTANT_TAG` | 1 |
| `ITEM_TYPE_STRING` | 1 |
| `MACHINE` | 1 |
| `MACHINERY_DRAWN_POWER_BASE` | 1 |
| `MACHINE_RECHARGABLE_TAG` | 1 |
| `VENDING_CASH` | 1 |
| `is_machinery_powered` | 1 |
| `machinery` | 1 |
| `machinery_drawn_power` | 1 |
| `machinery_received_power` | 1 |

## 5. 容器节点清单（带父链）

| 根 | 父链 | 容器 | 实例数 | 内部件数 | 结构标签 |
|---|---|---|---:|---:|---|
| `inv` | — | `hypertech_bay` 超科技储藏区 | 4 | 1046 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | `hypertech_bay` | `hydroponic` 水培系统 | 8 | 177 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `water_tablet_container` 一瓶净水药片 | 16 | 134 | `PRE_CONTAINER_TAG` |
| `inv` | `hypertech_bay` | `recharger` 充能器 | 18 | 69 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `ras` 循环水养殖系统 | 3 | 69 | `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` > `ras` | `auto_butcher` 自动屠宰机 | 3 | 12 | `MACHINE` |
| `inv` | `hypertech_bay` | `animal_cage` 育婴 | 4 | 58 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | `hypertech_bay` > `animal_cage` | `auto_butcher` 自动屠宰机 | 4 | 2 | `MACHINE` |
| `inv` | `hypertech_bay` | `wine_rack` 催陈器 | 2 | 34 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `plant_dna_manipulator` DNA编辑器 | 2 | 30 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `desequencer` 密码解序器 | 2 | 24 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `printer` 3D打印机 | 2 | 22 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `furnace` 熔炉 | 2 | 21 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `water_purifier` 净水器 | 2 | 20 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `mirage_projector` 幻影投影仪 | 1 | 15 | `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `moisture_farm` 水分收集器 | 1 | 15 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `evaporator` 蒸发器 | 1 | 11 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `water_pitcher` 棉 | 5 | 5 |  |
| `inv` | `hypertech_bay` | `fridge` 冰箱 | 2 | 6 | `CONTAINER_TAG`, `FRIDGE_TAG`, `IMPORTANT_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `blender` 搅拌机 | 1 | 5 | `CONTAINER_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `chem_finisher` 化学制剂成型机 | 1 | 5 | `CONTAINER_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `heating_plate` 加热板 | 1 | 5 | `CONTAINER_TAG`, `MACHINE` |
| `inv` | `hypertech_bay` | `mouse_trap` 捕鼠夹 | 2 | 2 | `CONTAINER_TAG` |
| `inv` | `hypertech_bay` | `bottle_printer` 水瓶打印机 | 1 | 1 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | — | `storage_bay_large` 生产 | 5 | 385 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | `storage_bay_large` | `water_test_container` 水质检测试剂盒 | 2 | 20 | `PRE_CONTAINER_TAG` |
| `inv` | `storage_bay_large` | `nutrifruit_seed_packet` 一包营养果种子 | 4 | 11 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | `storage_bay_large` | `water_pitcher` 水罐 | 2 | 0 |  |
| `inv` | — | `smuggler_bay_mod` 走私者暗格（改进） | 2 | 31 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | — | `storage_bay_chem` 化学师储藏区 | 1 | 28 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | — | `backpack_large` 背包（大） | 1 | 22 | `BACKPACK_TAG`, `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | `backpack_large` | `toolbox` 工具箱 | 1 | 20 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | `backpack_large` > `toolbox` | `turbo_booster_hypertech` 超科技涡轮增压器 | 1 | 1 |  |
| `inv` | — | `machine_bay_ext` 机器区（扩建） | 2 | 14 | `CONTAINER_TAG`, `IMPORTANT_TAG`, `STORAGE` |
| `inv` | `machine_bay_ext` | `evidence_box` 治安部物证柜 | 2 | 0 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | `machine_bay_ext` | `eng_box` 工程铸造厂物资箱 | 1 | 0 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | — | `kids_backpack` 儿童背包 | 1 | 4 | `BACKPACK_TAG`, `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | — | `satchel` 挎包（小） | 1 | 2 | `BACKPACK_TAG`, `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `inv` | — | `kids_backpack_large` 儿童背包（大） | 1 | 0 | `BACKPACK_TAG`, `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `doc` | — | `dossier` 档案箱 | 1 | 62 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `doc` | `dossier` | `document_shelf` 立式档案架 | 1 | 28 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `doc` | `dossier` > `document_shelf` | `tutorial_book` 导师手册 | 1 | 17 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `trash` | — | `trashcan` 垃圾桶 | 1 | 9 | `CONTAINER_TAG`, `IMPORTANT_TAG` |
| `vending_machine` | — | `vending_machine` 自动售货机 | 1 | 32 | `IMPORTANT_TAG`, `MACHINE` |
| `vending_fountain` | — | `vending_fountain` 自动售水机 | 1 | 1 | `IMPORTANT_TAG`, `MACHINE` |

## 6. 方法与限制

- 数据源：`query_items`（每个根递归、50 条分页，`max_nodes=10000`）+ 每件 `get_item_details`（`include_semantics` / `include_location` / `include_tags`，未限定 tags 时返回全部启用标签）。
- 当前 saveSlot 6 是「一贫如洗（副本）」第 121 天；不是第 4 存档。容器链/标签是该会话的瞬时快照。
- `afterhours` / `inventor` / `commissary` / `dumping_ground` 未在本会话实机进入；`afterhours` 只列静态面板。
- 桥接 `query_items` 的根只有 12 个：inv、back、back_counter、front、doc、showcase、trash、trashcan、hidden、afterhours、vending_machine、vending_fountain；`faucet` / `drain` / `cassette_player` 未覆盖。
- 同名容器（如 5 个 `storage_bay_large`）在树中合并为 `×5`；具体某件物品属于哪一个实例无法从 `ancestorContainers` 区分（只给 item id 链）。
- `栏位声明` 取自容器物品的 `STORAGE_TAB_NAMES_STRING` 标签；桥接没有暴露每个 tab 的 inventory 名称，因此这些 tab 里的物品仍合并在 `内部栏` 下。
- `trashcanInvElement` 在本会话实测为空；`trash` 树的 9 件垃圾来自 `trashcan.contentWindow.child`，正是该失效字段的更正证据。
