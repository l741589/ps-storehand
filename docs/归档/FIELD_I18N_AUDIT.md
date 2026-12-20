# 内置字段与取值的游戏译名探测

本报告用于确定首批翻译范围。以 1.0.1.5 本地游戏程序集、2026-12-15 的 11 份语言导出、6 号存档的已有物品采样和用户提供的物品提示截图为依据。未启动游戏或修改存档。界面调用证据来自游戏代码，未逐个触发界面。类型、标签、特性和等级的详细数据见 [探测附表](FIELD_I18N_TABLES.md)。

## 1. 字段键清单

[内置 Provider](../src/Storehand.Game/Providers/BuiltinProviders.cs) 合并同名字段及液体转发后共 26 个键。建议翻译 19 个，保留原键 5 个，暂缓 2 个。另列 1 个由条件求值器直接提供的事件字段。

- **原文**表示有对应游戏用词，可取完整短文本或沿用提示中的明确术语。含参数、标点或富文本的整句不能直接作为字段名。
- **拟名**表示玩家可见、可判断该概念，但没有可直接复用的同义短键。下表是建议写入 fields 资源的中文，不能当作官方逐字翻译。
- **保留**表示字段对应程序身份、内部集合或实现细节。**暂缓**表示玩家有相近概念，但当前代码不能保证返回该含义。两者都暂不写入 fields 文件。原始键始终可用。

| 作用域 | 字段 | 判定 | 建议中文 | 证据与边界 |
|---|---|---|---|---|
| World | day | 拟名 | 天数 | LoadGameUI.DayAndMoney 使用 mech_day_label「第{0}天」，对应当前是第几天 |
| World | cash | 原文 | 信用点 | 同一界面使用 UI.network_ui_cost「{0}信用点」，字段读取 playerCash |
| World | open | 拟名 | 营业中 | 读取卷闸门 !isClosed；UI.inte_shutter_start / UI.inte_shutter_ended 为「开始营业」「结束营业」 |
| Item | id | 保留 | — | identifier 是资产 ID，名称另有 name |
| Item | uid | 保留 | — | uniqueId 是实例身份，不等于截图上的编号或格位号 |
| Item | name | 拟名 | 名称 | GetDisplayName(true)，对应提示标题，含玩家改名 |
| Item | value | 拟名 | 物品价值 | 原版有「预估价值」，截图有「售价」。计算参数不同，见下文 |
| Item | base_value | 原文 | 基础价值 | mech_tooltip_est_value「预估价值：{0}，基础价值：{1}」，同一调用链使用 GetBaseValue；UI.book_ribwich_base_value_title 也有独立短文本 |
| Item | size | 拟名 | 占用格数 | GetItemSize 读取物品形状。截图显示 4 格；不借用枪械专用的「大小」 |
| Item / Container | depth | 保留 | — | 脚本遍历的嵌套深度，非界面层级标号 |
| Item | type | 原文 | 类型 | TypeHelper.GetTypeDisplayName、物品顶部类型提示、type_all_type「所有类型」 |
| Item | tag | 保留 | — | TagSystem 是内部状态集合。游戏中的「标签」也可指贴纸、注射器标签等实物，不能据此给集合命名。部分成员应翻译 |
| Item | feature | 保留 | — | 集合混合物品状态、折扣和交易修正。未找到统一的玩家可见标题。「已激活特性」对应 perk。部分成员应翻译 |
| Item | stolen | 原文 | 赃物 | StolenHelper.CreateStolenItemTooltip 与 mech_stolen_tooltip「[赃物（{0}%热度）]」 |
| Item | contraband | 原文 | 违禁品 | ContrabandHelper.CreateContrabandItemTooltip 检查 CONTRABAND_ITEM_TAG；type_contraband 有短文本 |
| Item | owned | 拟名 | 已拥有 | GeneralHelper.CreateGeneralItemTooltip 显示「未拥有」，字段检查正向 IS_OWNED_TAG。旧例「自有」不作为游戏原文 |
| Item | is_container | 拟名 | 是容器 | 多处机械栏位使用「容器」，UI.ui_storage_coordinator_add_tooltip 也指向店内容器。实际判断 CONTAINER_TAG |
| Item | is_machine | 拟名 | 是机器 | type_machine「机器」。字段写作 where 是机器，类型仍写 @机器 |
| Item | broken | 原文 | 已报废 | 只检查 BROKEN_MACHINE_TAG。PreBuiltItemHelper 的报废机器调用 mech_item_ruined「已报废」，不泛指所有受损物品 |
| Item | powered | 暂缓 | — | 当前只检查标签是否启用，无法据此承诺「已开机」「已供电」。见下文 |
| Item | contraband_level | 拟名 | 违禁品等级 | 提示显示四档，实际原文见下一节，字段返回整数 |
| Item / Liquid | liquid | 拟名 | 液体量 | WaterHelper.CreateWaterContainerTooltip 显示当前量与容量。字段求和 CURRENT_PART_*，不是液体种类 |
| Item / Liquid | capacity | 原文 | 容量 | LIQUID_CONTAINER_CAPACITY，游戏有容量概念，WaterHelper.GetTotalCapacityML 将原始值除以 1000 |
| Container | locked | 拟名 | 禁止放入 | UI 有「已锁定」，字段只取 IsInsertLocked，未检查 IsRemoveLocked。直接译成「已锁定」会扩大含义 |
| Container | free | 拟名 | 空余格数 | 玩家可数空格。网格按矩形面积减占用格数，其他容器返回 0 或 1，不保证能放入某种形状 |
| Container | kind | 暂缓 | — | 只区分 GameGridInventory 与其余所有类型，无法把后者统一称作槽位 |
| Event（额外） | event.location | 拟名 | event.地点 | 保留 event 前缀。旅行界面有直接的目的地标题。按现行规范取值仍为内部 ID，译名输入属于后续扩展 |

