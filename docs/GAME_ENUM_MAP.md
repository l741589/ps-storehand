# 游戏枚举 / 根容器对照表

> 目的：记录脚本语言里的**根容器名**、**选择器修饰词**、**其他游戏枚举**在游戏《深空当铺 / Probably Stolen》里实际对应的对象，避免只凭别名猜测。
>
> 对应游戏版本：1.0.1.5（Unity 2021.3.45f2，Mono）
> 截图存档：第 4 存档，第 122 天（星期三）
> 记录日期：2026-12-13

![12 个区域](assets/root-regions.png)

> 图中 1–12 为用户标注的 12 个区域；下表按编号对应到 `EmporiumEntry` 的实际成员。

## 1. 根容器（地址）总表

| 图中编号 | 脚本根名 | EmporiumEntry 成员 / 窗口 | 游戏中的实际含义 | 支持情况 / 限制 |
|---|---|---|---|---|
| 1 | `inv` | `invElement` / `invWindow` | 随身背包 | 24×10 大网格，通用物品 |
| 2 | `back` | `backInvinvElement` / `backInvWindow` | **内侧柜台 / 后台柜台**。游戏日志 `back counter full` 指的就是它（`PlayerStore.AddDirectToWeightedTable` 直接往这里加） | 18×4 网格，通用物品；截图中的工程/治安钥匙卡在这里 |
| 3 | `front` | `frontInvinvElement` / `Node FrontInvWindow` | **前台柜台（顾客侧）**。`PlayerStore.TryAddDirectSellingItemToTable` 的 `front counter full` 指它 | 18×4 网格，通用物品；顾客报价/直接收购物品进这里 |
| 4 | `showcase` | `showcaseElement` / `showcaseWindow` | 展示柜 | 只适合可展示物品 |
| 5 | `trash`（升级后 `trashcan`） | `trashInvElement` / `trashInvWindow` | 垃圾桶。截图是绿色大桶，可能是升级后的 `trashcan` 形态 | 丢弃用途；`trashcan` 没有独立窗口字段，随升级替换/复用 |
| 6 | `doc` | `docInvElement` / `docInvWindow` | 单据 / 档案箱 | 单格文档容器，**不是通用储物** |
| 7 | `cassette_player` | `cassettePlayerElement` / `cassettePlayerWindow` | 磁带机 | 单格，只接受磁带类 |
| 8 | `hidden` | `hiddenElement` / `hiddenWindow` | 暗格（墙上带绿灯的面板） | 2×2 小容器 |
| 9 | `vending_fountain` | `vendingFountainElement` / `vendingFountainWindow` | 自动售水机 | 只支持售水机自己的库存/饮料逻辑 |
| 10 | `vending_machine` | `vendingMachineElement` / `vendingMachineWindow` | 自动售货机 | 只支持售货机库存（种子、营养片等） |
| 11 | `faucet` | `faucetElement` / `faucetWindow` | 水龙头 / 净水设备 | 单格，只支持液体类操作 |
| 12 | `drain` | `drainInvElement` / `drainInvWindow` | 下水道 | 液体倾倒，不是普通储物 |

### 未出现在截图里的根

| 根名 | 成员 | 说明 |
|---|---|---|
| `back_counter` | `backInvinvElementCounter` | **后仓柜台**。`Start` 里创建了 18×4 网格，但主流程没有把它 Attach/Show 到窗口；本次场景没有可见窗口，暂不映射到 1–12。当前别名把中文“柜台”映射到它，是已知的语义问题。 |
| `sold` | `soldElement` | 已售区域；本次场景未定位到可见窗口 |
| `bazar_left` | `bazarLeftinvElement` | 集市左侧，非店内场景 |
| `swap_buffer` | `swapBufferElement` | 交换缓冲，非当前场景 |
| `afterhours` | `afterhourWindow` | 通宵区 |
| `default` | （虚拟） | 执行时计算当前可达根，不是固定容器 |
| `trashbin` | `trash` / `trashcan` | 升级前后的统一别名 |

