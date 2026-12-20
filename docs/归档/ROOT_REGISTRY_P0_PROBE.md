# 根注册表改造 —— P0 探测记录

> 状态：P0 静态探测完成；实机复核完成 save 4 的主要读取项（见 §7），inventor 场景仍未实机进入。  
> 对应任务：[ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md](ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md) 的 P0。  
> 方法：反编译 `Assembly-CSharp.dll`（`tools/Dump` / `tools/IlScan`）+ 游戏内 MCP 只读观察（`get_game_status`、`get_snapshot`、`query_items`、`get_item_details`、`query_localization`）。  
> 游戏版本：1.0.1.5（Unity 2021.3.45f2，Mono）；探测日期：2026-12-13。

## 1. 结论速览

| # | 问题 | 结论 | 依据 | 状态 |
|---|---|---|---|---|
| 1 | 运行期如何判定 `AfterhourLocation` | `ModHelper.IsOutsideStore()` 返回 `MapUIManager.Instance.IsOutside`；`ModHelper.GetCurrentAfterhourLocationId()` 返回 `MapUIManager.Instance.Current.Id`（不在外出时返回 `""`）。原生 id 为 `dr_jackson` / `commissary` / `dumping_ground`；`vanilla` 常量存在但 `EnsureVanilla` 只注册前三个地点 | `ModHelper`、`MapUIManager`、`AfterhourLocation`、`DrJacksonLocation/CommissaryLocation/DumpingGroundLocation` 的 IL | 静态确认 |
| 2 | `binState`（`trash` / `trashcan`）可靠判定 | **不是“桶是否存在”**。`trashInvElement` 是 1 格槽位，里面放 `trashcan` 家具物品；真正的垃圾区是 `trashcan` 家具的 content inventory（`trashcan.contentWindow.child`，10×10，升级后 17×10）。`EmporiumEntry.trashcanInvElement` 在读档后可能为空/失效（实机已复现），不能用于存储或判升级。可靠判定：`NetworkUpgrade.IsTrashcanUpgradeUnlocked()`，或活的 trashcan 家具 content grid 的 `inventoryShape.width` | `MiscItemDirectory.Trashcan`、`EmporiumEntry.AddAlwayItems/UpgradeTrashcan/UpgradeFixtureGrid`、`PlayerStore.ClearTrash/LoadGame`、`StoreUIManager.TryTrashHoveredItem`；§7 实机结果 | 静态 + 实机确认（save 4） |
| 3 | `inventor` 的 `back` / `front` / `counter` 是否同场景可交互 | **是**。`DrJacksonLocation` 覆写 `ShowsStoreCounters => true`，`Arrive()` 显式 `Show()` 前台/后台窗口并扩展前台；`GetFrontCounterPosition` / `GetBackCounterPosition` 都返回该场景内的真实坐标；`Leave()` 负责清场并恢复。`counter = [back, front]` 成立 | `DrJacksonLocation`、`MapUIManager`、`EmporiumEntry` 的 IL | 静态确认；实机复核待做 |
| 4 | 玩家构建（无 `files`）如何读配置 | 用 `ModHelper.ReadModFileText(modId, "config/...")` / `ModFileExists`（读 **mod 自己的目录**），不需要 `files` 能力；也可用 `ModData` API。直接 `System.IO.File/Directory/...` 会被 `ModScanner/Pass` 判为 `files` 能力，空 `<Capabilities />` 会被拒 | `ModHelper` 的 IL、`ModRestrictedAttribute` 属性表、`ModScanner/Pass` 的分类逻辑 | 静态确认 |

## 2. P0-1 场景 / Location

### 2.1 可用的官方读取入口

`ModHelper` 里已经有两个 **public static** 的封装，优先直接调用，不需要反射：

```csharp
bool outside = ModHelper.IsOutsideStore();                 // MapUIManager.Instance != null && Instance.IsOutside
string locId = ModHelper.GetCurrentAfterhourLocationId();  // Instance.Current != null ? Current.Id : ""
```

IL 证据：