### 三个容易误解的取值

1. GameItemElement.GetTooltipBasic 调用 GetCurrentValue(false, true, true, false, 0)，Provider 调用 GetCurrentValue(false, false, false, false, 0)。后者未启用 withChild、includeEvents。两者可能相等，不能保证一致。截图的「售价」「进价」「性价比」也不应自动绑定 value、base_value 或 size。
2. TagSystem.IsTag 检查 TagState.IsEnabled。MachineryHelper.IsMachineryToggleOn 还检查 machinery 和 is_machinery_powered 的 GetBool。实际受电又涉及 machinery_received_power。样本中 30 条开关标签恰好均启用且布尔值为真，不能覆盖关机情况。应先确定脚本字段表达哪一种状态。
3. GameGridScrollableInventory、GameCharacterRaidInventory、GameSlotInventory 和 GameGridInventory 都直接继承 GameInventory。当前 kind 会把前三种一律归到 slot。原设计中 grid=网格、slot=槽位只保留为格式示例。free 的非网格分支也受此限制。

## 2. 哪些值需要翻译

| 值来源 | 判定 | 处理方式 |
|---|---|---|
| type / @ | 翻译 | 枚举 Mechanic.type_*，排除客户收购规则 ALL_TYPE、ALL_TYPE_EXCEPT_CONTRABAND。其余 62 个为候选，样本实际见到 46 种，均有译名 |
| tag / # | 部分翻译 | 仅纳入有实际概念和对应证据的成员，见下表。579 种启用标签不能整批翻译 |
| feature | 部分翻译 | 按实际 identifier 绑定显示键，重名和动态显示禁止静默选取。不要用类别名替代成员名 |
| name | 使用游戏显示名 | 原生名按 Item 表和游戏生成逻辑处理；改名原样保留。无须复制物品名到 properties，也不要把任意字符串条件都当作物品 ID |
| contraband_level | 翻译枚举 | 保留整数比较和排序。将精确文本编译为整数，需扩展目前仅支持字符串词表的草案 |
| event.location | 翻译地点 | 原生地点三项有明确标题。先保持原始事件值，未来可在比较时反查 ID |
| kind | 暂缓 | 先解决 slot 的范围问题，再评估面向玩家的名称 |
| id、uid、depth、普通数量、金额、格数 | 不翻译值 | 保留内部标识和数值；单位由界面或文档说明。液体量与容量用原始整数，显示毫升时有 1000 倍换算 |
| 布尔值 | 不翻译值 | 字段名表达玩家概念，布尔字面量沿用脚本语法 |

### 标签的首批范围

