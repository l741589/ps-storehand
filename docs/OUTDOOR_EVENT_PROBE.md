# 外出根与事件实测记录

2026-12-14，游戏 1.0.1.5，脚本规范 v0.40。对照 [§6.4、§8.4、§8.5 和附录 A](SCRIPT_SPEC.md) 及 [根注册表设计](ROOT_REGISTRY_PLAN.md)。本文记录当前行为，不改动规范。

## 外出根

到场稳定后，三处的根集合和库存引用均符合设计。用 `Selector.ResolveAddresses` 对比游戏库存对象，同时核对默认来源去重。下表数字是展开后的独立库存数，包含随行背包槽。

| 地点 | 游戏 ID | 空槽 | 带一个背包 | 柜台 | 店内 inv |
|---|---|---:|---:|---|---|
| 发明家 | dr_jackson | 6 | 7 | back → front | 不可达 |
| 配给站 | commissary | 4 | 5 | 空 | 不可达 |
| 拾荒场 | dumping_ground | 4 | 5 | 空 | 不可达 |

- 三处的 `ground`、`pocket1`、`pocket2`、内部根 `backpack_slot` 分别命中 EmporiumEntry 的 `afterhourInventory`、`afterhourPocketSlotInvLeft`、`afterhourPocketSlotInvRight`、`afterhourPocketSlotInvBackpack`。
- 空槽时本次场景中 `backpack` 为空。携带时它的第一项等于槽内物品的内部库存。未验证多个嵌套背包的相对顺序。六次采样时地面均为空，验证范围为寻址，不涵盖拾荒掉落后的搬运。
- 发明家后台和前台分别命中 `backInvinvElement`、`frontInvinvElement`。两轮前台分别有 54、50 件非自有物品，进入 `AllLiveItemsGraph` 的数量均为 0。
- 配给站、拾荒场到场后 `playerLocation` 仍是 `IN_STORE`。保留 `RootRegistry.Current` 对 `MapUIManager.IsOutside` 和 `Current.Id` 的优先判断。

## 一次外出实际发生的事件

第二轮先打开地图再出发，三个地点均观察到以下顺序。同一行的 Early、Late 各一次。

| 操作 | 钩子顺序 | 脚本可见的根 |
|---|---|---|
| 打开地图 | leaving_store Early → Late | 打烊店内 |
| 开始前往 | afterhour_arrive Early | 打烊店内 |
| 地图关闭并切换 | returning_store Early → Late，随后 leaving_store Early → Late | 打烊店内 |
| 发明家准备货品 | inventor_place_item Early → Late | 发明家，第二轮两次参数均为 1692 项的列表 |
| 完成到场 | afterhour_arrive Late | 目的地 |
| 开始离场 | afterhour_leave Early | 目的地 |
| 回到店内 | returning_store Early → Late | 发明家回程 Early 无根，其余均为打烊店内 |
| 完成离场 | afterhour_leave Late | 打烊店内 |

`MapUIManager.OnGoingOutside` 会调用 `CloseUI`，其中又有 `OnArriveStore`。第一轮直接 Travel，少了打开地图的那一对 leaving_store。第二轮一次往返的 `on leaving_store` 会执行 4 次，`on returning_store` 收到 4 次，发明家回程跳过其中 1 次。此时地图已清空 Current，玩家位置仍是 INVENTOR，符合未知场景静默跳过的要求。

需要操作外出物品时优先用 `after afterhour_arrive` 和 `before afterhour_leave`。需要等返店物品转移完成时用 `after afterhour_leave`。按游戏 ReturnNow 的调用顺序，returning_store Late 仍在外出库存收回之前。

## 事件覆盖与差异

游戏 ModHook 的 45 个委托中，EventBridge 订阅 32 个，和 EventTable 的 15 组原生事件逐名匹配。实测桥收到其中 31 种，27 种至少有一次执行了无条件脚本。另测 MOD 的 test 事件。两轮均无测试块因异常禁用。

| 事件 | 本次结果 |
|---|---|
| game_loaded | 两次冷启动均收到 Init、Early、Normal、Late。四个时机均为 0 块且执行器尚未创建。随后 world ready 才加载 8 块。冷读档脚本不会执行，未测同进程换档 |
| new_game_started | 只核对了订阅、编译和 NewGameData.GivePerkStartingItems 的调用点。未创建新档，未验证脚本能否及时加载 |
| leaving_store、returning_store、afterhour_arrive、afterhour_leave、inventor_place_item | 详见上表。发明家放货本次按列表触发一对回调 |
| afterhour_event_started、afterhour_event_ended | 在店内调用 AfterhourEvents.Start / End 使 georgio_assistance 开始和结束，各执行一次。BeginDay 又收到一次结束。此类事件与旅行到离场相互独立 |
| going_sleep、nightly_services | 睡觉 Early → 夜间服务 Early、Late → 睡觉 Late。最后一次已为 MORNING |
| waking_up | Early、Late 均在 MORNING，使用店内打烊根 |
| customer_generate | 开门过程中一个顾客依次触发 VeryEarly、Early、Normal、Late、VeryLate，均在 MORNING，尚无营业前台 |
| shutter_opened、shutter_closed | 开门两个时机都为 OPEN。打烊 Early 为 OPEN，Late 为 CLOSED |
| test | 调用 TriggerTestEvent 按脚本名命中一次，未测试菜单按钮 |