- `ModHelper.IsOutsideStore` → `MapUIManager.get_Instance()` → `MapUIManager.get_IsOutside()`；
- `MapUIManager.get_IsOutside` → `get_Current() != null`；
- `ModHelper.GetCurrentAfterhourLocationId` → `MapUIManager.Instance.Current == null ? "" : Current.Id`。

`MapUIManager.Current` 的生命周期（IL）：

- `<Travel>b__0` 在黑屏切换完成后 `set_Current(location)`；
- `MapUIManager.OnReturning` 第一件事就是 `set_Current(null)`；
- 因此“外出中”与 `Current != null` 等价，旅行过场中会短暂为 null。

### 2.2 原生 Location id

`AfterhourLocation` 的常量（DseCecil 读 `FieldDefinition.Constant`）：

```text
AfterhourLocation::VANILLA        = vanilla
AfterhourLocation::DUMPING_GROUND = dumping_ground
AfterhourLocation::COMMISSARY     = commissary
AfterhourLocation::DR_JACKSON     = dr_jackson
```

三个子类的 `get_Id` 也分别返回上述字符串。`AfterhourLocation.EnsureVanilla()` 只 `Insert` 了 `DumpingGroundLocation`、`CommissaryLocation`、`DrJacksonLocation`，**没有** vanilla 子类；`vanilla` 目前只是常量。

场景映射固定为：

| 运行期 id | Scene.Location |
|---|---|
| `dr_jackson` | `inventor` |
| `commissary` | `commissary` |
| `dumping_ground` | `dumping_ground` |
| 其他（含模组地点 / `vanilla`） | 未定义；建议按“无场景”处理或提供 fallback，需要产品决策 |

### 2.3 StorePhase

`PlayerStore/StoreState` 枚举：

```text
CLOSED = 0
OPEN   = 1
MORNING = 2
```

`PlayerStore.storeState` 是 public 字段；现有 `Selector.StoreIsOpen()` 用 `Convert.ToInt32 == 1` 是正确方向。注意 `MORNING` 属于“未开门”，应归入 `store_closed` 阶段。

### 2.4 其他“位置”字段（不足以单独判定场景）

- `PlayerStore.playerLocation`：`IN_STORE = 0`、`INVENTOR = 1`。只有 `DrJacksonLocation.Arrive` 会设为 `INVENTOR`、`OnArriveStore` 设回 `IN_STORE`；**不能**区分 commissary / dumping_ground，不能作为场景主判据。
- `EmporiumEntry.OnLeaveStore` 会隐藏 `inv/front/back/showcase/doc/trash/...` 一批窗口；`MapUIManager.OnGoingOutside` 再调用 `ShowAfterhourInv()`。可见性只能作为辅助信号，不要拿窗口 active 状态当场景判据。

### 2.5 菜单

无存档 / 主菜单时沿用现有守卫：`EmporiumEntry.Instance == null` → 不注册任何根。新游戏开始后世界会就绪（`OnNewGameStarted`），它仍属于 store 场景，不是 menu。

## 3. P0-2 垃圾桶状态（重要更正）

### 3.1 实际结构

`EmporiumEntry.Start` 里：

```csharp
trashInvWindow  = new PixelWindow(false, null, 0);      // 透明
trashInvElement = new GameSlotInventory();              // 1 格槽位
trashInvWindow.Attach(trashInvElement); trashInvWindow.Show();
```

`AddAlwayItems`（Start 内调用）无条件创建垃圾桶家具并放进槽位：

```csharp
trashcan = DirectoryMaster.Item("trashcan", true);      // MiscItemDirectory.Trashcan()
trashcan.uniqueId = -102;
GraphUtils.TryAcceptAll(trashInvElement, trashcan, -1);
```

`MiscItemDirectory.Trashcan()` 创建 **10×10** 的 `GameGridInventory`，把它设为家具物品的 content window，并写入 `EmporiumEntry.trashcanInvElement`：

```text
new GameGridInventory(10, 10) → 设为 item.contentWindow.child
EmporiumEntry.set_trashcanInvElement(gridInventory)
```

所以：

