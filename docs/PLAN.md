# Storehand — Probably Stolen 事件脚本引擎 · 实施计划 v0.1

> **有效范围（2026-12-18）｜历史方案，按需查阅**
>
> 可查 §1、§4.1 的旧版游戏 API 线索、§7 的解析器选型理由和 §10 的风险清单。涉及当前游戏行为时按安装版本复核。
> §5–6 的语法、§9 的排期、附录 B 的实施顺序已失效。下文的目录、命令、架构和“待验证”要求仅记录当时方案，不作为当前实现或验收前置条件。
> 实现统一选择器直接读 [SELECTOR_DESIGN.md](SELECTOR_DESIGN.md)，核对事件执行时序读 [EVENT_FRAME_PROBE.md](EVENT_FRAME_PROBE.md)。
>
> **MOD 名已定：Storehand（店伙计）**；命令前缀 `pssh`，脚本扩展名 `.pssh`，
> 目录 `Mods/Storehand/`，程序集 `Storehand.dll` + `Storehand.Core.dll`。
>
> 相关专题文档
>
> - 语言本体：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)（`take/put/forget/pour`、地址与选择器、事件时机词）
> - 字段扩展：[PROVIDER_SPEC.md](PROVIDER_SPEC.md)
> - 测试方法与历史记录：[DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)
> - 界面设计：[SCRIPT_MANAGER_DESIGN.md](SCRIPT_MANAGER_DESIGN.md)（脚本管理器设计稿）
>
## 原始方案背景（历史记录）

> 目标：在《深空当铺 / Probably Stolen》1.0.1.5 上做一个 MOD，用**外部脚本文件**描述
> 「什么时候（事件）→ 满足什么条件 → 把哪些物品，从哪些容器，搬到哪些容器的哪些槽位」，
> 支持批量，先用命令行菜单驱动，暂不做物品化。
>
> 本文所有「已核实」结论均来自本机 `Assembly-CSharp.dll` 反编译与运行中游戏的
> ModDevBridge 观测；「待验证」项在实施前必须先跑通。

### 已拍板的边界

| 决策 | 结论 |
|---|---|
| 事件来源 | **只用 `ModHook` 的原生钩子**（语言层取 32 个搬运相关钩子）；不做 Harmony 补丁，不碰 `dynamiccode` |
| 动作 | `take` / `put` / `forget` / `pour`；`pour` 本轮实现 |
| 命令行前缀 | `pssh`（与脚本扩展名 `.pssh` 同一套 shell 语感） |
| 控制台热键 | `I`（F8 是官方控制台，只在有 `dev.txt` 时可用，会冲突） |
| 测试存档 | **slot 5**，已授权**仅此档**做破坏性测试 |

---

## 0. 结论先行

| 问题 | 结论 |
|---|---|
| 事件节点从哪来 | 游戏原生 `ModHook` 提供 **44 个钩子**（已核实），覆盖开店/关店/睡觉/起床/离店/回店/夜间结算/顾客生成/进货上架/通宵事件等；**不使用 Harmony / dynamiccode**，因此「物品进出/售出/机器完成」这类内容事件在 v1 不可用（见 §4.2） |
| 容器怎么寻址 | 三层：`EmporiumEntry` 的 **12 个具名根**（另有 6 个可选，已核实）→ 物品内含的 `GameInventory`（背包/箱/冰箱）→ 机器槽位 `MachineHelper.GetBodyStorage(machine, i)` |
| 物品/容器/机器筛选 | 基于 `GameItem` 的 identifier / itemTypes / TagSystem / ItemFeature / 估值 / 数量 / 形状 / 位置，以及 `GameInventory` 的类型、锁、容量、父物品；见 §5 |
| 解析器 | **自研**（手写递归下降），但只做「声明式规则 DSL」，不做通用语言；理由与备选方案见 §7，语法见 [SCRIPT_SPEC.md](SCRIPT_SPEC.md) |
| 命令行 | 玩家侧没有官方控制台（没有 `dev.txt` 时 `DevConsoleStripper` 会销毁 `QuantumConsole`），所以用 **IMGUI 覆盖层 + 可改绑快捷键（默认 `I`）** 自建脚本管理器；开发命令前缀 `pssh` 暂不在玩家菜单暴露；有 `dev.txt` 时同一批命令曾计划注册进 F8 官方控制台 |

---

## 1. 已核实的游戏事实（原 0.46D 核实；2026-12-11 游戏更新到 1.0.1.5，关键 API 已复核仍存在）

