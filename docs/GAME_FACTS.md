# Probably Stolen 游戏事实与探测结论（Storehand 对照版）

> **状态**：现行实现依据，2026-12-20 整理。合并归档中的 `GAME_ENUM_MAP.md`、`ROOT_REGISTRY_P0_PROBE.md`、
> `OUTDOOR_EVENT_PROBE.md`、`EVENT_FRAME_PROBE.md` 的有效结论，并以当前源码
> `src/Storehand.Core/Lang/{RootNames,EventTable}.cs`、`src/Storehand.Game/Select/{RootRegistry,Selector}.cs`、
> `mod/config/scenes.json`、`src/Storehand.Game/Events/EventBridge.cs` 为准，剔除已废弃的场景名和实现建议。
>
> 范围：游戏自身结构只记录已由安装程序集或实机探测支持的结论；Storehand 如何暴露这些对象以源码为准。
> 原始截图、完整物品树和逐条探测过程只在 [`归档/`](归档/README.md) 保留，不是现行规范。

## 1. 基线与证据

| 项 | 值 | 证据 |
|---|---|---|
| 游戏版本 | Probably Stolen 1.0.1.5 | `get_game_status`、`get_development_environment` |
| 运行时 | Unity 2021.3.45f2，Mono，`Assembly-CSharp.dll` | 同上 |
| 本次探测桥 | PS Bridge Lite 0.6.0 / `0.6.0-lite.2`，`http://127.0.0.1:18775/mcp` | `/bridge/status` 核对 `instanceId` 后调用 |
| 游戏程序集 SHA-256 | `7736DA3FF7D3278D7EEA21E7205D1B19FEF173643C4F86CAD034C829B9997D6D` | 2026-12-20 重新计算；与 12-18 静态探测同值 |
| MOD 标识 | `storehand`；程序集 `Storehand.dll` + `Storehand.Core.dll`；版本 `0.0.1` | `mod/manifest*.xml`、`BuildInfo.cs` |

证据类型分开看：

- **实机只读**：2026-12-20 用 Lite 加载测试槽 6（`day=121`，`playerLocation=IN_STORE`）后调用 `get_game_status`、`query_items`、`query_localization`；`inv` 首页可读、`machine_bay_ext` 原生 UID 2865/7850、中文名“机器区（扩建）”，物品名和系统表可查。写操作未用于验证本文。
- **实机自检**：同日用当前源码重建 dev 版，在测试槽 6 跑 `all`，20:10 回归共 120 通过、0 失败、0 跳过，Core 73/73。见 [TESTING.md](TESTING.md)。
- **静态探测**：对上述哈希的游戏程序集反编译/读 IL。旧记录中的偏移只在同哈希时有效；哈希改变须按方法名重查。离线导出、旧存档树只是当时样本，不代表当前存档。

## 2. 场景判定与可达根

`RootRegistry.Current()` 仅在活动场景为 `InventoryScene`、`EmporiumEntry.Instance` / `PlayerStore.Instance` / `MapUIManager.Instance` 都存在时给根集合，否则为空。**先判是否外出**：`MapUIManager.IsOutside` 为真时只看 `MapUIManager.Current.Id`；不能只看 `playerLocation`（配给站、拾荒场到场后它仍可能是 `IN_STORE`）。未外出时还要求 `playerLocation.ToString() == "IN_STORE"`，再按 `storeState` 分开关门。

| 场景 id | 匹配条件 | `scenes.json` 中 `default` 顺序（即该场景可达根） |
|---|---|---|
| `store_open` | 店内且 `storeState == 1`（OPEN） | `inv, back, front, showcase, doc, hidden, trashbin, vending_machine, vending_fountain, faucet, drain, cassette_player, backpack` |
| `store_closed` | 店内且 `storeState == 0`（CLOSED）或 `2`（MORNING） | `inv, back, showcase, doc, hidden, trashbin, faucet, drain, cassette_player, backpack` |
| `inventor` | 外出且地点 `dr_jackson` | `ground, pocket1, pocket2, backpack_slot, backpack, back, front, counter` |
| `commissary` | 外出且地点 `commissary` | `ground, pocket1, pocket2, backpack_slot, backpack` |
| `dumping_ground` | 外出且地点 `dumping_ground` | `ground, pocket1, pocket2, backpack_slot, backpack` |

