# 根容器注册表 / 场景可达性改造计划

> 状态：**2026-12-14 讨论稿，尚未实现，现行语言仍以 SCRIPT_SPEC v0.39 为准**。
> 目标版本：SCRIPT_SPEC v0.39 之后的下一轮。
> 关联文档：[GAME_ENUM_MAP.md](GAME_ENUM_MAP.md)（对象探测记录）、[SCRIPT_SPEC.md](SCRIPT_SPEC.md)（语言规范）。

## 1. 目标

1. 删除游戏中没有任何场景可达的根。
2. 不同场景可达根不同；所有地址（不只根）执行时统一校验，不可达就**跳过**。
3. 注册表区分公开根、隐藏槽位根和虚拟根；别名走本地化 `.properties`；场景配置描述 `default` 虚拟根在各场景的表现。
4. 虚拟根**硬编码**，不提供用户可配置的 DSL。

## 2. 场景模型

同一时刻至多匹配一个已知场景。未列出的地点、其他 MOD 场景、加载过渡、场景信息缺失或读取异常均按零可达根处理。清空旧权限，不推断为店内或营业。显式根、隐藏槽、虚拟根、通配符、名称、UID、暂存引用和液体端点均不能绕过。静默跳过依赖这些地址的操作，不报错、不抛出到游戏、不触发溢出策略。恢复匹配后重新解析。正常的脚本语法检查仍独立进行。

已知场景模型如下。

```
SceneContext
├─ Location: menu | store | inventor | commissary | dumping_ground
├─ StorePhase: open | closed      (仅 Location=store)
└─ UiMode: normal | afterhourWindow
```

依据游戏的 `AfterhourLocation` 子类：

| 代码类型 | 场景 | 说明 |
|---|---|---|
| `DrJacksonLocation` | `inventor` | 博士场景 |
| `CommissaryLocation` | `commissary` | 配给站（用户说的 trade） |
| `DumpingGroundLocation` | `dumping_ground` | 拾荒场（scavenge） |

- **不再有 `afterhours` 场景**：通宵区已拆成上述三个地点；
- `afterhours` 也不是根；
- `store_open` / `store_closed` 是 `Location=store` 的互斥阶段；
- afterhourWindow 可能在这些地点复用，但场景按**地点**判定，不按窗口是否打开判定。

## 3. 根清点

### 3.1 根名与实际目标

根名表示脚本操作的区域。解析库存地址时，取出时按顺序返回零到多个实际库存并按实例去重，放入时保留容器和地址约束。先区分家具的安装槽与家具内部可存放物品的栏位。即使设施没有内部库存，也可能有安装槽。

| 公开根 | 入口 | 脚本实际访问 |
|---|---|---|
| `inv`、`back`、`front` | `invElement`、`backInvinvElement`、`frontInvinvElement` | 原生网格 |
| `showcase`、`hidden` | `showcaseElement`、`hiddenElement` | 原生网格 |
| `doc` | `docInvElement` | 当前文件柜的内部库存 |
| `trashbin` | `trashInvElement` | 当前垃圾桶的内部库存，见 §5 |
| `vending_machine`、`vending_fountain` | `vendingMachineElement`、`vendingFountainElement` | 当前机器的有效栏，见 §3.3 |
| `cassette_player` | `cassettePlayerElement` | 当前播放器的有效栏 |
| `faucet`、`drain` | `faucetElement`、`drainInvElement` | 当前设施的液体操作端点，见 §3.4 |

没有安装槽的原生网格直接读取。凡经过安装槽的根，每次解析都从槽里取当前家具，再进入其内部。升级或其他 MOD 替换家具后，下次解析立即使用新对象。不能依赖原版物品 ID、固定尺寸、初始化时的家具引用或上次解析的内部库存。空槽、缺少内部库存或不支持的结构均返回空，禁止退回安装槽。

### 3.2 隐藏槽位根（开发者约定）

每个实际家具安装槽提供一个 `xxx_slot`，直接访问槽本身。按公开根命名，暂定为 `doc_slot`、`trashbin_slot`、`vending_machine_slot`、`vending_fountain_slot`、`cassette_player_slot`、`faucet_slot`、`drain_slot`。垃圾桶只有一个安装槽。外出的 `backpack_slot` 沿用相同的可见性规则。

- 脚本显式写内部名时支持识别、执行，不能带栏后缀。安装槽存在时，即使没装家具也能解析槽本身。仍须遵守场景、所有权和原生操作限制。
- 用户文档、补全、候选列表、纠错建议和报错信息均不展示隐藏根名。诊断引用原脚本时也要遮蔽相应词，使用行列号和“槽位地址”等描述。
- 家具槽随对应设施的场景权限开放，不自动加入 `default` 或通配扫描。保留 §4 已列出的外出背包槽。隐藏只影响展示，不改变显式寻址语义。