- `trashInvElement` = **家具槽**，`childItems` 只有一件：`trashcan` 家具本身；
- `trashcanInvElement` 在**创建时**指向家具 content grid，但**读档后可能失效**（见 §7.2 的实机结果）；活的垃圾区应通过 `trashcan.contentWindow.child` 获取；
- 游戏自己的丢弃路径 `StoreUIManager.TryTrashHoveredItem` 是直接取 `trashcan.contentWindow.child`，不是 `trashInvElement`；
- `PlayerStore.ClearTrash` 遍历 `trashcan` 的子节点；
- `PlayerStore.LoadGame` 把 `trashcanInvJSON` 解码到 `trashcan.contentWindow.child`。

### 3.2 升级只改容量

- `NetworkUpgradeList.CreateTrashcanUpgrade` 定义 `TRASHCAN_UPGRADE`，解锁回调是 `EmporiumEntry.UpgradeTrashcan()`；
- `UpgradeTrashcan()` → `UpgradeFixtureGrid(trashcan)`；
- `UpgradeFixtureGrid`：若网格不是 `17×10`，`SetShape(17, 10)`；
- `LoadFixtureUpgrades` 在读档时若 `TRASHCAN_UPGRADE` 已解锁，也会调用 `UpgradeTrashcan()`。

因此：

| 状态 | 活的 trashcan content grid 尺寸 |
|---|---|
| 未升级（base） | `10 × 10` |
| 已升级（upgraded） | `17 × 10` |

`binState` 的可靠判定建议：

1. 首选：`NetworkUpgrade.IsTrashcanUpgradeUnlocked()`（public static；语义与 `LoadFixtureUpgrades` 一致）；
2. 备选：**活的** trashcan 家具的 content grid：`EmporiumEntry.Instance.trashcan.contentWindow.child as GameGridInventory` → `inventoryShape.width`（10/17）；
3. **不要**用 `EmporiumEntry.trashcanInvElement`：实机已证明读档后该字段可能指向空/失效网格（见 §7），既不能当存储，也不能用于判升级；
4. **不要**用“`trashcanInvElement` 是否为 null”或“桶里有没有物品”。

### 3.3 对现有实现/计划的直接影响

- 现有 `Selector.Trashbin()` 的“大桶空就用大桶、否则用小桶”逻辑是错的：`trash` 是槽位且几乎总是非空；`trashbin` 会随垃圾多少在不同容器间跳变。
- 实机（save 4）已复现：`EmporiumEntry.trashcanInvElement` 为空，而 `trashInvElement` 里的 trashcan 家具内部有 2 件垃圾（报纸、事件回执单）——详见 §7。
- `ROOT_REGISTRY_PLAN.md` §5 的“base 只有 `trash` 可达；upgraded 只有 `trashcan` 可达”与游戏事实不符：`trash`/`trashcan` 不是升级前后两个桶，而是“家具槽”与“家具内部”。
- `SCRIPT_SPEC.md` §12.E 的“`trashcanInvElement` 为空时回退到 `trashInvElement`；两者都是 `GameSlotInventory`”也不准确：前者是 `GameGridInventory`，后者才是 `GameSlotInventory`。
- 建议：`trashbin` 虚拟根指向**活的 trashcan 家具内部**（`trashcan.contentWindow.child`），不要指向 `trashcanInvElement`；`trash` 若要保留，作为兼容别名也指向同一个真实垃圾区（或明确标注“家具槽，不是存储”）。升级状态只影响容量/诊断，不影响可达性。

## 4. P0-3 inventor 的 back / front / counter

### 4.1 结论：同属 inventor 场景，且被显式显示

`DrJacksonLocation`：

```text
get_ShowsStoreCounters() => true          // 基类返回 false
Arrive():
  PlayerStore.playerLocation = INVENTOR
  frontInvWindow.Show()
  backInvWindow.Show()
  MapUIManager.TransferBackInvToCounter()
  ExpandFrontCounterGrid()
  FitExpandedFrontCounterAboveBag()
  StoreClientList.PlaceInventorInventory(...) / PlaceInventorSpecialStock()
Leave():
  把 front/back 里的自有物品搬出
  ResetFrontCounterGrid(); ClearFrontInv(); ClearBackInv(true); TransferCounterToBackInv()
  再把搬出的物品放回 back
```