| 事实 | 证据 |
|---|---|
| MOD 接口 `IMod { Init(ModManifest); OnEnable(); OnDisable(); }` | `Assembly-CSharp.Mod` 命名空间 |
| 事件总线 `ModHook` 共 44 个 `Action`/`Action<T>` 私有委托 | `inspect_runtime kind=events` 返回 44 项 |
| 商店容器集中在 `EmporiumEntry` 单例 | 反编译 `ItemQueries.Roots()`：Zip(RootNames, 12 个 inventory) |
| 物品是图节点：`GraphNodeStorage` ← `GameItem` / `GameInventory` | `GameItem.parents/children`，`GameInventory.childItems` |
| 背包类物品自身持有 `GameInventory`（`contentWindow`） | `GameItem.contentWindow`、`TryAcceptAll`、`GetParentWithIdentifier` |
| 机器槽位 = `MachineHelper.GetBodyStorage(machine, index)` | 反编译 IL：`contentWindow.childElement` → `MachineryPanelRow.GetStorage(i)` |
| 标签系统 `TagSystem`：数千个 `*_TAG` / `*_INT` 常量 | 字符串表：`STOLEN_TAG`、`CONTRABAND_ITEM_TAG`、`CONTRABAND_LEVEL`、`STOLEN_VALUE_INT`、`BROKEN_MACHINE_TAG`… |
| 物品有 `itemTypes`（`WEAPON/FOOD/MEDICAL/…`）与 `ItemFeature`（id + category） | `GameItem.itemTypes`、`IsGameItemType`、`FindItemFeatureByID` |
| Release 无可用控制台 | `DevConsoleStripper.DestroyConsoles()`，QC 相关类型不在 `Assembly-CSharp` |
| 能力声明在 manifest：`files/network/process/dynamiccode/native/reflectionexternal/steam/threads` | `ModCapability` |

---

## 2. 目标与非目标

### v1 目标
1. 从磁盘加载 `*.pscript`，语法错误要能定位到行/列。
2. 事件触发 → 条件求值 → 批量搬运，全部在主线程的回调内同步完成。
3. 物品 / 容器 / 机器三类选择器，可组合。
4. 命令行菜单：列出脚本、热重载、干跑（dry-run）、查看匹配、手动执行。
5. 失败可解释：每条规则给出「命中 N 个、成功 M 个、失败原因」。

### v1 非目标（明确不做）
- 变量、循环、分支、函数、用户自定义表达式求值。
- 生成/删除物品、改价、直接卖货（v2 再加 Action）——**v1 只有 `move`**。
- 使用 Harmony 补丁或任何运行时代码生成（`dynamiccode` 在约束里被排除）。
- 物品化（"脚本磁盘"）、图形化规则编辑器。
- 多人同步、创意工坊发布流程。

---

## 3. 总体架构

```
              ┌──────────────── Unity / 游戏原生 ────────────────┐
              │ ModHook(44 events)   EmporiumEntry(12 roots)     │
              │ GameItem / GameInventory (GraphNodeStorage 图)    │
              └──────────────┬───────────────────────────────────┘
                             │ 反射订阅 / 原生 API（无补丁）
              ┌──────────────▼───────────────────────────────────┐
              │ EventBridge  →  TriggerIndex(event → rules)      │
              │ Executor（主线程同步执行 + 重入保护）          │
              │   ├ Selector：items / containers / machines       │
              │   ├ Action：move（TryAcceptAll / Expel / slot）   │
              │   └ Trace / DryRun / 统计                          │
              └──────────────┬───────────────────────────────────┘
                             │
   ┌──────────────┐   ┌──────▼───────┐   ┌──────────────────────┐
   │ scripts/*.pscript │→│ DSL Parser   │→│ AST (可 JSON 序列化) │
   └──────────────┘   └──────────────┘   └──────────────────────┘
                             ▲
              ┌──────────────┴───────────────┐
              │ Console (IMGUI, I)  sh ...  │
              └──────────────────────────────┘
```

### 工程结构（源码在本仓库，产物在游戏 `Mods/`）

```
ps-storage-task/
  src/ProbablyStolen.Scripts/
    ModEntry.cs            // IMod 实现
    Events/EventBridge.cs  // 反射订阅 ModHook 私有委托
    Events/TriggerIndex.cs
    Runtime/Executor.cs    // 队列、同步执行、重入、trace
    Runtime/Budget.cs
    Selectors/ItemSelector.cs
    Selectors/ContainerSelector.cs
    Selectors/MachineSelector.cs
    Selectors/WorldPredicates.cs
    Actions/MoveAction.cs
    Actions/IAction.cs
    Dsl/Lexer.cs  Parser.cs  Ast.cs  Diagnostics.cs
    Dsl/Compiler.cs        // AST → 可执行 Rule
    Console/ConsoleWindow.cs  ConsoleCommands.cs
    Logging/Log.cs
  tests/ProbablyStolen.Scripts.Tests/   // 纯 .NET，脱离 Unity 测词法/语法/编译
  mod/
    manifest.xml
    ProbablyStolen.Scripts.dll
    Localization/en.csv, zh.csv
    scripts/example.pscript
```