### 3.3 多栏机器

沿用现有 `pane` 语法，根和栏之间用空格，例如 `磁带机 仓库`、`cassette_player cassette`、`vending_machine inventory`。机器根允许指定栏。栏名按当前家具的 role 或本地化名匹配，数字栏沿用语言规范。

| 操作 | 省略栏 | 显式指定栏 |
|---|---|---|
| 取出 | 枚举所有有库存的栏，包括电源、核心、模块等。按实例去重，经脚本过滤和可取出判断后参与选择 | 只在指定栏做同样的筛选 |
| 放入 | 保留当前容器对象，针对每件物品调用游戏原生自动寻址，遵守机器优先级和槽位限制 | 只在指定栏内寻位，不允许转投其他栏 |

控制、音量等无库存栏及缺失栏返回空，不触发操作、不回退、不计失败。空的有效库存仍可接收物品。普通网格、单库存根和聚合根仍禁止带栏。指定格子时也必须验证最终栏和格子，不得绕过原生限制。

### 3.4 液体设施

`faucet` 供水，`drain` 排水，沿用 `pour` 的特殊操作数语义。两者在店内可达，均无普通存储栏。展开 `default` 或显式用于普通库存操作时贡献零个库存，不把安装槽当成库存目标。

### 3.5 删除 / 暂按不存在

| 根名 | 处理 | 依据 |
|---|---|---|
| `back_counter` | 删除 | 没有 Attach/Show；无可操作入口 |
| `sold` | 删除 | 50×50 内部已售缓冲区，没有玩家窗口 |
| `bazar_left` | 暂按不存在 | 未探测到可交互入口 |
| `swap_buffer` | 暂按不存在 | 同上 |
| `afterhours` | **不是根/场景** | `afterhourWindow` 是 `PixelWindow`，内部 4 个 inventory；通宵区已拆成三个 Location |

## 4. 各场景 default 根

`default` 列出当前场景默认参与展开的根，显式可达范围还包括相应隐藏槽位；允许包含虚拟根，但展开 `backpack` 时必须跳过 `backpack` 自身，避免递归。

| 场景 | `default` 根 |
|---|---|
| `menu` | 无 |
| `store_open` | `inv`、`back`、`front`、`showcase`、`doc`、`hidden`、`trashbin`、`vending_machine`、`vending_fountain`、`faucet`、`drain`、`cassette_player`、`backpack` |
| `store_closed` | `inv`、`back`、`showcase`、`doc`、`hidden`、`trashbin`、`faucet`、`drain`、`cassette_player`、`backpack` |
| `inventor` | **不含 `inv`**；`ground`、`pocket1`、`pocket2`、`backpack_slot`、`backpack`、`back`、`front`、`counter` |
| `commissary` | **不含 `inv`**；`ground`、`pocket1`、`pocket2`、`backpack_slot`、`backpack`（与拾荒一致） |
| `dumping_ground` | **不含 `inv`**；`ground`、`pocket1`、`pocket2`、`backpack_slot`、`backpack`（与配给站一致） |

规则：

- 只有 store 包含 `inv`；inventor / commissary / dumping_ground 都不含 `inv`；
- `inventor` 的 `default` 包含 `counter`；`counter` 固定展开 `[back, front]`；
- `ground` / `pocket1` / `pocket2` / `backpack_slot` 只在三个 afterhour Location（inventor / commissary / dumping_ground）可用；
- `backpack` 在所有非 menu 场景可用；展开时若 `backpack_slot` 可达，槽位背包优先，store 因槽位不可达自动跳过；
- `trashbin` 只在 store 场景可用。

## 5. 垃圾桶升级

公开根统一用 `trashbin`。升级改变容量，寻址始终经过安装槽中的当前家具。存档 6 第 121 天的家具内部是 17×10，另一个 `trashcanInvElement` 却是空的 10×10。禁止按内容数量、大小或该独立引用选择库存。

仅保留公开名 `trashbin` / `垃圾桶` 和隐藏安装槽 `trashbin_slot`。不保留 `trash`、`trashcan` 或大小垃圾桶别名，不再需要 `binState`。导出器中的历史标签只用于识别游戏对象。

## 6. 虚拟根（硬编码）

| 虚拟根 | 别名 | 展开 | 场景 |
|---|---|---|---|
| `default` | 默认 | 当前场景 default 根列表 | 所有非 menu |
| `trashbin` | 垃圾桶 | 读取当前垃圾桶家具内部 | store |
| `counter` | 柜台 | `[back, front]`，back 优先 | store、inventor |
| `ground` | 地面 | `afterhourInventory` | inventor、commissary、dumping_ground |
| `pocket1` | 口袋1 | `afterhourPocketSlotInvLeft` | 同上 |
| `pocket2` | 口袋2 | `afterhourPocketSlotInvRight` | 同上 |
| `backpack_slot` | 背包槽 | `afterhourPocketSlotInvBackpack` | inventor、commissary、dumping_ground |
| `backpack` | 背包 | 当前场景 default 根中的自有背包类容器内部栏 | 所有非 menu |