- 地点常量还有 `vanilla`，但游戏只注册了上述三个地点。其他 MOD 地点、未知 id、旅行过渡（`Current == null`）、读取异常、菜单/未载入：**零可达根**，不清空为默认店内，不推断 fallback。
- 打烊时 `front`、两台自动售货设施不可达。外出时店内 `inv` 等不可达；三处外出地点均可用 `ground/pocket1/pocket2/backpack_slot/backpack`，发明家另有 `back/front/counter`。
- `store_closed` 的列表虽含 `backpack`，但店内没有 `backpack_slot`，所以装备背包在店内解析为空；这是当前实现组合后的实际结果。全局找背包用 `:root #BACKPACK_TAG`。
- 根配置来自 `mod/config/scenes.json`（`match.location` 可为字符串或数组，可选 `storePhase` 过滤）；根和事件别名由 `mod/config/i18n/index.json` 登记，分别来自 `script/root` 与 `script/event` 域。全局入口兼容中文别名，脚本按声明语言绑定。当前随附别名基表含中文：`inv=随身/仓库/物品栏`、`back=后台/后仓`、`front=前台`、`counter=柜台`、`doc=单据`、`showcase=展示柜`、`hidden=暗格`、`trashbin=垃圾桶`、`vending_machine=自动售货机`、`vending_fountain=自动售水机`、`cassette_player=磁带机`、`faucet=水龙头`、`drain=下水道/排水口`、`ground=地面`、`pocket1=口袋1`、`pocket2=口袋2`、`backpack=背包`、`default=默认`。没有 `root.backpack_slot` 中文别名，也没有单独的 afterhours 场景/根。

## 3. 根名对应的游戏对象

`Selector.BindScene` 只注册当前场景列表中的名字；下表是游戏对象与成员。

| 根名 | `EmporiumEntry` 成员 / 窗口 | 实际含义 |
|---|---|---|
| `inv` | `invElement` / `invWindow` | 随身库存（样本 24×10 大网格） |
| `back` | `backInvinvElement` / `backInvWindow` | 内侧/后台柜台（样本 18×4）；游戏日志 `back counter full` |
| `front` | `frontInvinvElement` / `frontInvWindow` | 前台柜台（样本 18×4）；日志 `front counter full`，顾客侧 |
| `showcase` | `showcaseElement` / `showcaseWindow` | 展示柜，只收可展示物品 |
| `hidden` | `hiddenElement` / `hiddenWindow` | 暗格，样本 2×2 |
| `ground` | `afterhourInventory` | 外出地面的库存，样本 12×9，仅自有物品 |
| `pocket1` | `afterhourPocketSlotInvLeft` | 外出装备栏“口袋 #1”的库存 |
| `pocket2` | `afterhourPocketSlotInvRight` | “口袋 #2”的库存 |
| `backpack_slot` | `afterhourPocketSlotInvBackpack` | 装备背包槽（样本 3×3，槽内物品需 `BACKPACK_TAG`）；内部槽名 |
| `doc` | 槽 `docInvElement` → 游戏家具/物品的内部库存 | 单据/文件柜实际网格 |
| `trashbin` | 槽 `trashInvElement` → 槽内 `trashcan` 家具的 content grid | 真正垃圾区，升级不改根名 |
| `cassette_player` | 槽 `cassettePlayerElement` → 家具内部库存 | 磁带机，有 `storage`/`cassette` 等栏 |
| `vending_machine` | 槽 `vendingMachineElement` → 内部库存 | 自动售货机 |
| `vending_fountain` | 槽 `vendingFountainElement` → 内部库存 | 自动售水机 |
| `faucet` | 槽 `faucetElement` | 水龙头端点，只作 `pour` 来源，不是普通储物 |
| `drain` | 槽 `drainInvElement` | 排水口端点，只作 `pour` 目标，不是普通储物 |

要点：