| 原始 ID | 建议中文 | 依据 |
|---|---|---|
| STOLEN_TAG | 赃物 | 物品提示 |
| CONTRABAND_ITEM_TAG | 违禁品 | 保留现有 #违禁品 的身份 |
| IS_OWNED_TAG | 已拥有 | 与 owned 同义 |
| BROKEN_MACHINE_TAG | 已报废 | 报废机器 |
| CONTAINER_TAG | 容器 | 对应布尔字段「是容器」，标签仍写 #容器 |
| LIQUID_CONTAINER_TAG | 液体容器 | 水容器提示分支，拟名 |
| 与类型同名的标签 | 复用该类型的译名 | 样本有 47 个同名标签。排除下述 CONTRABAND 冲突，其余 46 个见附表。按实际标签判断，不能从类型命中推断标签命中 |

CONTRABAND 和 CONTRABAND_ITEM_TAG 在本次 1671 件样本中命中相同的 72 件。两者是不同键，建议 #违禁品 只绑定后者，前者继续允许 #CONTRABAND。@违禁品 属于另一词表。不要将 ITEM_MEDICAL_TAG 合并到 MEDICAL。名称相似或字符串后缀相同不足以建立映射。

不要用 #已锁定 指代所有锁定状态，也不要将 CURRENT_PART_*、*_INT、*_BOOL 等内部载荷键直接翻译为成分、数值或布尔状态。# 测试的是启用标志。尚无直接显示证据的其余标签只保留 ID，未逐条认定为永久不可译。旧版 #自有、#损坏 的兼容处理留到迁移阶段决定。

### 特性与违禁等级

从 ItemFeatureList、MachineFridge 和 GutterflowPelletHelper 的直接字符串赋值提取 64 个特性 ID。29 个在本次提取范围内有单一中文候选，33 个存在同名候选，另 2 个会按条件选择不同键。附表记录 66 组映射。chilled、frozen、iceCold 分别是「冰镇」「冷冻」「冰凉」。retailMarkUp 和 retailMarkupBuy 都显示「零售加价」，自带词表应先消歧。运行时若仍重名，保留先定义的 ID，警告中列出候选。inventorMarkup 与 inventorEventPrice 都可能显示「折扣」或「供货商加价」。

另查到 ItemFeatureList 经 ItemConditionList 设置的 free「免费」、shabby「破旧」、second_hand「二手」。这三项的真假条件相同，可纳入复核清单；replica 则设置不同真假条件，不能依界面文本唯一推断。14 个 item_feature_category_* 键只说明类别，不能无条件绑定到 feature 成员。

| 整数 | Mechanic 键 | 游戏原文 | 样本数 |
|---|---|---|---|
| 1 | mech_contraband_low | 低级违禁品 | 26 |
| 2 | mech_contraband_mid | 中级违禁品 | 30 |
| 3 | mech_contraband_high | 高级违禁品 | 8 |
| 4 | mech_contraband_critical | 高危级违禁品 | 8 |

游戏提示读 CONTRABAND_LEVEL 的字符串，Provider 读取同一标签的整数。72 条记录均对应上表。无标签时返回的 0 没有已确认的游戏译名。精确匹配可接受译名，范围比较和排序继续用数字。

### 旅行地点

| 原始 ID | 原生 GetTitle 使用的资源 | 中文 |
|---|---|---|
| dr_jackson | DrJacksonLocation → ClientName.name_dr._jackson | 杰克逊博士 |
| commissary | CommissaryLocation → UI.commissary_title | 配给站 |
| dumping_ground | DumpingGroundLocation → UI.ui_transit_dumping_ground | 垃圾倾倒场 |

## 3. 证据范围与复查

类型显示名来自 TypeHelper.GetTypeDisplayName。两个收购规则见 StoreClient.IsClientBuyingThisItem。字段读取见 BuiltinProviders.cs 及 [CondEvaluator.TryRead](../src/Storehand.Game/Exec/CondEvaluator.cs#L145)。所有中文原文以本地导出为准。it、ko、ptBR 导出缺少 Mechanic 表有效内容，不据此判定当前游戏永久缺译。各语言必须单独检测重名。

在仓库根目录用 PowerShell 7 运行以下命令生成附表。工具读取当前游戏程序集、tools/exports/game-i18n/json 和 .tmp/roots/details.json，后两者为本机探测资料。字段语义、界面调用链及额外条件项为人工核对，脚本只生成附表。游戏更新后应使用同版本导出与存档样本重跑。

```powershell
./tools/ProbeFieldNames.ps1 | Set-Content -Encoding utf8 docs/FIELD_I18N_TABLES.md
```