> 关键：**Parser/Compiler 不依赖 UnityEngine**，可以脱离游戏单测；只有
> `Selectors/Actions/Console` 依赖游戏程序集。这一刀决定了后期能不能放心改语法。

---

## 4. 事件节点目录

### 4.1 原生 `ModHook` 钩子（v1 全部可挂，已核实名称）

| 分组 | 事件名 | 触发时机 |
|---|---|---|
| 日循环 | `waking_up_early/late` | 起床（新一天开始） |
| | `going_sleep_early/late` | 入睡（一天结束） |
| | `shutter_opened_early/late` | 卷帘门开（开店） |
| | `shutter_closed_early/late` | 卷帘门关（关店） |
| | `leaving_store_early/late` | 离开店铺场景 |
| | `returning_store_early/late` | 回到店铺场景 |
| | `nightly_services_early/late` | 夜间结算服务 |
| 顾客 | `customer_generate_very_early/early/normal/late/very_late` | 顾客生成管线（参数 `StoreClientManager`） |
| 物品 | `inventor_place_item_early/late` | 发明家/进货物品上架（参数 `List<GameItem>`） |
| 通宵 | `afterhour_arrive_early/late`、`afterhour_leave_early/late` | 通宵地点到达/离开（参数 locationId） |
| | `afterhour_event_started/ended` | 通宵事件开始/结束（locationId, eventId） |
| 进度 | `network_upgrade_unlocked`、`new_game_started`、`difficulty_applied` | 网络升级、新档、难度 |
| 加载 | `game_loaded_init/early/normal/late`、`mod_assets_loaded`、`mod_config_applied`、`loot_tables_loaded`、`loot_rolled` | 存档/资源加载 |
| 展示 | `create_tooltip_early/late`、`create_dev_tooltip_early/late`、`paper_opened` | UI 文本（v1 仅日志，不做副作用） |
| 目录 | `mod_item_directory_init` | 物品目录注册 |

**实现方式**：`ModHook.Instance` 持有的是私有字段（`private Action OnWakingUpEarly`），
没有公开 `event` 包装。因此在 `game_loaded_late` 之后用反射 `Delegate.Combine` 订阅，
`OnDisable` 用**同一个委托实例** `Delegate.Remove` 取消。必须在 `OnDisable` 里逐个
`-=`，否则重载 MOD 会重复触发（这是最容易踩的坑）。

优先用游戏自带的 `ModReflect.Get<Action>(ModHook.Instance, "OnWakingUpEarly")` 取委托，
而不是裸 `GetField(BindingFlags.NonPublic)`——前者是官方认可的访问路径，且对静态已知类型，
不涉及 `reflectionexternal` 能力。

### 4.2 已排除：内容事件（Harmony）

需求明确「只使用已公开的事件、不要 dynamiccode」，因此以下**都不做**：

| 想监听但做不到 | 原因 |
|---|---|
| 物品进出某个容器 | 需补丁 `GameInventory.UncheckedAccept/Expel`，Harmony 走 `DynamicMethod` |
| 顾客买走某件物品 | 需补丁成交链路 |
| 机器完成一次加工 | 需补丁各 `Machine*` 的产出方法 |

**替代做法**：把规则挂到最近的公开节点上（开店/关店/起床/入睡/离店/回店/夜间结算），
或让用户用 `pssh run <rule>` 手动触发一次。文档里必须把这条限制写清楚，避免用户以为
「物品一进背包就会自动触发」。

### 4.3 触发器语义

- 一个规则可挂多个事件：`on shutter_closed_late, waking_up_early`。
- 事件带的参数以只读形式暴露：`event.location`、`event.event_id`、`event.items`、`event.customer`
  （**不是用户变量**，只是事件字段，符合"不做变量"的约束）。
- 同一事件多规则按「文件名 → 规则出现顺序」稳定排序执行。
- 执行期间产生的物品变动**不再触发**其它规则（重入保护，深度计数器）。

---

## 5. 选择器与筛选条件

优先级：**P0 = v1 必做，P1 = v1 尽量，P2 = 后续**。

### 5.1 物品（`item(...)`）