> 根名不是游戏 UI 的官方本地化标题；游戏代码里只有 `front counter full` / `back counter full` 这类**日志字符串**，不是 StringTable key。因此目前根别名来自 SCRIPT_SPEC 附录 F，而不是官方 i18n。

## 2. 当前中文别名 → 根名

来自 `Selector.RootAliases`（**尚未修改**，仅记录现状）：

| 中文别名 | 根名 | 备注 |
|---|---|---|
| 随身 | `inv` | |
| 后台、后仓 | `back` | 游戏内部称 back counter |
| 柜台 | `back_counter` | **易混**：`back_counter` 未见窗口；直觉上的“柜台”更接近 `back` 或 `front` |
| 前台 | `front` | |
| 单据 | `doc` | |
| 展示柜 | `showcase` | |
| 垃圾桶 | `trash` | 大垃圾桶升级后为 `trashcan` |
| 暗格 | `hidden` | |
| 已售 | `sold` | |
| 自动售货机 | `vending_machine` | |
| 自动售水机 | `vending_fountain` | |
| 大垃圾桶 | `trashcan` | |
| 下水道 | `drain` | |
| 水龙头 | `faucet` | |
| 磁带机 | `cassette_player` | |
| 集市左侧 | `bazar_left` | |
| 交换缓冲 | `swap_buffer` | |
| 通宵区 | `afterhours` | |

## 3. 选择器 / 修饰词枚举

| 枚举 | 值 | 写法 | 含义 |
|---|---|---|---|
| `ModifierKind` | `Tag` | `#TAG` | 物品带此标签（`item.IsTag`） |
| `ModifierKind` | `Type` | `@TYPE` | 物品属于此游戏类型（`item.IsGameItemType` / `HasType`） |
| `ModifierKind` | `Category` | `.分类` | 分类修饰词。规范示例：`.食物`、`.医疗品`；游戏没有暴露通用分类表，当前实现把规范里的中文分类映射到类型/标签 ID（见下） |
| `NameKind` | `Bare` | 裸词 | 按优先级解析：内部 id → 显示名 → 分类 → 类型 → 标签 → 标志词 |
| `NameKind` | `Quoted` | `"显示名"` | 只看显示名（本地化名 / 玩家改名） |
| `NameKind` | `Backtick` | `` `uid` `` / `` `id` `` | 纯数字 = 实例 uid，否则内部 id |
| `NameKind` | `Any` | `*` | 所有物品（省略核心词时等价） |

### 当前分类别名

`Selector.MatchesCategory` 中把规范文档里的中文分类映射到游戏的类型/标签 ID：

| 分类 | 映射到 |
|---|---|
| 食物、食品 | `FOOD` |
| 医疗品、医疗 | `MEDICAL` |
| 日用品 | `HOUSEHOLD_GOOD` |
| 材料 | `MATERIAL` |
| 武器 | `WEAPON` |
| 化学品 | `SUBSTANCE` |
| 奢侈品 | `LUXURY_ITEM` |
| 水 | `WATER` |
| 工具 | `TOOL` |
| 文件 | `DOCUMENT` |
| 种子 | `SEED` |

> 这是当前实现的**兼容映射**，不是游戏的官方分类表；英文分类（如 `.FOOD`）直接按类型/标签匹配。

## 4. 单元格 / 槽位枚举

| 枚举 | 值 | 含义 |
|---|---|---|
| `CellKind` | `Auto` | 自动选空位 |
| `CellKind` | `Keep` | 保持原位置/策略 |
| `CellKind` | `At` | 显式 `cell X Y [rot N] [flip]` |

## 5. 事件时机枚举

| 枚举 | 值 | 触发词 |
|---|---|---|
| `HookSlot` | `Init` | `init` |
| `HookSlot` | `VeryEarly` | `very_before` |
| `HookSlot` | `Early` | `before` |
| `HookSlot` | `Normal` | `on` |
| `HookSlot` | `Late` | `after` |
| `HookSlot` | `VeryLate` | `very_after` |

## 6. 证据 / 探测方法