`GetFrontCounterPosition` / `GetBackCounterPosition` 都返回真实坐标；`EmporiumEntry.GetFrontInvPosition` / `GetBackInvPosition` 用它们把两个窗口定位到 Dr. Jackson 场景。

`CustomUIItemSpawner.SpawnTarget` 也把 `ShowsStoreCounters` 作为“物品生成到 `backInvinvElement`”的条件之一，说明该场景确实使用店内柜台。

### 4.2 两个必须记录的行为差异

1. **进场时 `back` 会被清空到隐藏缓冲**
   `MapUIManager.TransferBackInvToCounter()` 把 `backInvinvElement` 的所有物品 `Expel` 后 `UncheckedAccept` 到 `backInvinvElementCounter`（18×4，**没有窗口**）；离开时 `TransferCounterToBackInv()` 再搬回来。
   因此：在 inventor 场景里读 `back` 时，玩家原先的后仓库存在隐藏缓冲中，`back` 窗口通常是空的；`back` 仍然可以作为脚本的放/取目标（窗口已 Show），但“进来之前的 back 库存”不在 `back` 里。
2. **`front` 在 inventor 里是博士的货架**
   `StoreClientList.PlaceInventorInventory` 会把博士库存放进前台（GAME_ENUM_MAP 里记录的 45 件非自有打印机芯片等）。通用 `IsReachable` 的 owned 过滤会把它们排除；不影响 `front` 作为可达根。

### 4.3 结论

- `counter = [back, front]` 在 inventor 成立；
- `back` / `front` / `counter` 应加入 inventor 的 default 列表（与计划一致）；
- 不要因为 `back` 为空就判定不可达；可达性由场景决定，不由内容决定。

## 5. P0-4 玩家构建的配置资源读取

### 5.1 可用 API（均无 `ModRestrictedAttribute`）

`ModHelper` 中以下成员都是 `public`；另外用 DseCecil 扫描了全程序集的 `[ModRestricted]` 特性，确认它们都**没有**被限制：

```text
GetModFolder(modId) / GetModDataFolder(modId)
ModFileExists(modId, relativePath)
ReadModFileBytes / ReadModFileText
ModDataFileExists / ReadModDataFileBytes / ReadModDataFileText
WriteModDataFileBytes / WriteModDataFileText / DeleteModDataFile / ListModDataFiles
```

IL 里 `ReadModFileText` 只做 `RequireInside(GetModFolder(modId), relative)`（路径必须落在 mod 目录内），然后 `File.ReadAllText`；`ReadModDataFileText` 同理落在 `ModData/<modId>` 内。没有能力检查、没有阻止调用。全程序集的 `[ModRestricted]` 里，与 `files` 相关的只有 `SaveFiles`。

### 5.2 System.IO 的真实边界

`ModScanner/Pass` 的受限类型表包含：

```text
System.IO.File / FileStream / Directory / FileInfo / DirectoryInfo /
FileSystemInfo / FileSystemWatcher / DriveInfo /
System.IO.Compression.ZipFile / System.IO.IsolatedStorage.* /
System.IO.MemoryMappedFiles.* / StreamReader / StreamWriter
```

直接调用这些 → 被归类为 `files` 能力；玩家构建 `<Capabilities />` 为空，会被拒/要求批准。当前玩家构建里出现的 `System.IO.Compression.ZipArchive`（只在 `MemoryStream` 上工作，见 `ScriptStore`）不在受限表里，实际能加载，这可以作为“内存流可用、文件 API 不可用”的佐证。

### 5.3 建议的配置存放/读取方案

1. 默认配置随 mod 发布：`Mods/Storehand/config/aliases.properties`、`aliases.<locale>.properties`、`scenes.json`；用 `ModHelper.ReadModFileText("storehand", "config/...")` 读取，`ModFileExists` 判断存在。
2. 用户覆盖：`ModData/storehand/config/...`（`Application.persistentDataPath/ModData/storehand`）。用 `ReadModDataFileText` 读、`ListModDataFiles` 枚举；适合允许任意 `*.extra.properties`，也避免改 mod 安装目录。
3. **mod 目录没有列举 API**：`ModHelper` 只有 `ListModDataFiles`（ModData），没有 `ListModFiles`；`GetModFolder` 只返回路径字符串。玩家构建又不能用 `System.IO.Directory.GetFiles`。因此“允许任意 `*.extra.properties`”若放在 mod 目录，必须额外提供一个索引文件（如 `config/aliases.index`，一行一个文件名），否则只能靠固定文件名或放在 ModData。
4. `tools/deploy.ps1` 需要同步复制 `mod/config/**` → `Mods/Storehand/config/**`；开发构建可选地把同样的文件播种到 ModData 作为覆盖层。

