# 原生事件能否等待跨帧任务

> **有效范围（2026-12-18）｜特定游戏程序集的静态证据**
>
> 仅用于核对下列十个钩子的同步派发和正常过夜的设备结算顺序。程序集哈希变化后须重新核对调用链。本文不证明其他模组或独立计时设备的行为，也不提供实际耗时或实机验收结果。
> 实现时遵循 [脚本规范 §9.1](SCRIPT_SPEC.md) 的同步执行规则。文末验证方案仅供复测使用。

2026-12-18 · 本机游戏程序集静态探测。未运行实际过夜、存档或场景切换。

## 结论

Storehand 暴露的十个原生钩子只等待同步回调返回。游戏不会等待回调启动的协程、排队的下一帧动作或异步任务完成。事件的 Early/Late 描述调用位置，不提供暂停和恢复协议。此结论限于下表调用链。

## 证据与复查方法

按 [Directory.Build.props](../Directory.Build.props) 的默认 Managed 路径读取 Assembly-CSharp.dll，SHA-256 为 `7736DA3FF7D3278D7EEA21E7205D1B19FEF173643C4F86CAD034C829B9997D6D`。使用仓库 IlScan 所用的 DseCecil 读取类型、事件字段、方法体与嵌套闭包。版本变化后按方法名重新查找，不依赖固定偏移。

1. 对照 [事件白名单](../src/Storehand.Game/Events/EventBridge.cs) 查 ModHook。开关店、睡眠与醒来使用 System.Action，外出和返回使用 Action<string>。均无任务返回值或完成回调参数。
2. 检查 FireOn* 和 SafeInvoke。以 FireOnGoingSleepEarly 为例，IL_000a 调用 SafeInvoke，IL_000f 返回。SafeInvoke 逐个 Invoke 并处理异常。
3. 搜索所有调用这些 FireOn* 的方法，包含编译器生成的闭包。以下均为 void 方法，调用点后没有检查模组任务是否完成的等待分支。

| 脚本事件 | 游戏调用点 | 同一次调用中观察到的顺序 |
|---|---|---|
| open_store | StoreShutterButton.OnShutterDoorOpenMorning | OpenedEarly → 开店物品、许可和奖励等处理 → OpenedLate |
| close_store | StoreShutterButton.EndAndClose | ClosedEarly → 清理、关店逻辑及部分分支启动 WaitAndDo 协程 → ClosedLate。启动协程不保证其已结束 |
| travel | MapUIManager 的 Travel 回调 | ArriveEarly → OnGoingOutside、切换地点、Arrive 等 → ArriveLate |
| return | MapUIManager 的 ReturnNow 回调 | LeaveEarly → 关闭地点面板、Leave、OnReturning 等 → LeaveLate |
| before sleep | PlayerStore.EndNight | 日终估值与统计 → GoingSleepEarly → 夜间能耗、服务、库存及模拟 → GoingSleepLate |
| after sleep | StartOfDayUIManager.OpenUI | WakingUpEarly → 晨间报告与检查 → WakingUpLate。该事件不能作为夜间结算前的同步点 |

## 过夜的关键边界

EndNight 中 IL_0030 调用 GetTotalEstimatedValue，003b 调用 RunStats.OnDayEnded，0040 才触发 GoingSleepEarly。0050 已进入 DrawReactorEnergyForNight，0227 调用 ClearFrontInv，0318 触发 GoingSleepLate，031d 返回。即使脚本同步完成，也不能改变此前已经提交给 OnDayEnded 的数值。

外层 EndOfDayUIManager 的 OnEndDayButtonClick 回调中，0045 调用 EndNight，0093 调用 BeginDay，游戏结束分支可以提前返回，正常路径 00ef 调用 SaveGame。只延迟 EndNight 或 SaveGame 都不能保证其余流程按原顺序等待。

## 设备结算边界

对照 EndNight 的 IL 偏移以及三个 ForEach 闭包读取的 GameItemFunc 委托，普通过夜路径中各阶段如下。偏移均为十六进制。

| 偏移 | 处理 | 已核对的设备注册示例 |
|---|---|---|
| 0040 | FireOnGoingSleepEarly，同步派发 before sleep | 脚本在此调整库存 |
| 0050–005b | DrawReactorEnergyForNight、ReactorHelper.OnNight、UpdatePowerState | 夜间供能与电力状态 |
| 0067、008b | FindAllNightItems → onCycleEndEarlySlotItemFunc | ReactorHelper、MachineAlarm、MachineRAS |
| 018d | HandlePower | 电力服务 |
| 0231–023c | 夜间化学模拟、清理冷藏标记、首轮 HopperHelper.RunWindow | 化学、冷藏、传输 |
| 0242、0266 | 重新扫描 → onCycleEndSlotItemFunc | MachineFridge、MachineFurnace、MachinePurifier、MachineRecharger、MachineHydroponic、MachineRecycler |
| 026c–0296 | 再运行传输窗口，重新扫描 → onCycleEndLateSlotItemFunc | MachineAutoButcher、VendingFountainHelper |
| 029c、02a7 | 最后一次传输窗口、MachineFridge.HandleColdFeatureExpiry | 冷藏特性到期处理 |

复查时搜索设置上述三种委托的 set_onCycleEnd*SlotItemFunc 调用，并与 EndNight 的三个闭包逐一对应。三次扫描都在钩子返回后。设备是否实际加工仍取决于供电、材料、槽位和设备逻辑。此结论限定于正常过夜流程，不能推及独立计时、手动启动、提前触发或其他模组自定义的结算。

## 执行决策

当前 [StorehandMod](../src/Storehand.Game/StorehandMod.cs) 直接进入 [ScriptRuntime.HandleEvent](../src/Storehand.Game/Scripts/ScriptRuntime.cs)，再调用 [BlockExecutor.Run](../src/Storehand.Game/Exec/BlockExecutor.cs) 同步执行语句。保留此模式，所有事件均在回调内完成，不引入分帧续跑或结算拦截。

同步执行可能延长当前帧。应测量大批量查询和搬运的整段耗时，不能阻塞主线程等待下一帧。

## 实机验证方案

用独立测试存档在正常过夜时记录钩子进入、最后一次搬运、回调返回、首次 FindAllNightItems 与设备回调的序号、帧号和库存。对照有无脚本两次过夜，分别验证冰箱装货、加工设备补料及大批量操作。单独触发 FireOn* 不包含游戏后续流程，不能替代真实过夜。