| 条件 | 语法 | 底层 API | 优先级 |
|---|---|---|---|
| 标识符 | `id = "kids_backpack"` / `id ~ "backpack_*"` / `id in [...]` | `GameItem.identifier` | P0 |
| 显示名 | `name ~ "背包"` | `GetDisplayName(preferCustomName)`（**本地化文本，仅辅助**） | P1 |
| 实例锚点 | `uid = 12345` | `uniqueId` | P0 |
| 标签 | `tag = CONTRABAND_ITEM_TAG`（可多次） | `IsTag(string)` / `IsTag<T>` | P0 |
| 物品类型 | `type = WEAPON` | `IsGameItemType` / `itemTypes` | P0 |
| 特性 | `feature = "contraband"`、`feature_category = "..."` | `FindItemFeatureByID/ByCategory` | P1 |
| 当前估值 | `value >= 200` | `GetCurrentValue(markup, withChild, includeEvents, force, extra)` | P0 |
| 基础价值 | `base_value >= 100` | `unitBaseValue` / `GetBaseValue()` | P1 |
| 堆叠数量 | `count > 1` | `unitCount` | P0 |
| 占格大小 | `size <= 4` | `GetItemSize()` / `GetModifiedItemSize()` | P1 |
| 偷窃品 | `stolen = true` | `IsTag("STOLEN_TAG")`（**已核实**） | P0 |
| 偷窃热度 | `stolen_heat >= 10` | `STOLEN_VALUE_INT` 整数标签（**已核实**） | P1 |
| 违禁品 | `contraband = true` | `IsTag("CONTRABAND_ITEM_TAG")`（**已核实**） | P0 |
| 违禁等级 | `contraband_level >= 2` | `CONTRABAND_LEVEL` 整数标签（**已核实**，附 `CONTRABAND_LEVEL_HIGH` 等标签串） | P1 |
| 玩家所有 | `owned = true` | `IsTag("IS_OWNED_TAG")`（**已核实**） | P1 |
| 是容器 | `is_container = true` | `IsTag("CONTAINER_TAG")`（**已核实**） | P0 |
| 是机器 | `is_machine = true` | `itemTypes` 含 `MACHINE`（**已核实**） | P0 |
| 走私舱内 | `smuggler_bay = true` | `IsRootedInSmugglerBay()` | P1 |
| 损坏 | `broken = true` | `IsTag("BROKEN_MACHINE_TAG")` | P1 |
| 状态/条件 | `condition = "xxx"` | `IsConditionActive(id)` | P2 |
| 内含物品数 | `content_count > 0` | `FindAllChildItems().Count` | P1 |
| 所在根 | `in root(front)` | 由遍历路径给出 | P0 |
| 所在容器 | `inside container(...)` | 路径父节点 | P0 |
| 深度 | `depth = 1` | 遍历深度 | P1 |
| 待售摆放 | `placed_for_sale = true` | `IsInsideContainerPlacedForSelling()` | P1 |
| 武器/护甲属性 | `proficiency / manufacturer / damage` | `EnableProficiency` 等 | P2 |

> 标签是这套系统里最强的筛选维度（`TagSystem` 有数千个常量，`item.IsTag("...")` 直接可用），
> 建议 v1 就把「标签」做成一级语法，并在控制台提供 `pssh tags` 自动补全/枚举。

### 5.2 容器（`container(...)` / `root(...)`）

| 条件 | 语法 | 底层 | 优先级 |
|---|---|---|---|
| 具名根 | `root(front)` | `EmporiumEntry` 的 12 个成员 | P0 |
| 标识符 | `container(id ~ "backpack*")` | `GameInventory.identifier` | P0 |
| 容器类别 | `kind = grid` / `kind = slot` | `GameGridInventory` / `GameSlotInventory` | P1 |
| 父物品 | `held_by item(...)` | `GetParentItem()` | P0 |
| 插入锁 | `locked = false` | `IsInsertLocked()` / `IsRemoveLocked()` | P1 |
| 剩余空间 | `free >= 4` | `inventoryShape` 与已占格计算（**待验证**） | P1 |
| 深度 | `depth = 1` | 图遍历深度 | P1 |
| 内含匹配 | `has item(...)` | 对 `childItems` 求值 | P0 |
| 机器槽 | `machine(slot = 0)` | `MachineHelper.GetBodyStorage` | P1 |

**已核实的 12 个根**（`EmporiumEntry`）：
`inv`（随身）、`back`（后仓）、`back_counter`（后仓柜台）、`front`（前台）、
`doc`（证件/单据单格）、`showcase`（展示柜）、`trash`（垃圾桶单格）、
`hidden`（暗格）、`sold`（已售）、`vending_machine`、`vending_fountain`、`trashcan`。
另有 `drain`、`faucet`、`cassette_player`、`bazar_left`、`swap_buffer`、`afterhours`
可一并暴露（已核实字段存在）。