### 5.4 Locale 代码（与计划里的文件名不一致）

实际 Locale 代码来自 `LocHelper.GetCurrentLocaleCode()`（= `LocalizationSettings.SelectedLocale.Identifier.Code`）。`LocHelper` 的自动检测语言列表为：

```text
de, en, es, fr, ja, pl, ru, zh
```

MCP `query_localization` 也报告当前 locale 为 `zh`（切 `en` 可读）。因此计划里的：

```text
aliases.zh_CN.properties
aliases.en_US.properties
```

与游戏实际代码不符。建议：

- 规范文件名用 `aliases.zh.properties` / `aliases.en.properties`；
- 加载器同时接受 `zh-CN`、`zh_CN`、`en-US`、`en_US` 等变体（归一化）；
- 兜底链：`aliases.properties` → 语言精确码 → 语言主码（`zh-CN` → `zh`）→ `en`。

## 6. 额外发现（会影响根表设计，建议在 P1 前决策）

### 6.1 多个 canonical 根是“家具槽”，不是存储

`EmporiumEntry.Start` 中，下列成员都是 `new GameSlotInventory()`（1 格槽位）（除 `swapBuffer` 外都配透明窗口）：

```text
docInvElement / trashInvElement / drainInvElement / faucetElement /
cassettePlayerElement / vendingMachineElement / vendingFountainElement /
swapBufferElement
```

对应家具物品由 `AddAlwayItems` 放进槽位（`dossier`、`trashcan`、`drain`、`faucet`、`cassette_player`），真正的库存是**家具物品自己的** `contentWindow.child`：

- `doc`：`dossier.contentWindow.child`（`PlayerStore.LoadGame` 把 `docInvJSON` 解码到这里）；
- `trashcan`：`trashcan.contentWindow.child`（见 §3）；
- `vending_machine` / `vending_fountain`：`VendingMachineHelper.UnlockVendingMachine` / `VendingFountainHelper.UnlockVendingFountain` 把 `vending_machine` / `vending_fountain` 家具 item 放进对应槽位，再把 `*_core` 与商品放进家具 item；`EncodeSaveItem("save_bag", element, window)` 的存档方式也表明槽位只是保存/挂载点；
- `cassette_player` 走同样的 `EncodeSaveItem` 槽位挂载；
- `faucet` / `drain` 在 `AddAlwayItems` 里也是先放家具物品，再操作家具内部。

也就是说：`ROOT_REGISTRY_PLAN.md` §3.1 直接按成员名映射，会让 `doc` / `vending_*` / `faucet` / `drain` / `cassette_player` / `trash` 指向“装着家具的槽”，而不是“家具内部”。`GameSlotInventory.TryFindOneValidInventorySlot` 在槽位已有 `currentItem` 且目标物品不同、又没有 `slotSearchPassthroughForItemFunc` 时直接返回 null（IL 明确），所以 `put to doc` / `put to trash` 这类写法并不可靠。

建议在 P1 的 canonical 表里为每个名字增加“解析方式”：

| 名字 | 解析 |
|---|---|
| `inv` / `back` / `front` / `showcase` / `hidden` | 直接 inventory |
| `doc` | `dossier` 的 content inventory |
| `trash` / `trashcan` / `trashbin` | `trashcan` 的 content inventory |
| `vending_machine` / `vending_fountain` / `faucet` / `drain` / `cassette_player` | 槽位里的家具 item 的 content inventory；槽位为空/家具不存在时不可达 |
| `afterhour*` / `ground` / `pocket*` / `backpack_slot` | 直接 inventory（pocket / slot 本身就是容器） |
| `back_counter` / `swap_buffer` / `sold` | 不作为脚本根（隐藏缓冲 / 无窗口） |