1. 截图：`docs/assets/root-regions.png`（第 122 天存档，店内）。
2. 窗口 Rect：在 `StorehandDriver` 临时挂了一次 `EmporiumEntry` 窗口定位日志，得到：
   - `invWindow` ≈ (761, 465)
   - `frontInvWindow` ≈ (889, 925)
   - `backInvWindow` ≈ (889, 743)
   - `showcaseWindow` ≈ (337, 1094)
   - `docInvWindow` ≈ (2057, 919)
   - `trashInvWindow` ≈ (492, 519)
   - `hiddenWindow` ≈ (2097, 1206)
   - `drainInvWindow` ≈ (168, 225)
   - `vendingMachineWindow` ≈ (1499, 1240)
   - `vendingFountainWindow` ≈ (887, 1241)
   - `cassettePlayerWindow` ≈ (2341, 786)
   - `faucetWindow` ≈ (206, 746)
3. 命中测试：在 12 个区域中心调用射线检测，命中路径分别落在 `Node[11]`（back）、`Node FrontInvWindow`（front）、`Node[16]`（showcase）、`Node[14]`（trash）、`Node[15]`（doc）、`Node[8]`（cassette）、`Node[10]`（hidden）、`VendingFountain`、`VendingMachine`、`Node[9]`（faucet）、`Node[13]`（drain）。
4. 代码：`EmporiumEntry.Start` 创建各网格；`PlayerStore.TryAddDirectSellingItemToTable` / `AddDirectToWeightedTable` 的日志分别写 `frontInv` / `backInv`。

> 未验证：`trash` 与升级后 `trashcan` 的窗口复用细节、`back_counter` 是否在其他场景/其他入口被挂接。

## 7. INVENTOR 场景 / afterhours 界面（第二张截图）

![INVENTOR 区域](assets/afterhours-regions.png)

| 图中编号 | 根名 | 实际对象 | 说明 / 限制 |
|---|---|---|---|
| 13 | `back` | `backInvinvElement` / `backInvWindow` | **内侧柜台 / 后备柜台**。不是 afterhours；截图里 `back` 中放着 `toolbox`（工具箱）及其 `toolbox_slot_*` 内容。可用根名 `back` 直接访问 |
| 14 | `afterhours`（通宵区） | `afterhourWindow` | `afterhourInventory`（地面，12×9）、`afterhourPocketSlotInvLeft`（口袋 #1）、`afterhourPocketSlotInvBackpack`（背包，3×3，仅 `BACKPACK_TAG`）、`afterhourPocketSlotInvRight`（口袋 #2）；`AllowOnlyOwnedItems` 限制为自有物品 |
| 15 | `front` | `frontInvinvElement` / `Node FrontInvWindow` | **前台柜台**。INVENTOR 场景右侧这个面板是 `FrontInvWindow`，当前里面有 45 个未拥有的打印机芯片/机器/模组等商店库存 |

> 13 和 15 都是**店内根**，不是 afterhours 的部件；只有 14 属于 afterhours。

补充：

- 14 的标题和槽位文案来自官方 Item 表：`ui_afterhour_ground_title`（地面）、`item_expedition_box_label_pocket1`（口袋 #1）、`item_expedition_box_label_backpack`（背包）、`item_expedition_box_label_pocket2`（口袋 #2）。这是少见的**官方本地化根部件名**，可作为“根名从 i18n 读”的样例。
- 当前 `Selector.RebuildRoots` 只注册了店内根，**没有 `Add("afterhours", e.afterhourInventory)`**；`Selector` 的默认根列表里虽然写了 `afterhours`，实际解析不到。要用脚本操作通宵区，需要后续补注册（建议把 `afterhourInventory` 和三个 pocket 槽都注册进去）。
- `afterhours` 不是单个容器，而是“地面 + 口袋 #1 + 背包 + 口袋 #2”的组合；脚本语言目前一个根名只能对应一个 `GameInventory`，需要决定映射到 ground 还是拆成多个根名（例如 `afterhours_ground`、`afterhours_pocket1` 等）。

### 13 区域的访问

