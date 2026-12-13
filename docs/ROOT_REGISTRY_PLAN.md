# 根容器注册表 / 场景可达性改造计划

> 状态：**仅设计，未改代码**。
> 目标版本：SCRIPT_SPEC v0.39 之后的下一轮。
> 关联文档：[GAME_ENUM_MAP.md](GAME_ENUM_MAP.md)（对象探测记录）、[SCRIPT_SPEC.md](SCRIPT_SPEC.md)（语言规范）。

## 1. 目标

1. 删除游戏中没有任何场景可达的根。
2. 不同场景可达根不同；所有地址（不只根）执行时统一校验，不可达就**跳过**。
3. 代码只保留游戏定义的真实根名；别名走本地化 `.properties`；场景配置描述 `default` 虚拟根在各场景的表现。
4. 虚拟根**硬编码**，不提供用户可配置的 DSL。

## 2. 场景模型

同一时刻只有一个场景：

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

### 3.1 支持（canonical，代码内置）

| 根名 | 来源 |
|---|---|
| `inv` | `invElement` |
| `back` | `backInvinvElement` |
| `front` | `frontInvinvElement` |
| `showcase` | `showcaseElement` |
| `doc` | `docInvElement` |
| `hidden` | `hiddenElement` |
| `trash` | `trashInvElement` |
| `trashcan` | `trashcanInvElement` |
| `vending_machine` | `vendingMachineElement` |
| `vending_fountain` | `vendingFountainElement` |
| `faucet` | `faucetElement` |
| `drain` | `drainInvElement` |
| `cassette_player` | `cassettePlayerElement` |

### 3.2 删除 / 暂按不存在

| 根名 | 处理 | 依据 |
|---|---|---|
| `back_counter` | 删除 | 没有 Attach/Show；无可操作入口 |
| `sold` | 删除 | 50×50 内部已售缓冲区，没有玩家窗口 |
| `bazar_left` | 暂按不存在 | 未探测到可交互入口 |
| `swap_buffer` | 暂按不存在 | 同上 |
| `afterhours` | **不是根/场景** | `afterhourWindow` 是 `PixelWindow`，内部 4 个 inventory；通宵区已拆成三个 Location |

## 4. 各场景 default 根

`default` 虚拟根本身就是当前场景的可达根列表；允许包含虚拟根，但展开 `backpack` 时必须跳过 `backpack` 自身，避免递归。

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

- `binState = base | upgraded`，由大垃圾桶是否已安装/存在判定；
- `base`：只有 `trash` 可达；`upgraded`：只有 `trashcan` 可达；
- 场景配置只写 `trashbin`；
- 显式 `trash` / `trashcan` 状态不匹配时跳过；
- 不再按“桶里有没有物品”选择。

## 6. 虚拟根（硬编码）

| 虚拟根 | 别名 | 展开 | 场景 |
|---|---|---|---|
| `default` | 默认 | 当前场景 default 根列表 | 所有非 menu |
| `trashbin` | 垃圾桶 | 按 `binState` 选 `trash` / `trashcan` | store |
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

所有地址（根、物品、pane、虚拟根展开结果）统一经过 `IsReachable(target)`：

```
根容器:
  在当前场景 default/virtual 白名单内
  且 when 状态匹配（如 binState）
  且成员非 null

物品:
  item 自有（owned）
  且 item 位于可达根下（含嵌套容器链）
  且 item 本身可用（MayRemove/MayHaveValidInventorySlot 仍由执行器检查）

pane:
  所属物品可达
  且 pane 存在
```

- `take` 来源不可达 → 不产生候选，继续其它来源；
- `put` 目标不可达 → 跳过该目标，尝试下一个；
- `with` / `has` / `cell` 作用在不可达地址上 → 该地址整体跳过；
- `within` 作用域不可达 → 空作用域，内部语句跳过；
- `default` / `trashbin` 展开后逐个过滤；
- 跳过计入 `Skipped`，不计 `Failed`。

因此 `backpack` 扫描协议不需要手写 owned 判断：非自有背包会被 `IsReachable` 过滤；`inventor`/`commissary` 的非自有商品同理。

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
root.backpack_slot=背包槽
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
- `scenes` 是数组，按顺序第一个匹配；
- `default` 定义 `default` 虚拟根的返回；`backpack` 在 default 中时，展开时跳过自身；
- 没有内置根配置，根表在代码里；虚拟根硬编码；
- `afterhours` 不再出现在场景列表。

## 10. 运行时

- `Reload` / 场景变化 / 营业阶段变化 / 升级变化时重建 `ReachableRoots`；
- 块执行前取一次快照；
- 地址解析 → 虚拟根展开 → `IsReachable` 过滤；
- 未知 canonical/别名：加载期诊断；
- 已知但不可达：运行期跳过；
- `Skipped` 与 `Failed` 分开统计。

## 11. 代码改造（未来）

| 文件 | 改造 |
|---|---|
| `Selector.cs` | 删除硬编码中文别名/根列表；根表内置；加载 properties 别名；场景过滤；虚拟根 switch；通用可达性过滤 |
| `ScriptRuntime.cs` | 场景变化重建；块前传 SceneContext |
| `BlockExecutor.cs` | Skipped / Failed 分开 |
| `mod/config/aliases/*.properties` | 本地化别名 |
| `mod/config/scenes.json` | 场景 object list |
| `SelfTest.cs` | 配置/场景/虚拟根/跳过用例 |

## 12. 待确认

- `commissary` / `dumping_ground` 的 `Location` 字段（`AfterhourLocation` 已有 `CommissaryLocation` / `DrJacksonLocation` / `DumpingGroundLocation` 类型，具体运行期值需核实）；
- `counter` 是否真的在 `inventor` 场景可用（用户描述包含 back/front/counter，但 back/front 是否属于该场景的同一组 inventory 需实机确认）；
- `backpack` 扫描深度/去重；
- `binState` 来源。