### 5.3 机器（`machine(...)`）

游戏里"机器"不是独立类型，而是**带机械窗口的 `GameItem`**，槽位通过
`contentWindow.childElement`（`MachineryPanelRow` 或 `GridPixelElement`）按索引取出。

| 条件 | 语法 | 依据 | 优先级 |
|---|---|---|---|
| 机器类型 | `type = MACHINE` | `itemTypes` 含 `MACHINE`（**已核实**，冰箱即 `["MACHINE"]`） | P0 |
| 机器族 | `tag = FRIDGE_TAG` / `id = "fridge"` | 具体机器的 `*_TAG`（如 `FRIDGE_TAG`） | P1 |
| 运行状态 | `powered = true` | 布尔标签 `is_machinery_powered`（**已核实**） | P1 |
| 耗电 | `draw >= 2` | 整数标签 `machinery_drawn_power` / `MACHINERY_DRAWN_POWER_BASE` | P2 |
| 损坏 | `broken = true` | `BROKEN_MACHINE_TAG` | P1 |
| 锁定 | `locked = true` | `LOCKED_WORKING_TAG` | P2 |
| 模块数 | `modules >= 2` | `MachineHelper.GetModules(machine).Count` | P2 |
| 电池 | `has_battery = true` | `GetBatterySlot` / `HasBattery` | P2 |
| 槽位寻址 | `slot = 0..n` | `GetBodyStorage(machine, i)`、`GetSlot(machine, i)` | P1 |

> **已核实的结构**：机器是普通 `GameItem`（如 `fridge`），其储物格位于
> `contentWindow.childElement` 的 `MachineryPanelRow` 中；冰箱实例的祖先链为
> `GameGridInventory → MachineryPanelRow → PixelWindow → GameItem(hypertech_bay) → …`。
> **仍需在 M0 验证**：`GetBodyStorage` 的 index 语义（输入是否恒为 0、输出是否恒为 1），
> 以及不同机器（冰箱/熔炉/打印机/水培）是否一致。

### 5.4 通用修饰

| 修饰 | 语法 | 说明 |
|---|---|---|
| 取反 | `not tag = X` | |
| 或 | `(type = FOOD or type = DRINK)` | 仅 `and/or/not`，无其它逻辑 |
| 排序 | `sort: value desc` / `sort: id` / `sort: size asc` | 决定批量顺序 |
| 截断 | `limit: 10` / `limit: all` / `limit: 50%` | |
| 去重 | `distinct: item` | 同一物品多路径只算一次 |

默认排序 = `uid asc`（**必须确定性**，否则同一份脚本两次跑出不同结果，没法排查）。

---

## 6. 脚本语言设计

### 6.1 形态

语言已重写为 SFM 风格的 `on … do … end` 块 + `take/put/forget/pour` 语句，完整语法见
[SCRIPT_SPEC.md](SCRIPT_SPEC.md)。当前形态的最小示例：

```text
-- 闭店后把前台的违禁品收进暗格，贵的先收
after shutter_closed when day >= 10 and front has contraband do
    take contraband where value >= 200 order by value desc from front
    put to hidden
end
```

### 6.2 三条不可动摇的设计约束

1. 无变量 / 无流程控制 → 文法里不存在 `let` / `if` / `for` / 函数。
2. `take` 只把物品登记进**待搬运队列**，`put` 才真正搬（SFM 语义）。
3. 所有移动走游戏原生放置逻辑，不自己算格子。

> 语法、地址、选择器、事件时机、错误语义，全部以 [SCRIPT_SPEC.md](SCRIPT_SPEC.md) 为准（v0.29）。

### 6.3 执行语义

> 已按 v0.29 定稿，细节见 SCRIPT_SPEC §7、§9；这里只列工程实现要点。

| 项 | 规则 |
|---|---|
| 队列 | `take` 入队不搬运；`put` FIFO 消费；`forget` 清空；块结束清空并记剩余 |
| 数量 | `take N` / `put N`，`per` 表示对每个地址各算一份 |
| 目标满 | `overflow skip`（默认，留队列）/ `stop`（中止本块）|
| 落位 | `slot auto`（原生寻位）/ `keep` / `index n` / `at x y` |
| 校验 | 每件搬运前复核：存活、仍在来源、`MayRemove`、目标有空 |
| 执行时序 | 事件回调内同步完成，逐件复核，返回前清理暂存 |
| 重入 | 块执行不递归触发其它块 |
| 确定性 | 默认 `uid asc`；块顺序 = 文件名 → 块序 |