- 13 是根 `back` 的**柜台格子**，直接写 `back` 即可：
  - `take ... from back`
  - `put ... to back`
- 13 上放着的“工具箱”是 `back` 里的一件**容器物品**，不是 13 的 pane。工具箱内部的 `toolbox_slot_0..N` 是这件物品自己的栏（pane），要用**物品名 + pane 名**访问，例如：
  - `take 工具 from 工具箱 toolbox_slot_0`
  - `put 工具 to 工具箱 toolbox_slot_0`
- 注意：`back` 只代表柜台这一层；它没有名为 `toolbox_slot_*` 的 pane。pane 必须挂在**容器物品**的核心词后面。

### 14 的“口袋 #1 / 背包 / 口袋 #2”能否用 pane？

不能。它们是 `afterhourWindow` 下三个**独立的 `GameSlotInventory`**：

- `afterhourPocketSlotInvLeft`（口袋 #1）
- `afterhourPocketSlotInvBackpack`（背包，3×3，仅接受 `BACKPACK_TAG`）
- `afterhourPocketSlotInvRight`（口袋 #2）

它们是兄弟面板，不是 `afterhourInventory`（地面）的 pane；`pane` 子句只解析“物品内部的标签页/面板”，所以这里的标题（`item_expedition_box_label_*`）只是 UI 标题，不是 pane role。

按当前实现，`afterhours` 连根都没有注册，所以 14 的四个容器都不可被脚本寻址。若要让脚本可用，建议注册成独立根而不是硬塞进 pane：

```csharp
Add("afterhours", e.afterhourInventory);                 // 14 地面
Add("afterhours_pocket1", e.afterhourPocketSlotInvLeft); // 口袋 #1
Add("afterhours_backpack", e.afterhourPocketSlotInvBackpack); // 背包
Add("afterhours_pocket2", e.afterhourPocketSlotInvRight);// 口袋 #2
```

这样脚本写 `afterhours` / `afterhours_pocket1` / `afterhours_backpack` / `afterhours_pocket2` 即可；若希望保留“通宵区”作为总根，可把 `afterhours` 固定映射到 ground，其余用带后缀的根名，避免一个根名对应多个 `GameInventory` 的歧义。

## 8. 虚拟根（已确认语义，**尚未实现**）

以下名字不是 `EmporiumEntry` 的单个字段，而是**虚拟根**：解析时动态展开成一个或多个真实 `GameInventory`。本轮只记录设计，未改代码。

| 虚拟根 | 中文别名 | 展开为 | 备注 |
|---|---|---|---|
| `counter` | `柜台` | `[back, front]` | **back 优先**；`back_counter` 不包含在内 |
| `ground` | `地面` | `[afterhourInventory]` | afterhours 界面里的“地面” |
| `pocket1` | `口袋1` | `[afterhourPocketSlotInvLeft]` | afterhours 口袋 #1 |
| `pocket2` | `口袋2` | `[afterhourPocketSlotInvRight]` | afterhours 口袋 #2 |
| `backpack` | `背包` | 当前场景 default 根中所有**自有背包类容器**的内部栏 | 不是槽位本身；规则见 8.3 |

### 8.1 `counter` / 柜台

- 解析为两个根，顺序固定：**`back` 在前，`front` 在后**；某个根为 null 时跳过。
- `take ... from counter`：合并两个根；先收集 `back`，再收集 `front`，去重后参与排序。  
  也就是说同名的物品如果在两个柜台都有，`back` 里的先进入候选。
- `put ... to counter`：按 `back` → `front` 顺序尝试；`back` 放不下才试 `front`。多个目标地址的 overflow 语义仍按现有规则。
- `counter` 不可带 pane：地址上的 `pane` 后缀对它非法（它没有物品内部栏）。
- 中文别名 `柜台` 只指这个虚拟根；`back_counter` 计划删除，不再保留。

### 8.2 `ground` / `pocket1` / `pocket2`