1. **可进入的库存 ≠ 根名对应的槽位。** `doc/trashbin/cassette_player/vending_machine/vending_fountain` 等在 `EmporiumEntry` 先挂在家具槽里，Selector 取槽内家具后进入其内容库存。只有内部槽名（`doc_slot`、`trashbin_slot`、`vending_machine_slot`、`vending_fountain_slot`、`cassette_player_slot`、`faucet_slot`、`drain_slot`、`backpack_slot`）才直接取安装槽。它们没有公开中文别名、诊断会脱敏 `*_slot`，但当前 `RootNames.Names` 与 `Selector.Root` 接受原始名作为脚本入口（`CompilerTests R01` 验证 `take * from doc_slot`、`backpack_slot::0` 报栏错误）；旧设计称“隐藏槽位名不作为脚本入口”与源码不符。普通玩家脚本应优先用公开根，理解 `backpack` 等虚拟根时需要知道其内部经这些槽解析。
2. **`counter`（虚拟）** 依次合并当前可达的 `back`、`front`，按库存去重；发明家同时有前后台，店内打烊时前台不可达。**`default`（虚拟）** 是当前场景配置的默认根序列，不含自身。**`backpack`（虚拟）** 只取装备槽内第一件自有 `BACKPACK_TAG` 物品，再展开其可访问栏；不聚合其他库存中的背包。显式 `backpack` 可用名字查找；`ground/pocket1/pocket2/backpack_slot` 是配置里的普通规范根，不是硬编码的 `afterhours_*` 旧名。
3. 外出区域的地面、两个口袋、背包槽是 `afterhourWindow` 下并列的四个独立 `GameSlotInventory`，不是地面库存的 pane。`pocket1/pocket2/backpack_slot` 的中文标题只是 UI 标题，不是栏 role。
4. 不存在的脚本根：`afterhours`、`afterhours_ground`、`afterhours_pocket1`、`afterhours_pocket2`、`afterhours_backpack`、`back_counter`、`trash`、`trashcan`、`sold`、`bazar_left`、`swap_buffer`。探测/图导出工具可能保留这些原始枚举字段，不代表脚本可寻址。当前规范根全集由 `RootNames.cs` 的 `Names` 为准（另有 `default`、`counter` 虚拟名）。

## 4. 垃圾桶、安装槽与升级

- `trashInvElement` 是 **1 格槽位**，里面固定放着 `trashcan` 家具（实例 UID −102，家具自身有内容窗）。真正的垃圾区是家具的 content grid：未升级 `10×10`，升级 `TRASHCAN_UPGRADE` 后 `17×10`。升级只改容量/形状，不把根改名。
- `EmporiumEntry.trashcanInvElement` 读档后可能为空/失效（旧存档实机已复现），不能用于存储或判升级。可靠来源是活的 `trashcan.contentWindow.child`、`NetworkUpgrade.IsTrashcanUpgradeUnlocked()` 或扫描形状。当前 Selector 的 `trashbin` 走活的槽内家具内容库存，所以空桶时也不切换成另一根。
- 同类家具槽需先取槽内物品再进内部；`trash`/`trashcan` 不是升级前/后的两个根，P0 早期方案里基于 `binState` 或回退 `trashcanInvElement` 的做法已废弃。

## 5. 原生钩子、事件边界与同步性

Storehand 的桥订阅 **13 个 `ModHook` 成员**：10 个向脚本开放 + 3 个内部生命周期钩子（`OnGameLoadedInit`、`OnNewGameStarted`、`OnGoingSleepLate`，只供脚本存储/存档生命周期使用）。实机加载日志：`hook probe: hook=yes members=13/13 script=10 internal=3 type=ModHook`。

| 公开语义事件 | `before` → `after` 的原生阶段 | 同一次游戏流程中观察到的顺序 |
|---|---|---|
| `open_store` | `OnShutterOpenedEarly` → `OnShutterOpenedLate` | `StoreShutterButton.OnShutterDoorOpenMorning`：Early → 开店物品/许可/奖励 → Late |
| `close_store` | `OnShutterClosedEarly` → `OnShutterClosedLate` | `EndAndClose`：Early（仍 OPEN）→ 清理/关店逻辑（部分分支启动 WaitAndDo 协程，不保证已结束）→ Late（已进 CLOSED） |
| `travel` | `OnAfterhourArriveEarly` → `OnAfterhourArriveLate` | `MapUIManager.Travel` 回调：Early → `OnGoingOutside`、切换地点、`Arrive` → Late |
| `return` | `OnAfterhourLeaveEarly` → `OnAfterhourLeaveLate` | `MapUIManager.ReturnNow` 回调：Early → 关闭地点面板/`Leave`/`OnReturning` → Late |
| `sleep` | `OnGoingSleepEarly` → `OnWakingUpLate` | 前在 `PlayerStore.EndNight`：日终统计 → Early → 夜间处理 → `GoingSleepLate`；后在 `StartOfDayUIManager.OpenUI`：晨间报告/检查 → Late |