### 6.4 错误模型

三类，互不混淆：

1. **加载期错误**（语法/未知事件/时机/字段/保留字/根写栏）：文件 + 行 + 列，
   该块不注册，其余照常；`pssh check` 查看。
2. **运行期解析失败**（地址不存在、物品已失效）：跳过该语句/该件，记日志。
3. **运行期动作失败**（装不下、不可移除）：按 `overflow` 处理并计数。

---

## 7. 解析器：自研 vs 复用

### 7.1 候选对比

| 方案 | 优点 | 缺点 | 结论 |
|---|---|---|---|
| **A. 自研声明式 DSL**（推荐） | 零依赖；语法为需求定制；错误信息可控；天然沙箱（没有循环/调用）；AST 可 JSON 化，未来给图形编辑器复用 | 要写 ~600–1000 行 + 单测；语法后期扩展要维护 | ✅ |
| B. MoonSharp（Lua） | 成熟；用户能写逻辑；热重载方便 | 多一个 ~1MB 程序集；必须做沙箱与指令预算（Lua 能写死循环，跑在主线程会卡死游戏）；变量/流程控制正是 v1 明确不要的；游戏对象 API 仍要自己包一层 | ❌ v1 |
| C. Jint / ClearScript（JS） | 同上，生态更大 | 同上，且体积/兼容性更差（Unity Mono） | ❌ |
| D. JSON/YAML 配置 | 无需解析器；机器友好 | 人读起来啰嗦；条件表达嵌套深；报错难定位 | ⚠️ 可作为 AST 序列化格式 |
| E. C# 脚本（Roslyn） | 表达力最强 | 需要编译/加载程序集，`dynamiccode` 能力几乎必被拒；安全边界为零 | ❌ |

### 7.2 为什么自研更划算

1. **难点不在解析。** 这套语言只有「规则块 + 谓词 + 一个动作」，文法不到 30 条产生式；
   真正的工作量在**选择器语义**（图遍历、标签、估值）和**执行安全**（回调耗时、重入、部分失败）。
   换成 Lua 并不能省掉这部分，反而要多写一层 C#↔Lua 绑定。
2. **需求 5 明确不要变量与流程控制。** 这正是通用脚本语言的核心价值；为一个不需要
   循环/变量的场景引入 Lua，是拿风险换用不上的能力。
3. **主线程安全。** 游戏逻辑必须在主线程跑。自研执行器可以硬性限制"每次触发最多 N 次移动"，
   Lua 则要额外做指令计数器 + 超时中断，还未必可靠。
4. **分发与安全。** 脚本会随 MOD/创意工坊传播。声明式 DSL 最多只能"搬东西"，
   而 Lua 脚本在权限模型里等同于任意代码。
5. **演进路径清晰。** 真到需要变量/条件分支那天，在同一文法上加 `let`/`if` 即可，
   不用推倒重来；AST 也能直接喂给未来的图形化编辑器（类似 SFM 的节点图）。

### 7.3 实现建议

- 词法：手写 `Lexer`（位置信息完整，报错友好）。
- 语法：递归下降 + Pratt 表达式解析（`and/or/not` 优先级）。
- 编译：AST → `Rule { EventMask, Predicate[], Action[] }`，谓词编译成 `Func<Ctx,bool>` 委托，
  避免运行时反复字符串比较。
- 测试：`tests/` 里对 Lexer/Parser/Compiler 做表驱动测试（输入文本 → 期望诊断/期望 AST），
  这部分**完全不需要启动游戏**，是投入产出比最高的测试。

---

## 8. 命令行菜单

游戏 Release 版没有控制台，方案：IMGUI 覆盖层（`OnGUI`），热键 **`I`**（F8 已被官方控制台占用，
可在 MOD 设置里改），`Esc` 关闭，支持历史记录（↑/↓）与 Tab 补全事件名/标签名。

命令前缀 **`pssh`**（与脚本扩展名 `.pssh` 同一套 shell 语感；`.pssh` 形似 `sh` / `pwsh`，一眼就知道是脚本）。