> 这一条与用户当前计划有偏差，建议在实现前确认“脚本写 `doc` / `trash` 时到底想操作槽位还是内部存储”。如果目标是“能用”，应指向内部存储；如果目标是“保持旧行为”，则应保留槽位并在文档里标注限制。

### 6.2 `afterhours` 确实不是根

`SetupAfterhourInv`（`EmporiumEntry.Start` 内调用）创建：

- `afterhourInventory`：12×9 地面；
- `afterhourPocketSlotInvLeft` / `afterhourPocketSlotInvRight`：口袋 #1 / #2（`GameSlotInventory`，仅自有物品）；
- `afterhourPocketSlotInvBackpack`：`GameSlotInventory(3,3,true,false)` + `AllowOnlyTaggedItem(BACKPACK_TAG, ownedOnly: true, excludeContainer: false)`；
- `afterhourWindow` 是 `PixelWindow`，挂 `MachineryPanelRow`，面板 role 为 `ground` / `pocket1` / `backpack` / `pocket2`。

不存在单个 `GameInventory` 可作为 `afterhours` 根；计划里删除它是正确的。

`ground` 的添加过滤器 `EmporiumEntry/<>c::<SetupAfterhourInv>b__300_0`：

```text
if item is hazardous waste and current location != null and !AllowsHazardousWaste: reject
if !IsItemOwned(item): reject
```

`IsItemOwned(item)` = `item.IsTag("IS_OWNED_TAG")`。

### 6.3 `backpack` / `backpack_slot`

- `backpack_slot` 是 `afterhourPocketSlotInvBackpack`（3×3 槽位），只接受带 `BACKPACK_TAG` 的**自有**物品；
- 外出时 `EmporiumEntry.TransferBackpackToInv()` 把 `selectedBackpack`（由 `ResponseList.CreateAfterhoursResponse` 选择）放进该槽位，然后清空 `selectedBackpack`；
- `GameSlotInventory.childItems` 返回 `[currentItem]`，所以从槽位拿背包 → `InventoryOf(backpack)` 就是它的内部栏；
- 背包判定：`item.IsTag("BACKPACK_TAG")` 且 `item.contentWindow.childElement as GameInventory != null`（现有 `Selector.InventoryOf` 已可用）。

### 6.4 其他已确认可删/不可作根的成员

- `back_counter`：`backInvinvElementCounter` 是 18×4 隐藏网格，无窗口；inventor 进场/离场时作为 back 的临时缓冲（见 §4.2）。不作为脚本根正确，但它不是“完全没用”，实现时不要误删缓冲逻辑。
- `swap_buffer`：`Start` 创建后把 handler 的 GameObject 直接 `SetActive(false)`，仅用于 `GraphUtils.SwapItemsInPlace` 的内部交换。
- `sold`：`soldElement` 由 `SoldItem` 逻辑使用、存档会保存；没有玩家可交互窗口。
- `bazar_left`：`bazarLeftinvElement` 是 24×4 网格 + 窗口，`Start`/`Validate` 只做初始化和定位；当前场景没有可交互入口，按计划删/暂按不存在合理。

### 6.5 现有实现的明显问题（P1 要改掉）

- `Selector.DefaultRoots()` 的外出分支仍在使用 `afterhours` / `bazar_left` / `swap_buffer`，其中 `afterhours` 根本没有注册；且外出分支包含 `inv`，与计划“三个 afterhour 地点不含 inv”相反。
- `DefaultRoots()` 店内分支没有 `inv`、`cassette_player`、`faucet`、`drain`，与计划的新 default 列表不符。
- `Trashbin()` 的“按空/非空选桶”逻辑见 §3.3。
- `RootAliases` 的「柜台 → back_counter」与「垃圾桶 → trash」都需要按新表清理。

## 7. 实机复核（save 4，2026-12-13 21:42）

### 7.1 会话

通过游戏 UI 载入 **第 4 存档（第 122 天，72290 信用点，打烊后）**，MCP 状态：

