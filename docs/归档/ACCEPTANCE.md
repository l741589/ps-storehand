# Storehand 增量验收

## 统一选择器开发版（2026-12-18）

游戏 1.0.1.5。开发版和玩家版均通过 Release 构建。Core 的 netcoreapp3.1 测试程序在本机默认运行时启动失败，改用 `dotnet exec --fx-version 11.0.1` 执行，56 项全部通过。游戏自检使用开发版，报告保存在本地 `test-results`。

| 套件 | 环境及结果 | 覆盖范围 |
|---|---|---|
| all | 槽 6，21-02-33，64 通过、0 失败、0 跳过 | 真实嵌套物品、直接子级、全局 UID 去重、has 计数、空目标停止、作用域退出、暂存、脚本存储和占格冲突 |
| roots | 槽 6，20-56-16，16 通过 | 根绑定、实际库存栏及不可达范围。外出场景仅验证绑定 |
| rootmove:6 | 槽 6，20-58-22，1 通过、1 跳过 | 磁带机指定栏取出并按原生路由放回。另一项缺少合适的独立物品 |

X07、X08 在实际库存中定位容器 UID 2865 内的物品 UID 491362，先验证表层查询不匹配，再按深层路径取出，送往另一库存并放回原容器。往返检查直接父空间，不保证恢复原格位。

M07 用第一件物品占据目标格，再要求第二件物品落到同一格。首次运行暴露原生 CheckShapePlacement 在重叠时会调用 ignoredItems.Contains。改传空列表并在移出前检查后，游戏正确拒绝第二次放置，两件物品均留在预期库存。

开发版自检可在启动前向报告目录下的 `load-slot.once` 写入单个测试槽号。驱动仅在主菜单且对应存档存在时消费标记，调用游戏读档流程。未写标记时仍需正常进入存档。写入类套件会改变游戏状态，只使用可供测试的存档。

这些测试未覆盖全部设计矩阵，尤其是正常过夜的设备结算前后对照、组合排序的所有平局情况及多来源重叠时的限量行为。

## 旧版增量验收（2026-12-14，v0.40）

> 注：本文是 v0.40 及更早的验收记录。v0.41 事件契约已实现并通过 Core 单元测试与编译，尚未在游戏内重跑实机验收；文中的旧事件数量、名称和语法不代表当前公开事件表，以 [SCRIPT_SPEC.md](SCRIPT_SPEC.md) v0.41 为准。

游戏 1.0.1.5，开发版，店内打烊。Core 40/40。开发版和玩家版构建均为零错误、零警告。实机使用开发版。

| 套件 | 通过 | 观察 |
|---|---:|---|
| roots | 16/16 | 文件柜和垃圾桶读取当前家具内部，磁带机两栏独立，无库存栏为空。12 个卡死模块均不可取出。不可达作用域跳过后下一条语句正常执行。 |
| rootmove | 4/4 | 脚本从磁带机指定栏取出再自动放回，落点与原生查找一致。临时锁定后台，普通放入、指定格放入及取出均被阻止，解除后单件往返成功。 |
| selector | 12/12 | 名称、实例、排序、根别名、冰箱栏、多地址顺序等回归通过。 |

写入仅在已备份的当前槽进行。测试后磁盘存档 SHA-256 与备份相同。营业、发明家按配置绑定已加载对象，另两个外出场景仅核对配置，未实地切换。尚未实测机器完整运行周期、第三方家具替换、玩家版界面与异常回滚。

以下是 v0.39 历史基线。

# Storehand 验收报告（2026-12-12 18:05，v0.39 语言）

> 结论：**S0–S5 门禁通过，S6 的性能与 3 日推进通过；语言已迁移到 SCRIPT_SPEC v0.39**。
> 全部数字来自本机实机 harness，报告在 `test-results/`。

## 1. 环境

| 项 | 值 |
|---|---|
| 游戏 | Probably Stolen 1.0.1.5（存档版本标记 101-Rev5） |
| Unity | 2021.3.45f2 / Mono |
| MOD | `storehand` v0.0.1，能力 `files`，加载 `Storehand.Core.dll` + `Storehand.dll` |
| 语言 | **SCRIPT_SPEC v0.39**（memory/take-to/put 简写/within/itemRef/cell/动词/虚拟根/test） |
| 存档 | slot 4，第 121 天，测试用 |
| 构建 | `dotnet build` + `tools/deploy.ps1`（复制 DLL/manifest/scripts） |

## 2. 门禁结果