**事件字段没有传给脚本。** 第二轮每次到场 Late 都带正确的原生地点 ID，无条件块正常执行。以下条件块及另两个替换地点 ID 的版本全部编译成功，三个地点共 9 次条件检查全跳过，包括应命中的 3 次。

```text
on afterhour_arrive_late when event.location = "dr_jackson" do
    forget
end
```

[EventBridge](../src/Storehand.Game/Events/EventBridge.cs) 的带参回调只传递钩子名，[CondEvaluator.TryRead](../src/Storehand.Game/Exec/CondEvaluator.cs) 遇到 IsEventField 直接返回 false。§8.5 的字段读取尚未实现。示例字段 location 和附录参数名 locationId 的对应关系也需明确。

**定义待校正。** §8.4 的 `on` 绑定全部时机与实测一致，附录 A 的 10 个双时机事件均漏列 `on`。附录排除清单还缺 OnGameOver，实际排除 13 个。EventBridge 注释中的参数计数应为 18 个无参、12 个单参、2 个双参。新增 [C2-15](../tests/Storehand.Core.Tests/CompilerTests.cs) 覆盖 16 组事件与 6 个时机词的编译组合、精确钩子和别名。

## 测试方法与边界

在当前槽位第 122 天打烊后，用临时开发构建在内存里替换已加载的规则，每组一条只含 `forget` 的 `on` 规则。记录 StorehandMod 收到的原生钩子、根、块数和 BlockExecutor 返回的 Skipped。两轮均临时把当晚外出次数从 1 调到 3，调用游戏 Travel 和 ReturnNow。第二轮先 OpenUI 并设置 selectedBackpack。第一轮另调用 EndNight、BeginDay、晨间 UI、OpenShutter、EndAndClose，推进至第 123 天。未直接调用 FireOn 模拟事件。

本地筛选日志在 `test-results/outdoor-events-save4-d122/`，第一轮为 `trace.txt`，第二轮为 `trace2.txt`。复测前应备份当前主档、全部对应历史文件、索引及脚本快照。日程方法会触发自动存档及历史轮换。

## v0.41 事件契约决议（2026-12-15）

以上是 v0.40 实现的实测记录。后续按这些结论把脚本事件收敛为下列契约，完整规范见 [SCRIPT_SPEC.md](SCRIPT_SPEC.md) §8.4、§8.5 和附录 A；v0.41 实现与 Core 测试已同步迁移，本文保留原实测基线。

| 英文名 | 中文名 | `before` → ModHook | `after` → ModHook |
|---|---|---|---|
| `open_store` | `开店` | OnShutterOpenedEarly | OnShutterOpenedLate |
| `close_store` | `关店` | OnShutterClosedEarly | OnShutterClosedLate |
| `travel` | `出发` | OnAfterhourArriveEarly | OnAfterhourArriveLate |
| `return` | `返回` | OnAfterhourLeaveEarly | OnAfterhourLeaveLate |
| `sleep` | `睡觉` | OnGoingSleepEarly | OnWakingUpLate |

- 只有这 5 个公开语义事件；每个只接受 `before` / `after`。英文名是标准名，中文别名与根别名共用本地化配置加载，代码不内置中文事件名。`before sleep` 是睡觉前，`after sleep` 是完成起床及晨间报告后；不再公开 `going_sleep Late`、`waking_up Early`。
- `on` 只接上表背后的 10 个具体原生钩子（使用 `shutter_opened_early`、`afterhour_arrive_late` 这类脚本名）和 `test`；不再接公开事件基名，也不接未入白名单的原生钩子。`before` / `after` 不接原生名。
- `test` / `测试` 的 `before test`、`after test`、`on test` 完全等价，一次测试只触发一次。`init`、`very_before`、`very_after` 废弃。
- `travel` / `return` 的四个原生钩子统一向脚本提供只读 `event.location`（内部地点 ID）；`event.locationId`、物品列表和客户管理器均不暴露。实现必须在派发时传入当次参数快照。
- 接受的边界风险：`before open_store` 实际已是 OPEN；`before travel` 发生在正常打开地图之后，不能保证前台仍完整。两项均在事件说明中明示，不再为它们另设时机词。
- `shutter_opened`、`shutter_closed`、`afterhour_arrive`、`afterhour_leave` 迁移为前四个语义事件。`game_loaded`、`new_game_started`、`leaving_store`、`returning_store`、`nightly_services`、`customer_generate`、`inventor_place_item`、`afterhour_event_started`、`afterhour_event_ended` 不再支持；其中 `leaving_store` / `returning_store` 的界面与清理时机不再作为旅行边界，其他事件按规范列入迁移说明。