```text
ready=true  saveSlot=4  day=122  playerLocation=IN_STORE
store_state: stage=CLOSED  location=IN_STORE
worldId=027696b6af09473c8421d49bdac594df
```

只做只读查询（`get_snapshot` / `query_items` / `get_item_details`），没有存档或修改游戏状态。

桥接的 `query_items` 根名来自 `ModDevBridge.ItemQueries.Roots`（IL 已核）：

| bridge root | 解析到的游戏成员 |
|---|---|
| `inv` | `EmporiumEntry.invElement` |
| `back` | `backInvinvElement` |
| `back_counter` | `backInvinvElementCounter` |
| `front` | `frontInvinvElement` |
| `doc` | `docInvElement` |
| `showcase` | `showcaseElement` |
| `trash` | `trashInvElement` |
| `afterhours` | `afterhourWindow` |
| `hidden` | `hiddenElement` |
| `trashcan` | `trashcanInvElement` |
| `vending_machine` / `vending_fountain` | 对应 `*Element` 槽位 |

`query_items` 默认 `recursive=true`，会沿 `GraphNodeStorage.children` 下钻；这正是 `trash`/`doc` 能看到家具内部物品的原因。

### 7.2 实机确认结果

| root | recursive | 实机结果 |
|---|---|---|
| `trash` | true | **3 件**：`trashcan`（uid -102，depth 1）+ `newspaper`（uid 535110，depth 4）+ `sec_slip`（uid 540447，depth 4） |
| `trash` | false | 1 件：只有 `trashcan` 家具本身 |
| `trashcan` | true | **0 件**（`visitedNodes:1`） |
| `doc` | true | 63 件：`dossier`（uid -101，depth 1）+ 62 件文档（depth 4） |
| `doc` | false | 1 件：只有 `dossier` |
| `vending_machine` | true | 29 件：`vending_machine`（uid 38142，depth 1）+ 机器库存（depth 5） |
| `vending_fountain` | true | 2 件：`vending_fountain`（uid 479164，depth 1）+ `vending_fountain_core`（depth 5） |
| `back_counter` | true | 0 件（店内，柜台缓冲为空） |
| `afterhours` | true | 0 件（root 存在；`afterhourWindow` 的 4 个面板在店内为空） |
| `front` | true | 0 件（打烊状态） |
| `hidden` | true | 0 件 |
| `showcase` | true | 7 件 |
| `back` | true | 1 件（`neuroactive_perfume`） |
| `inv` | true | 1452+ 件（`node_limit`，扫描不完整） |

对报纸（uid 535110）的 `ancestorContainers`：

```text
GameGridInventory (distance 0)
  PixelWindow (1)
    trashcan GameItemElement (2)
      GameSlotInventory (3)
        PixelWindow (4)
```

这直接证实了 §3/§6.1 的结构：`trashInvElement` 是槽 → 里面是 `trashcan` 家具 → 家具的 `contentWindow.child` 才是垃圾区。

**关键实机结论：`EmporiumEntry.trashcanInvElement` 在这个读档会话里是空的**，而同一时刻 `trash` 槽里的 `trashcan` 家具内部有 2 件垃圾。也就是说：

- 不能把 `trashcanInvElement` 当垃圾存储（会读到空）；
- 不能用 `trashcanInvElement.inventoryShape` 判 `binState`（该字段可能是读档/解码过程留下的失效网格）；
- 应使用 **`EmporiumEntry.trashcan.contentWindow.child`**（活的家具内部）或 `NetworkUpgrade.IsTrashcanUpgradeUnlocked()`。

同理，`doc`/`vending_machine`/`vending_fountain` 的实机数据都表明“槽位 + 家具内部”的两层结构；§6.1 的“按家具内部解析”建议成立。

### 7.3 未完成的实机项

1. **inventor 场景的运行时验证没做成**：当前 save 4 在店内、打烊；`StoreDoor.OnClick` 的放行条件是 `isAfterhoursIntroduced`、`storeState == CLOSED`、`visitLeftTonight > 0`（还有重伤/事件/perk 排除）。本次点击没有触发，无法进入 afterhour。
2. 之后载入第 121 天“打烊后 · 已外出”的副本（saveSlot=6），游戏状态仍是 `IN_STORE` / `stage=CLOSED`——**存档列表里的“已外出”不等于载入后就在外面**，不能作为场景验证的捷径。
3. 因此 inventor 的 `front`/`back`/`counter` 运行时显示与 `backInvinvElementCounter` 搬移、commissary/dumping_ground 的 `ground`/`pocket1`/`pocket2`/`backpack_slot` 仍只有静态证据；`binState` 的 10/17 也没有 visually 验证（但已证明不能依赖 `trashcanInvElement`）。