| 阶段 | 门禁 | 结果 |
|---|---|---|
| S0 闭环 | 双 DLL 加载、自动批准、报告落盘 | ✅ 两轮 5/5 |
| S1 Provider | F01–F11 | ✅ 16/0/0（后补 F12 free） |
| S2 Selector | S01–S14、M01–M07 | ✅ S01–S15 全绿；M01–M06 通过，M07 由 Core E12 覆盖 |
| S3 Parser | v0.39 语法/校验 | ✅ **L0 37/37**（6 词法 + 18 解析 + 13 校验）|
| S4 Executor | v0.39 语义 | ✅ 游戏侧 `BlockExecutor`（v0.39）；旧 Core 状态机与旧执行器已删除 |
| S5 集成+pour | I/E2E、R（pour） | ✅ E2E-1/E2E-2、P30；R **10/12**（R06 已解锁跳过、R11 无样本）；I **16/16**；`pssh check/reload/list/run/fire`（含 `fire test`）可用 |
| S6 硬化 | 全店查询 <100ms；3 日无异常 | ✅ 扫描 0.56–0.68ms；DAY1 121→124；200 次事件 61ms |

**最终整套实机**：`passed=50 failed=0 skipped=1`（唯一跳过 M07）。
**v0.39 迁移后复跑**：主套件 50/0/1、R 10 通过 + R06 跳过、I 16/16、L0 37/37。

## 3. 关键实现事实

- **语言层**：`Storehand.Core/Lang` 的 AST/Parser/Compiler；Game 侧 `BlockExecutor` + `Selector.ResolveAddresses`。
- **memory**：`take` 省略 `to` 写暂存；`put` 从暂存取；`forget` 清空；块结束清空并记日志。
- **take … to**：逐件直搬；`overflow skip/stop` 生效；放不下留在原处。
- **within**：来源作用域栈，内层遮蔽外层。
- **地址修饰**：`with`/`has`/`cell`；`has` 用 `CountMatches` 计数并比较。
- **虚拟根**：`默认` 用 `HopperHelper.IsAway` + `PlayerStore.StoreState` 计算可达根；`垃圾桶` 按大小桶状态选择。
- **pour**：物品操作数 `pour A into B`，`faucet`/`drain` 特判；成分按比例搬运 `CURRENT_PART_*`。
- **事件**：15 组 / 32 钩子 + `test` 自派发；`fire test` 直接分派。
- **cell 落位**：`auto`/`keep` 走原生自动寻位；`cell X Y` 先写入定位后的 `modifiedShape` 再 `UncheckedAccept`（同 `SlotMarker.AcceptUnchecked` 顺序），I18 实测 (2,0)。
- **事件桥**：32 个钩子（19 零参 + 13 带参）全部经 `ModReflect` 订阅；裸反射会被扫描器拒绝（§16 记录）。

## 4. 未通过 / 未覆盖

| 项 | 状态 | 说明 |
|---|---|---|
| M07 竞争 | 跳过（已尝试） | Core `E12` + I03 覆盖语义；单线程块内无法构造真实并发 |
| `cell X Y` 精确落位 | ✅ I18 通过 | 写 `modifiedShape` 后 `UncheckedAccept`（照抄 `SlotMarker.AcceptUnchecked`），实测落位 (2,0)；`rot`/`flip` 已接线但无实机用例 |
| 物品动词 | 调用覆盖 | `pin`（I12）与 `activate/toggle/unload/use`（I14–I17）都调到原生接口；只验调用，未验最终状态 |
| `默认`/`垃圾桶` 判定 | 启发式 | `IsAway`/`StoreState` 与大小桶状态；升级状态未直接读 |
| faucet 品质 | 未写入 | R05 只验证灌装量；grade/purity 未复刻 |
| R11 成分条件 | 无样本 | 缺成分字段的 provider 与样本数据 |
| I10–I18 | 通过 | take-to 直搬、within、pin、test 事件、toggle/activate/unload/use |

> R 套件用 `{"suite":"r"}`、I 套件用 `{"suite":"i"}` 触发，报告见 `test-results/`。

## 5. 复现

```
export GameManaged="D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed"
dotnet build src/Storehand.Core/Storehand.Core.csproj -c Release
dotnet run --project tests/Storehand.Core.Tests/Storehand.Core.Tests.csproj -c Release   # 37/37
powershell -File tools/deploy.ps1 -Suite all
# 启动游戏 → 载入最新 → 读 test-results/latest.json
```