- `ground` → `afterhourInventory`（12×9）；`pocket1` → `afterhourPocketSlotInvLeft`；`pocket2` → `afterhourPocketSlotInvRight`。
- 都是**直接容器**，不是 pane；不能写 pane 后缀。
- 只在 afterhourWindow 出现的场景可达（afterhours / scavenge / inventor / trade）；其他场景解析为空并跳过。

### 8.3 `backpack` / 背包

**不是**固定指向 afterhours 背包槽，而是：

> 当前场景下，所有可达根（`default`）中，属于玩家自己的背包类容器的集合。

- **外出场景**（afterhours / scavenge）：先取 `afterhourPocketSlotInvBackpack` 槽里的自有背包，其内部栏排第一；再扫描 default 根，其它自有背包按 default 根顺序追加。
- **店铺场景**（store_open / store_closed）：扫描 default 根，可能多个自有背包，按 default 根顺序排列。
- **博士 / 交易场景**：同样扫描 default 根，但必须排除 `front` / 交易库存里的**非自有**背包。
- 背包判定：`BACKPACK_TAG` 且有自己的内部栏；按 owned 过滤。
- 同一背包/内部栏去重；没有背包时解析为空。
- 不能带 pane；要指定背包内部栏，写“背包物品名 + pane”。

### 8.4 与现有名字的冲突约定

- 根名优先于物品显示名：`counter` / `ground` / `pocket1` / `pocket2` / `backpack` 以及中文别名作为地址核心词时，先按虚拟根解析；要指同名物品，请用 `"背包"`（引号显示名）或 `` `内部id` ``。
- `backpack` 虚拟根和玩家随身 `inv` 是两个不同容器；`inv` 仍是 24×10 随身背包。
- `counter` 不等于 `back_counter`：后者计划删除，且不会自动包含 `front`。
- 虚拟根都允许在 `with` / `has` / `cell` 等地址修饰词下使用；修饰词分别作用于展开后的每个真实容器（`put` 按顺序尝试）。

### 8.5 实现位置（仅记录）

- `Selector` 中硬编码虚拟根展开：`counter` 返回列表、`ground`/`pocket1`/`pocket2` 返回对应成员、`backpack` 动态扫描；
- `RebuildRoots` 只注册 canonical 根，不注册 afterhours 窗口；
- 解析结果仍是 `List<GameInventory>`，执行器不需要改。

## 9. 拾荒界面（第三张截图）

![拾荒区域](assets/scavenge-regions.png)

| 编号 | 根/成员 | 说明 |
|---|---|---|
| 16 | `afterhourPocketSlotInvLeft`（口袋 #1） | `afterhourWindow` 里的**单格 `GameSlotInventory`**，不是 `afterhourInventory` 的 pane；当前为空 |

- 这是 `SetupAfterhourInv` 的四个并列面板之一：地面、口袋 #1、背包、口袋 #2。
- 16 的标题“口袋 #1”来自 `item_expedition_box_label_pocket1`，只是 UI 标题，不是 pane role；按 §8 的规划应通过独立根 `afterhours_pocket1` 访问，而不是 `afterhours pocket1` 这种 pane 写法。
- 旁边的灰色背包是“背包”面板（`afterhourPocketSlotInvBackpack`，3×3，仅 `BACKPACK_TAG`）的背景；红色工具箱是该面板里的物品，不是独立根。

### 9.1 同一窗口在商店/超市复用

- 超市/杂货店等交易场景也会显示同一个 `afterhourWindow`（地面 / 口袋 #1 / 背包 / 口袋 #2）作为购物/交易暂存区；此时它不是“通宵区”地点，只是复用该窗口。
- 因此 `afterhours` 应理解为**窗口/容器实例**，不是场景判断；脚本按容器访问时不需要知道当前在通宵区还是商店。
- 背景货架是场景美术，不是可寻址根；真正可放物品的仍然只有窗口里的四个 inventory。

### 8.6 已经实现的虚拟根（补充）

当前实现里已经有两个虚拟根，和上面三个“规划中”的虚拟根不是一回事：