### 6.1 `backpack` 规则

> 当前场景所有可达根（`default`）中，属于玩家自己的背包类容器的集合；**背包槽优先**。

1. **背包槽优先（所有场景统一）**  
   先检查 `backpack_slot` 是否可达；可达时取槽里的自有背包，其内部栏排第一。  
   store 场景槽位不可达，`IsReachable` 会跳过，因此不需要场景特判。
2. **扫描 default**：按 default 根顺序；对每个物品检查 `BACKPACK_TAG` 且有内部栏；加入内部栏。
   - 扫描时跳过 `backpack` 自身，避免递归；
   - 槽位里的背包已加入，扫描到同一物品时去重；
   - `inventor` 的 `counter`/`front` 里可能有大量非自有物品，统一交给 §7 过滤。
3. **排序**：所有场景都是“槽位背包 → default 根顺序”；没有槽位时直接按 default 顺序。
4. **去重**：同一背包/内部 inventory 只加一次；嵌套背包递归但去重。
5. **空集合** → 语句跳过；不能带 pane。

### 6.2 `counter` / `default` 的约束

- `counter` 固定 `[back, front]`，back 优先；pane 非法；
- `default` 中如包含 `backpack`，展开 `backpack` 时忽略该条目；
- `default` 中如包含 `backpack_slot`，它是槽位本身，不是背包内部；
- `ground` / `pocket1` / `pocket2` / `backpack_slot` 不能带 pane。

## 7. 通用地址可达性

### 7.1 场景可达、可取出和可放入

1. **场景可达**。所有地址先校验场景权限、实际对象和完整容器链。隐藏槽继承设施权限，物品须自有。查询 `with`、`has` 和 `within` 不因暂时不能搬动而看不到库存。不可达的作用域直接跳过。
2. **可取出**。取物候选须通过当前物品的 `MayRemove()`。在数量截断和写入暂存前过滤，实际移出前复查。锁定或卡死的物品不占用数量，不自动使用工具或解锁。
3. **可放入**。按物品、实际目标库存及具体位置判断。自动寻址保留容器语义，显式栏限定范围。检查实际目标的插入锁、原生接收条件及位置合法性。不得凭格子空闲判定可放入，也不要求放入后一定能取回。
4. **执行结果**。不可达、锁定、原生禁止或无库存栏按跳过处理，继续其他合法候选或目标。仅因这些原因跳过时不计失败、不触发 `overflow stop`。正常容量不足沿用溢出策略。原生无解原因不明确时需验证分类，不能把所有无解一律视为锁定。移出前复核，移出后异常须验证回滚结果。

### 7.2 原生保护与当前实现差距

2026-12-14，用仓库 Dump / IlScan 检查本机 1.0.1.5 的 Assembly-CSharp.dll。以下为静态调用链，未做实机写入。

| 观察点 | 核实结果 |
|---|---|
| 卡死模块 | `ModuleHelper.InitModuleItem` 安装移除回调，带 `MODULE_STUCK_TAG` 时返回 false。`GameItem.MayRemove` 检查父库存移除锁、非自有容器及物品和库存回调。以原生结果为准，无需复制模块名单。 |
| 运行锁 | `GameInventory.IsRemoveLocked` 与 `IsInsertLocked` 分别读取独立标志。`LockInv` 同时置位两者。DNA 操作及水培生长开始时调用 `MachineHelper.LockModuleInv`，结束时解锁。证据针对模块库存，不能推断整台机器都锁定。 |
| 自动放入 | `GameItem.TryFindOneValidInventorySlot` 交由子节点搜索，`MachineryPanelRow.TryFindOneValidInventorySlot` 有 `searchUsingPriority` 和 `SlotMarker.priority` 分支。网格与单槽的 `MayHaveValidInventorySlot` 检查插入锁。原生搜索可能透传，显式栏仍需校验最终落点。 |
| 现有普通搬运 | `Mover.TryMove` 检查移除和目标预检，再移出并调用库存的 `TryAcceptAll`。只传单个库存会丢失机器跨栏路由。预检不能保证最终成功。 |
| 现有指定格 | `TryMoveToCell` 检查移除后使用 `CheckShapePlacement` 和 `UncheckedAccept`。网格这两步未覆盖插入锁和完整接收回调，存在绕过风险。需在移出前补原生准入检查。 |
| 现有执行器 | `RunTake` 可先截断数量、写暂存，搬运时才检查移除。`MoveOne` 尝试耗尽统一计失败，可能触发停止。需要保留拒绝原因，展开多栏后继续绑定原地址的栏和格子约束。 |