| 命令 | 作用 |
|---|---|
| `pssh help` | 命令列表 |
| `pssh list` | 已加载规则：文件、行号、事件、启用状态 |
| `pssh reload [file]` | 重新扫描 `scripts/`，输出诊断汇总 |
| `pssh events` | 44 个事件名 + 当前挂了几条规则 |
| `pssh tags [前缀]` | 枚举可用标签（分页） |
| `pssh find item(...) [in root(front)]` | 只读：打印命中物品（id/名称/数量/估值/位置） |
| `pssh containers` | 只读：打印 12 个根 + 内含 inventory + 机器槽 |
| `pssh test <rule>` | 干跑：会搬哪些、目标能否容纳 |
| `pssh run <rule>` | 立即执行一次（无视事件，只跑 when） |
| `pssh enable/disable <rule>` | 持久化到 MOD 配置 |
| `pssh trace on/off` | 打印每次触发/求值结果 |
| `pssh stats` | 本次会话：触发次数、移动成功/失败、耗时 |

> 命令解析复用 DSL 的 Lexer（`pssh find item(tag = X)` 直接走同一套选择器语法），
> 避免出现"两套查询语法"。

---

## 9. 分阶段实施计划

> ⚠ 本节已被 [DEV_TEST_PLAN.md](DEV_TEST_PLAN.md) §8 取代（那里按 Core / Selector / Provider
> 三层重新排了阶段与门禁）。下表保留为早期估算与历史参考。

| 阶段 | 内容 | 验收标准 | 预估 |
|---|---|---|---|
| **M0 事实校验** | ① `ModHook` 私有委托用反射订阅/退订是否可行（**这是唯一事件来源，必须先跑通**）② `GetBodyStorage` index 语义（冰箱/熔炉各验一次）③ `concealed`（隐蔽）的实际判定方式 ④ 容器物品的 `contentWindow` → `GameInventory` 稳定取法 ⑤ `GameInventory.FreeSlotCount` 之类容量接口是否存在 | 5 个问题都有明确结论，写进本文附录 | 0.5–1 天 |
| **M1 骨架** | `IMod` 生命周期、manifest、能力声明（`files`）、日志、IMGUI 控制台、`I` 开关 | MOD 能加载/卸载；控制台能开；`pssh help` 有输出；卸载后无残留订阅 | 1–2 天 |
| **M2 选择器（只读）** | 图遍历、物品/容器/机器选择器、`pssh find` | 面对 1400+ 物品的存档，`pssh find tag=CONTRABAND_ITEM_TAG` 结果与 `query_items` 一致；耗时 < 100ms | 2–3 天 |
| **M3 事件桥** | 反射订阅 44 个钩子、TriggerIndex、trace、重载安全 | 游戏内开关店/睡觉触发日志；热重载 MOD 10 次不重复触发 | 1–2 天 |
| **M4 执行器** | 快照、`move`、槽位策略、数量、overflow、同步执行、重入、dry-run | 手动 `pssh run` 能把前台物品搬进背包/暗格；`pssh test` 与实际结果一致；失败有原因 | 2–3 天 |
| **M5 DSL** | Lexer/Parser/Compiler、诊断、`pssh reload`、示例脚本 | 语法错误定位到行列；5 个示例脚本全部跑通；单测覆盖主要文法 | 2–4 天 |
| **M6 硬化** | 回调耗时调优、错误去重、本地化、README、边界用例 | 连续挂机 3 个游戏日无异常；异常脚本不会导致存档损坏 | 2–3 天 |
| 合计 | | | **10–17 人日**（去掉 Harmony 支线后略降） |

> M2 与 M5 可以并行（前者依赖游戏，后者纯 .NET）。M4 之前不要写 DSL，
> 否则会先被语法细节拖住，而真正难的是搬运语义。

---

## 10. 风险与待验证清单

| # | 风险 | 影响 | 处理 |
|---|---|---|---|
| 1 | 只有 44 个生命周期钩子，没有内容事件 | 用户可能期待「物品一进背包就触发」，实际做不到 | 文档与 `pssh help` 明示；提供 `pssh run <rule>` 手动触发；把规则设计成「节点批处理」 |
| 2 | `ModHook` 私有委托靠反射订阅，游戏更新改字段名 | 事件全挂 | M0 先做订阅/退订冒烟；启动自检 44 个字段，缺失即降级并明确报错；字段名集中在一张表 |
| 3 | 网格/形状搬运语义（旋转、堆叠、占格）与预期不符 | 搬不进去/位置奇怪 | 只用原生 `TryAcceptAll` + `TryFindOneValidInventorySlot`，不自写放置逻辑 |
| 4 | 机器槽位索引语义不统一（输入/输出是否恒为 0/1） | 机器规则只能按显式索引写 | M0 用冰箱 + 熔炉各验证一次；v1 允许直接写 `slot = 0/1`，符号名 `input/output` 作为待验证的别名 |
| 5 | 遍历全店开销（1400+ 物品，深度嵌套） | 卡顿 | 按需遍历 + 单次触发内缓存 + `max_nodes` 上限 |
| 6 | 本地化显示名不稳定（中文/英文） | `name` 筛选失效 | `name` 标注为辅助条件，主键永远是 `id`/`tag` |
| 7 | 脚本执行中断导致物品"消失" | 存档风险 | 移动前预检、失败回滚到原 inventory；绝不在执行中 `Destroy` |
| 8 | 测试存档被写坏 | 丢进度 | 当前 4 号档**只读**，只用于采样；需要写测试时先提示用户备份存档、移除可能干扰 MCP 的 MOD，再动 |