### 7.4 测试存档说明

`docs/GAME_ENUM_MAP.md` 与 `ModData/storehand/slots/4/*` 对应的是 **第 4 存档（第 122 天）**；本次已按用户授权切换到它。save 4 目前在游戏内是“打烊后、未外出”的合法存档；本轮没有保存，游戏内存状态未回写。

## 8. 复现命令

在 `tools/Dump` 目录：

```powershell
$asm = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll"

.\Dump.exe $asm AfterhourLocation
.\Dump.exe $asm MapUIManager
.\Dump.exe $asm EmporiumEntry
.\Dump.exe $asm -il:ModHelper.GetCurrentAfterhourLocationId
.\Dump.exe $asm -il:ModHelper.IsOutsideStore
.\Dump.exe $asm -il:MiscItemDirectory.Trashcan
.\Dump.exe $asm -il:EmporiumEntry.UpgradeFixtureGrid
.\Dump.exe $asm -il:EmporiumEntry.LoadFixtureUpgrades
.\Dump.exe $asm -il:StoreUIManager.TryTrashHoveredItem
.\Dump.exe $asm -il:PlayerStore.ClearTrash
.\Dump.exe $asm -il:DrJacksonLocation.Arrive
.\Dump.exe $asm -il:DrJacksonLocation.Leave
.\Dump.exe $asm -il:MapUIManager.TransferBackInvToCounter
.\Dump.exe $asm -il:EmporiumEntry.SetupAfterhourInv
.\Dump.exe $asm -il:ModScanner/Pass::CheckCall
.\Dump.exe $asm -il:LocHelper::.cctor
```

`-il:` 里带构造函数的类型要用 `Type::.ctor` / `Type::.cctor`（用 `::`），否则会被拆成 `Type.` + `ctor`。

## 9. 对计划的修订建议（P1 前）

1. **垃圾桶模型改写**：`trashbin` 指向**活的 trashcan 家具内部**（`trashcan.contentWindow.child`），不是 `trashcanInvElement`；`binState` 用 `NetworkUpgrade.IsTrashcanUpgradeUnlocked()`（或活家具的 grid width），只用于容量/诊断。`trash` 语义在实现里二选一：兼容别名映射到同一垃圾区，或保留但文档标为家具槽。
2. **canonical 表增加“解析方式”**（槽位 / 直接 inventory / 家具内部），见 §6.1；否则 `doc`、`trash`、`vending_*` 等根会指错对象。
3. **不要用“槽位非空”判可达**：`faucet`（`AddAlwayItems` 总会放家具）和 `vending_*`（未解锁时槽位存在但为空 / 家具未生成）都需要额外状态。已有状态入口：`EmporiumEntry.IsWaterTapUnlocked()`、`PlayerStore.isVendingMachineUnlocked` / `isVendingFountainUnlocked`；如果按“家具内部 inventory 存在”解析，也可以自然得到不可达。
4. **别名文件命名按 `zh` / `en`**，并兼容 `zh_CN` / `en_US` 变体；不要只按计划里的 `zh_CN`。
5. **配置来源**：默认用 `ReadModFileText`（mod 目录），用户覆盖放 ModData；`*.extra.properties` 的目录列举在 mod 目录不可行，需要索引文件或只放 ModData。
6. **场景配置**：`inventor` 的 `back` 可空（隐藏缓冲），不要用“容器是否有物品”判可达；可达性只看 `SceneContext` + `when` + 引用非空。
7. **`inv` 排除**：静态已确认 `OnLeaveStore` 会隐藏 `invWindow`，`DrJacksonLocation.Arrive` 不会重新 Show 它；三个 afterhour 地点不含 `inv` 的依据成立。