- `before sleep` 是夜间设备结算前可调整库存的同步点；`after sleep` 已在次日晨间，不能当前一晚结算前使用。两者不保证成对记录。
- **游戏只在原生调用点同步 Invoke 回调，不等待协程、下一帧或异步任务。** `FireOn* → SafeInvoke → 逐个 Invoke`；开/关店、睡眠用 `System.Action`，外出/返回用 `Action<string>`，均无任务返回值/完成回调。当前实现因此在回调内同步执行完整个块，不分帧、不试图拦截/延迟游戏结算。
- 过夜顺序（`PlayerStore.EndNight`）：`GetTotalEstimatedValue`、`RunStats.OnDayEnded` 已先执行 → `GoingSleepEarly`（脚本同步调整库存）→ Reactor 供能/电力状态 → `FindAllNightItems` 的第一轮 `onCycleEndEarlySlotItemFunc`（Reactor、Alarm、RAS）→ `HandlePower` → 夜间化学模拟/清理冷藏标记/传输 → 重扫后的 `onCycleEndSlotItemFunc`（Fridge、Furnace、Purifier、Recharger、Hydroponic、Recycler）→ 再传输/重扫的 `onCycleEndLateSlotItemFunc`（AutoButcher、VendingFountain）→ 最后传输与 `MachineFridge.HandleColdFeatureExpiry`。三次设备扫描都在钩子返回后。脚本迟到无法改变已提交给日终统计的数值，也不能假定单靠延迟某个钩子会让所有设备按旧顺序等待。
- 以上静态顺序限定正常过夜与已核对调用链；不证明独立计时设备、手动启动、其他 MOD 自定义结算或真实耗时。同步执行可能延长当前帧，应测量整批查询/搬运耗时，不能阻塞主线程等下一帧。

## 6. 配置读取与官方入口（游戏 API）

- `ModHelper.IsOutsideStore()` / `ModHelper.GetCurrentAfterhourLocationId()` 是公开封装，分别读 `MapUIManager.IsOutside` 与 `Current.Id`（不在外出时为空串）；当前 RootRegistry 直接做等价判断并额外用活库存/场景守卫。
- 玩家构建通过 `ModHelper.ReadModFileText(modId, "config/…")` / `ModFileExists` 读本 MOD 目录配置，**不需要 `files` 能力**。直接 `System.IO.File/Directory` 会被扫描器判为 `files`；`mod/manifest.xml` 为空能力，dev manifest 才声明 `files` 供自检/图导出写仓库报告。脚本运行时/存档快照走 `ModHelper` mod-data 文件与 modData 接口（见 [SCRIPT_MANAGER.md](SCRIPT_MANAGER.md)）。
- 游戏 `PlayerStore.playerLocation` 仅 `IN_STORE` / `INVENTOR` 两类，不能独立区分配给站/拾荒场；`storeState`：`CLOSED=0`、`OPEN=1`、`MORNING=2`。打烊判定必须涵盖 `CLOSED` 与 `MORNING`。
- 玩家构建不注册 F8/Quantum Console 自定义命令，不依赖 `dynamic-code`；Harmony 由游戏提供，Storehand 只在 `PlayerStore.SaveGame` 上用 Prefix 提交脚本快照，事件桥不用 Harmony 补丁。

## 7. 复测方法

1. 先读 `http://127.0.0.1:18775/bridge/status`，核对 `edition=lite`、`releaseId`、`instanceId`、`bridgeStartedAtUtc`；多实例旧文件不可盲用。`get_game_status` 进存档后应有 `ready=true`、槽号、`worldId`、`day`、`playerLocation`。
2. 实机只读：`query_items` 按根看物品，`query_localization` 看 `Item` / `Mechanic` / `UI` 等原生表；写探测只用备份过的测试档，用 `open_test_session`/`close_test_session` 或仓库自带开发 harness。Lite 的 `query_probes` 只查示例，不能执行动态探针或热重载 MOD。
3. 根/库存树：`tools/roottree/roottree.cmd --url http://127.0.0.1:18775/mcp`（逐实例、不折叠）；需要游戏内部 `MachineryPanelRow` 等精确 tab 图时用 dev 图导出，输出 `Mods/Storehand/graphdump.json`。这些工具的桥原始根枚举可能与 Storehand 脚本根名不同，以本文与源码为准。
4. 静态复查：反编译工具和 IL 扫描说明见 [tools/Dump/README.md](../tools/Dump/README.md)；程序集版本/哈希变化先记录新基线，再按方法名重查，不沿用旧偏移结论。游戏存档、MOD 安装物和临时导出均不入库。

> 范围说明：本文第 1–7 节保留 2026-12-20 的 Storehand 基线。2026-12-25 在游戏 1.0.2.2 上另行核对的[老鼠遗传、繁殖与基因评级](MOUSE_GENETICS_AND_BREEDING.md)记录于独立专题（含第三方 Item Details 的字母评级），不把其程序集哈希或第三方行为混入本文旧基线。
>
> 已知的旧文档不一致、未覆盖项与本次处理方式集中记录在 [DOC_CLEANUP_REPORT.md](DOC_CLEANUP_REPORT.md)。