验收需覆盖卡死模块与正常模块共存时限取一件、运行中及解锁后的双向搬运、同机未锁栏、自动寻址与手动操作落点对照、指定格拒绝后物品原位不变、无库存栏及未知场景切换。拒绝时核对暂存、计数、后续语句和物品总量。

## 8. 别名：本地化 properties

内置根不写入配置；别名统一用 `root.` 前缀（**不区分 virtual / canonical**），按本地化标准组织：

```
mod/config/aliases/aliases.properties
mod/config/aliases/aliases.zh_CN.properties
mod/config/aliases/aliases.en_US.properties
mod/config/aliases/aliases.zh_CN.extra.properties
```

```properties
root.inv=仓库,物品栏
root.back=后台,后仓
root.front=前台
root.counter=柜台
root.trashbin=垃圾桶
root.ground=地面
root.pocket1=口袋1
root.pocket2=口袋2
root.backpack=背包
```

- 一个根可配置多个别名（value 逗号分隔）；
- 支持多文件、多 locale；按 locale 选择 + 默认兜底叠加；
- 别名冲突（两个根映射同一别名）启动时诊断；
- 别名只用于脚本解析，不改变 canonical 名称。

## 9. 场景配置：object list + 字段过滤

```json
{
  "version": 1,
  "scenes": [
    {
      "id": "store_open",
      "match": { "location": "store", "storePhase": "open" },
      "default": ["inv", "back", "front", "showcase", "doc", "hidden", "trashbin", "vending_machine", "vending_fountain", "faucet", "drain", "cassette_player", "backpack"]
    },
    {
      "id": "store_closed",
      "match": { "location": "store", "storePhase": "closed" },
      "default": ["inv", "back", "showcase", "doc", "hidden", "trashbin", "faucet", "drain", "cassette_player", "backpack"]
    },
    {
      "id": "inventor",
      "match": { "location": "inventor" },
      "default": ["ground", "pocket1", "pocket2", "backpack_slot", "backpack", "back", "front", "counter"]
    },
    {
      "id": "commissary",
      "match": { "location": "commissary" },
      "default": ["ground", "pocket1", "pocket2", "backpack_slot", "backpack"]
    },
    {
      "id": "dumping_ground",
      "match": { "location": "dumping_ground" },
      "default": ["ground", "pocket1", "pocket2", "backpack_slot", "backpack"]
    }
  ]
}
```

- `match` 对 `SceneContext` 字段过滤：标量=相等，数组=IN；多字段 AND；
- `scenes` 是数组，按顺序第一个匹配，无匹配按 §2 静默返回空集；
- `default` 定义 `default` 虚拟根的返回；`backpack` 在 default 中时，展开时跳过自身；
- 没有内置根配置，根表在代码里；虚拟根硬编码；
- `afterhours` 不再出现在场景列表。

## 10. 运行时

- `Reload` / 场景变化 / 营业阶段变化 / 升级变化时重建 `ReachableRoots`；
- 块执行前只快照场景权限，家具、面板与内部库存按地址解析时重新读取；
- 地址解析 → 虚拟根展开 → 场景过滤 → 按方向检查原生权限；
- 未知 canonical/别名：加载期诊断；
- 已知但不可达：运行期跳过；
- `Skipped` 与 `Failed` 分开统计。

## 11. 代码改造（未来）

| 文件 | 改造 |
|---|---|
| `Selector.cs` | 删除硬编码中文别名/根列表；根表内置；加载 properties 别名；场景过滤；虚拟根 switch；通用可达性过滤 |
| `ScriptRuntime.cs` | 场景变化重建；块前传 SceneContext |
| `BlockExecutor.cs` | 取出过滤先于数量与暂存，区分跳过和失败 |
| `Mover.cs` | 原生自动寻址、指定格准入和回滚校验 |
| `mod/config/aliases/*.properties` | 本地化别名 |
| `mod/config/scenes.json` | 场景 object list |
| `SelfTest.cs` | 配置/场景/虚拟根/跳过用例 |

## 12. 待确认

- `commissary` / `dumping_ground` 的 `Location` 字段（`AfterhourLocation` 已有 `CommissaryLocation` / `DrJacksonLocation` / `DumpingGroundLocation` 类型，具体运行期值需核实）；
- `counter` 是否真的在 `inventor` 场景可用（用户描述包含 back/front/counter，但 back/front 是否属于该场景的同一组 inventory 需实机确认）；
- `backpack` 扫描深度/去重；
- 实机验证 §7.2，特别是原生自动寻址失败原因、指定格准入及回滚。