| 虚拟根 | 中文别名 | 解析结果 | 说明 |
|---|---|---|---|
| `default` | `默认` | `DefaultRoots()` 返回的当前可达根列表 | 按场景动态计算；例如店内/店外、营业/打烊、通宵区不同。**只能作来源**，编译期禁止作 `to` 目标（`compile.default_source_only`） |
| `trashbin` | `垃圾桶` | `Trashbin()` 返回的当前有效垃圾桶 | 在 `trash`（小垃圾桶）和 `trashcan`（大垃圾桶）之间动态选择“当前在用”的那个，不是固定某一边；可以作来源或目标 |

实现位置：`Selector.ResolveAddresses` 对这两个裸词做特判，分别调用 `DefaultRoots()` / `Trashbin()`；`Selector.Trashbin()` 根据大小垃圾桶是否存在、是否为空/有物品选择有效容器。

注意：

- 这两个也是**根级虚拟名**，不能写 pane；`default` 作为目标会在编译期直接报错，`trashbin` 作为目标合法。
- 它们和 §8.1–8.3 的 `counter` / `ground` / `backpack` 规划是同一层机制，但后三个尚未实现。

---

> 后续改造方案（删除不可达根、场景可达性、配置化别名/虚拟根）见 [ROOT_REGISTRY_PLAN.md](ROOT_REGISTRY_PLAN.md)。

## 10. 更正：afterhours 不是单一根

- 重新核对：`afterhourWindow` 是 `PixelWindow`，内部包含 4 个独立 `GameInventory`（ground / pocket1 / backpack / pocket2），**没有单个 `GameInventory` 可以作为 `afterhours` 根**；
- 当前 `Selector.RebuildRoots` 也没有注册 `afterhours`；
- 之前写的 `afterhours_ground` / `afterhours_pocket1` / `afterhours_backpack` / `afterhours_pocket2` 只是**字段级名字**，不是游戏定义的根名；不再作为 canonical 根；
- `bazar_left` / `swap_buffer` 目前未探测到可交互入口，按“暂不存在”处理；
- afterhours 的四个 inventory 改用**四个硬编码虚拟根**暴露，而不是新造 canonical 根：
  - `ground` → `afterhourInventory`
  - `pocket1` → `afterhourPocketSlotInvLeft`
  - `pocket2` → `afterhourPocketSlotInvRight`
  - `backpack` → 当前场景 default 根中所有**自有背包类容器**的内部栏；外出场景优先 afterhours 背包槽里的背包，其它场景按 default 根顺序，inventor/trade 排除非自有背包
- 虚拟根配置格式过于复杂，已改为**硬编码**；详见 [ROOT_REGISTRY_PLAN.md](ROOT_REGISTRY_PLAN.md) §6。
- **场景更正**：`afterhours` 不是场景；通宵区已拆成三个 `AfterhourLocation`：
  - `DrJacksonLocation` → `inventor`
  - `CommissaryLocation` → `commissary`（配给站）
  - `DumpingGroundLocation` → `dumping_ground`（拾荒）
  三个地点都不含 `inv`；inventor 为 `ground/pocket1/pocket2/backpack/back/front/counter`，commissary / dumping_ground 为 `ground/pocket1/pocket2/backpack`。
- **别名配置更正**：不用区分 virtual / internal，统一 `root.` 前缀；`root.inv=仓库,物品栏`；一个根可多个别名，使用本地化 `.properties` 多文件。
- **场景配置更正**：改为 object list + 字段过滤（`match`），`default` 表示 `default` 虚拟根在该场景的根列表；不再有 `afterhours` 场景项。
- **补充虚拟根 `backpack_slot` / 背包槽**：特指 `afterhourPocketSlotInvBackpack` 槽位本身，只在 inventor / commissary / dumping_ground 可达；store 不可达。
- **`backpack` 统一槽位优先**：所有场景先检查 `backpack_slot`，可达时槽里的背包内部栏排第一；store 槽位不可达，自动跳过。其余背包按 default 根顺序，非自有由通用可达性过滤。
- **别名**：全部用 `root.` 前缀，`root.inv=仓库,物品栏`；新增 `root.backpack_slot=背包槽`。
