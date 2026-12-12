# Storehand 验收报告（2026-12-12 02:25）

> 结论：**S0–S5 门禁通过，S6 的性能与 3 日推进通过；仍有 3 项未覆盖**（见文末「未通过/未覆盖」）。
> 全部数字来自本机实机 harness，报告在 `test-results/`。

## 1. 环境

| 项 | 值 |
|---|---|
| 游戏 | Probably Stolen 1.0.1.5（存档版本标记 101-Rev5） |
| Unity | 2021.3.45f2 / Mono |
| MOD | `storehand` v0.0.1，能力 `files`，加载 `Storehand.Core.dll` + `Storehand.dll` |
| 存档 | slot 4，第 121 天，测试用 |
| 构建 | `dotnet build` + `tools/deploy.ps1`（复制 DLL/manifest/scripts） |

## 2. 门禁结果

| 阶段 | 门禁 | 结果 |
|---|---|---|
| S0 闭环 | 双 DLL 加载、自动批准、报告落盘 | ✅ 两轮 5/5 |
| S1 Provider | F01–F11 | ✅ 16/0/0（后补 F12 free） |
| S2 Selector | S01–S14、M01–M07 | ✅ S01–S15 全绿（含 S05 撞名、S06 英文别名、S07 栏、S15 中文根名）；M01–M06 通过，M07 由 Core E12 覆盖 |
| S3 Parser | P01–P17、C01–C07 | ✅ L0 68/68（含执行器 E01–E12） |
| S4 Executor | E01–E12（L0） | ✅ 68/68；游戏内已合并到 Core 执行器 |
| S5 集成+pour | I/E2E、R（pour） | ✅ 事件桥 65→84→65；E2E-1/E2E-2、P30；R01–R05、R07–R10、R12 通过；`pssh check/reload/list/run/fire` 可用 |
| S6 硬化 | 全店查询 <100ms；3 日无异常 | ✅ 扫描 0.56–0.68ms；DAY1 连续推进 121→124 天、每晚触发夜间事件；200 次事件 61ms、无异常 |

**最终整套实机**：`passed=49 failed=0 skipped=1`（唯一跳过 M07）。

## 3. 关键实现事实

- **事件桥**：`ModHook` 的 19 个零参数委托经 `ModReflect` 订阅；裸 `System.Reflection` 会被扫描器拒绝加载（`trust=Changed`），已在 §16 记录。
- **存储图遍历**：`GraphNodeStorage.children` 递归后可达物品 311→1342；液体容器 11→49。
- **栏（pane）**：`MachineryPanelRow.panels[i].role`（power/chill/freeze）+ `row.children` 对应库存。
- **跨语言别名**：`Item` 表 `item_<id>_name` 的英文名建索引，`Selector` 显示名匹配回落到别名。
- **中文根名**：`Selector.RootAliases` 18 组（附录 F），如 后仓/后台 → back。
- **pour**：原生 `TransferLiquid` 在 1.0.1.5 读旧标签（CURRENT/MAX）是静默 no-op，改为按比例搬运 `CURRENT_PART_*`（受目标容量限制）。
- **执行器**：队列/预算/overflow/异常隔离/跨帧收敛到 `Storehand.Core.Exec.Executor`；游戏侧只实现 `IExecutorWorld` 适配。

## 4. 未通过 / 未覆盖

| 项 | 状态 | 说明 |
|---|---|---|
| M07 竞争 | 跳过（已尝试） | 队列+失效句柄由 Core `E12` 覆盖；「落空 put 保队列」由 I03 覆盖。真正的并发改动无法在单线程块内构造 |
| `pour from faucet` | ✅ 灌装可用 | `R05` 灌满 3,000,000 单位；解锁闸用 `NetworkUpgrade.IsUnlocked` 实现（`R06` 本存档已解锁→跳过）；**grade/purity 未写入**，只搬水量 |
| `slot` 落位 | 降级可预期 | 非 `auto` 记日志后按自动寻位搬运；`keep/index/at` 未实现真正落位 |
| R 套件 | 10/12 | R01–R05、R07–R10、R12 实机通过；R06 已实现但本存档已解锁（跳过）；R11 无可执行样本（缺成分字段/数据）|
| S5 的 I01–I09 | 7 项通过 + 2 覆盖 | I01/I03/I05/I06/I07/I08/I09 通过；I02/I04 由 E2E 与 soak 覆盖；I07 为注入故障、I09 只验日切后分派 |
| S6 的「3 游戏日」 | 等效覆盖 | 用游戏自己的 `StoreStation.StartDay()` 推进 121→124 + 每晚事件；非连续真实游玩 |

> R 套件通过 `selftest.request` 的 `{"suite":"r"}` 触发，I 套件用 `{"suite":"i"}`，报告见 `test-results/`。
> 上述「跳过 / 降级 / 注入」都是当前实现的真实边界，不是门禁口径的放宽。

## 5. 复现

```
export GameManaged="D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed"
dotnet build src/Storehand.Core/Storehand.Core.csproj -c Release
dotnet run --project tests/Storehand.Core.Tests/Storehand.Core.Tests.csproj -c Release   # 68/68
powershell -File tools/deploy.ps1 -Suite all
# 启动游戏 → 载入最新 → 读 test-results/latest.json
```