---

## 11. 决策记录

| # | 决策 | 状态 |
|---|---|---|
| 1 | 事件来源只用 `ModHook` 44 个原生钩子，不碰 Harmony / `dynamiccode` | ✅ 已定（2026-12-10） |
| 2 | v1 只做 `move` | ✅ 已定 |
| 3 | 命令行前缀 `pssh` | ✅ 已定 |
| 4 | 脚本管理器快捷键（默认 `I`，可在游戏按键设置中改绑；F8 是官方控制台） | ✅ 已定 |
| 5 | 4 号档只读；需要写测试时先提示用户备份存档并精简 MOD | ✅ 已定 |
| 6 | 语言关键字用英文（`rule/on/when/move`）+ 标签原名 | ⏳ 待定 → [SCRIPT_SPEC §10](SCRIPT_SPEC.md) |
| 7 | 脚本文件扩展名（暂定 `.pscript`） | ⏳ 待定 → SCRIPT_SPEC §10 |
| 8 | 规则是否需要显式 ID / 优先级 / 默认顺序 | ⏳ 待定 → SCRIPT_SPEC §10 |
| 9 | 事件字段（`event.location` 等）算不算违反「不用变量」 | ⏳ 待定 → SCRIPT_SPEC §10 |

---

## 附录 A：已核实的根容器（`EmporiumEntry`）

`invElement`(随身) · `backInvinvElement`(后仓) · `backInvinvElementCounter`(后仓柜台) ·
`frontInvinvElement`(前台) · `docInvElement`(单据) · `showcaseElement`(展示柜) ·
`trashInvElement`(垃圾) · `hiddenElement`(暗格) · `soldElement`(已售) ·
`vendingMachineElement` · `vendingFountainElement` · `trashcanInvElement` ·
`drainInvElement` · `faucetElement` · `cassettePlayerElement` · `bazarLeftinvElement` ·
`swapBufferElement` · `afterhourWindow`

## 附录 B：可能的实现顺序（给实现者看的一页纸）

1. 反射表：`ModHook` 字段名 → 事件名。
2. 图遍历器：`GraphNodeStorage` BFS，带 root/depth 标记。
3. `ItemSelector`：先只支持 `id/tag/type/value/count` 五个条件。
4. `pssh find`：把选择器结果打印出来，与 `query_items` 对拍。
5. `MoveAction`：`Expel` + `TryAcceptAll`，加 dry-run 分支。
6. Lexer/Parser：先只认 `rule/on/when/do/move`。
7. 事件桥：先只挂 `shutter_closed_late` 一个事件验证。
8. 逐个补齐筛选条件和事件。

## 附录 C：运行中游戏采样到的真实物品/标签（用于对拍）

冰箱（机器）：

```text
itemId      = "fridge"        displayName = "冰箱"
itemTypes   = ["MACHINE"]
tags        = FRIDGE_TAG, MACHINE, machinery, CONTAINER_TAG, IMPORTANT_TAG,
              IS_OWNED_TAG, MACHINE_RECHARGABLE_TAG, is_machinery_powered(bool),
              machinery_drawn_power(int=2), FRIDGE_POWER_UPGRADE_COUNT_TAG(int=7),
              FRIDGE_STORAGE_UPGRADE_COUNT_TAG(int=7)
ancestors   = GameGridInventory → MachineryPanelRow → PixelWindow → hypertech_bay → …
```

一次性钥匙卡（违禁 + 偷窃）：

```text
itemId      = "cmd_keycard"
itemTypes   = ["CONTRABAND", "ACCESS_CARD"]
tags        = STOLEN_TAG, STOLEN_VALUE_INT(int=39), CONTRABAND_ITEM_TAG,
              CONTRABAND_LEVEL(int=3, "CONTRABAND_LEVEL_HIGH"), IS_OWNED_TAG
```

背包（容器，样例为目录 id）：`kids_backpack` / `backpack_large` / `backpack_medium`，
预期携带 `BACKPACK_TAG` 与 `CONTAINER_TAG`（后者已在冰箱上核实，前者待抽样确认）。

