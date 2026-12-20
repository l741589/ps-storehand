# 新会话任务：实现 Storehand 根注册表 / 场景可达性改造

你是本仓库的 coding agent。请在**新会话**中按下面任务实现，不要只做分析。

## 项目环境

- 仓库：`D:\Git\dsh\ps-storage-task`
- 游戏：`D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen`（1.0.1.5，Unity 2021.3.45f2，Mono）
- 工程：
  - `src/Storehand.Core`：语言解析/编译/诊断
  - `src/Storehand.Game`：游戏侧运行时、选择器、菜单、自检
- 构建：
  ```powershell
  $env:GameManaged = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed"
  dotnet build src/Storehand.Game/Storehand.Game.csproj -c Release
  ```
- 一键循环（构建 + 停游戏 + 部署 + 重启）：
  ```bat
  tools\cycle.cmd
  tools\cycle.cmd -NoLaunch
  tools\cycle.cmd -DevBuild -Suite all
  ```
- 默认玩家构建（无 `files` 权限、无自检）；开发构建需要重新信任，不能假设可直接加载。
- 实机调试可用 MCP 桥接工具：`get_game_status`、`query_items`、`query_ui`、`raycast_ui`、`get_ui_details`、`get_game_logs` 等。

## 必读文档（按顺序）

1. `docs/ROOT_REGISTRY_PLAN.md` —— 本次改造的设计方案（最重要）
2. `docs/GAME_ENUM_MAP.md` —— 根/场景/虚拟根的探测记录与更正
3. `docs/SCRIPT_SPEC.md` —— 语言规范（地址、pane、根、场景）
4. 当前实现：
   - `src/Storehand.Game/Select/Selector.cs`
   - `src/Storehand.Game/Scripts/ScriptRuntime.cs`
   - `src/Storehand.Game/Exec/BlockExecutor.cs`
   - `src/Storehand.Game/SelfTest.cs`
   - `src/Storehand.Game/Menu/ScriptMenuWindow.cs`（测试结果统计）
   - `tools/deploy.ps1`（配置/资源部署）

## 目标

实现 `ROOT_REGISTRY_PLAN.md` 的设计：

1. 删除不可达根：`back_counter`、`sold`、`bazar_left`、`swap_buffer`、`afterhours`（不是根也不是场景）。
2. 内置 canonical 根表；场景可达性配置；所有地址统一可达性校验，不可达跳过。
3. 中文别名改为本地化 `.properties`，统一 `root.` 前缀，支持多文件/多 locale。
4. 虚拟根硬编码：`default`、`trashbin`、`counter`、`ground`、`pocket1`、`pocket2`、`backpack_slot`、`backpack`。
5. 场景：`menu`、`store_open`、`store_closed`、`inventor`、`commissary`、`dumping_ground`；后三者不含 `inv`。
6. `backpack` 规则：`backpack_slot` 可达时槽位背包优先；store 槽位不可达自动跳过；其余按 default 根顺序；非自有背包由通用可达性过滤。
7. 场景配置用 object list + 字段过滤（`match`），`default` 表示 `default` 虚拟根在该场景的根列表。
8. 运行期 `Skipped` 与 `Failed` 分开统计；菜单测试结果显示跳过。

## 实施步骤建议

### P0 核实（先做，不要凭猜测写代码）

- 确认 `AfterhourLocation` 的 `DrJacksonLocation` / `CommissaryLocation` / `DumpingGroundLocation` 在运行期如何读取（Location 字段/ID）。
- 核对 §7.2 原生保护记录及实际调用路径。
- 确认 `inventor` 的 `back` / `front` / `counter` 是否同属该场景且可交互。
- 确认玩家构建（无 files）下读取配置资源的可行路径：
  - 优先 `ModHelper` mod-data API（`ModData/storehand/...`），或
  - 嵌入 DLL 资源；
  - **禁止**在玩家构建直接使用 `System.IO` 读 `Mods/Storehand/config`（scanner 会拒绝）。
- 把核实结果写到实现笔记/日志，再继续。

### P1 根注册表 / 场景上下文

- 新增 `RootRegistry`（或等价类）：
  - canonical 根表（代码内置，含公开根与隐藏槽位根，定义见 ROOT_REGISTRY_PLAN §3）；
  - 未知、未匹配或暂时无法读取的场景清空权限，静默跳过，不沿用旧场景或回退店内；
  - 场景配置加载（object list + `match` 字段过滤）；
  - `SceneContext`（Location / StorePhase / UiMode）；
  - `ReachableRoots` 缓存与重建。
- 删除 `Selector.RootAliases`、`Selector.RebuildRoots` 中的硬编码根/中文别名。
- 已知根名始终可识别，场景权限与运行时对象分开判断。只缓存权限，每次解析从安装槽读取当前家具。
- 隐藏槽位根可显式使用，用户文档、补全、候选及报错均不得展示其名称。
- 机器根使用空格分隔的 `根 栏`。省略栏时取出枚举全部库存栏，放入按每件物品调用游戏容器自动寻址。显式栏限制最终落点。无库存栏返回空，禁止回退。水龙头和排水口只提供液体操作。

### P2 通用地址可达性

- 所有地址（根、物品、pane、虚拟根展开结果）统一 `IsReachable(target)`：
  - 根：场景权限（含隐藏槽位继承） + 非 null；
  - 物品：owned 且位于可达根下；
  - pane：所属物品可达且 pane 有实际库存。
- `take` / `put` / `with` / `has` / `cell` / `within` 全部走该过滤。
- 跳过语义：
  - 来源不可达 → 跳过该来源，继续其它来源；
  - 目标不可达 → 跳过目标，尝试下一个；
  - 全部不可达 → 语句跳过（`Skipped`），不报错、不算失败。

- 按设计 §7 区分场景可达、可取出和可放入。数量截断与暂存前检查可移除性，操作时复核。指定格也必须验证插入锁和接收条件。锁定或禁止不计失败，不触发溢出停止。

### P3 虚拟根（硬编码）

- `default`：当前场景 default 根列表。
- `trashbin`：始终访问当前垃圾桶家具内部，取消大小垃圾桶旧名及状态分支。
- `counter`：固定 `[back, front]`，back 优先。
- `ground` / `pocket1` / `pocket2` / `backpack_slot`：只在 `inventor` / `commissary` / `dumping_ground` 可达；映射到 `afterhourInventory` / `afterhourPocketSlotInvLeft` / `afterhourPocketSlotInvRight` / `afterhourPocketSlotInvBackpack`。
- `backpack`：
  - 先检查 `backpack_slot`；可达时槽里的自有背包内部栏排第一；
  - store 槽位不可达 → 自动跳过；
  - 再按 `DefaultRoots(scene)` 顺序扫描背包类容器（`BACKPACK_TAG` + 有内部栏）；
  - 扫描时跳过 `backpack` 自身，避免递归；去重；
  - 非自有背包交给 `IsReachable` 过滤，不在扫描逻辑里特判。
- 虚拟根不能带 pane；未实现/不可达返回空集合并跳过。

### P4 别名 properties

- 不再配置内置根。
- 别名文件：
  - `aliases.properties`
  - `aliases.zh_CN.properties`
  - `aliases.en_US.properties`
  - 允许 `*.extra.properties`
- 统一 `root.` 前缀，key = `root.<internalName>`，value = 逗号分隔别名；`root.inv=仓库,物品栏`。
- 多文件按 locale/兜底叠加；别名冲突启动诊断。
- 选择玩家构建可读取的存放位置（见 P0），并同步 `tools/deploy.ps1`。

### P5 场景配置

- `scenes.json`（或等价资源）使用 object list：
  ```json
  {
    "scenes": [
      {
        "id": "inventor",
        "match": { "location": "inventor" },
        "default": ["ground", "pocket1", "pocket2", "backpack_slot", "backpack", "back", "front", "counter"]
      }
    ]
  }
  ```
- `match` 标量=相等、数组=IN、多字段 AND；数组按顺序第一个匹配。
- 场景：
  - `store_open` / `store_closed`：含 `inv`，不含 afterhour 虚拟根；
  - `inventor`：不含 `inv`，含 ground/pockets/backpack_slot/backpack/back/front/counter；
  - `commissary` / `dumping_ground`：不含 `inv`，含 ground/pockets/backpack_slot/backpack。
- 不再有 `afterhours` 场景。

### P6 执行器 / 菜单 / 自检

- `BlockExecutor` 统计 `Skipped`，不把跳过计入 `Failed`。
- `ScriptMenuWindow` 测试结果显示“跳过 N”。
- `SelfTest` 增加：
  - 配置/别名解析；
  - 场景可达性差异及未知场景进入和恢复；
  - 卡死模块、机器运行锁、指定格与普通搬运的双向保护，按设计 §7.2 验收；
  - 不可达根跳过且后续语句继续；
  - 垃圾桶升级及替换家具后重新解析，空槽不回退；
  - 隐藏槽可显式寻址且诊断不泄露名称，机器全栏取出、原生自动放入、显式栏、无库存栏，液体端点与普通库存隔离；
  - `backpack_slot` / `backpack` 优先级（store vs inventor/commissary）；
  - 非自有背包被过滤。

## 硬约束

- 不引入 Harmony、动态代码、原始 `System.Reflection`；需要反射时用游戏 `ModReflect`。
- 玩家构建不得依赖 `System.IO` / `files`；配置资源必须走 ModHelper/嵌入资源。
- 沿用现有空格 pane 语法，允许机器根带栏，同步调整地址解析、搬运准入与跳过处理。
- 不推翻用户手动调过的 `ScriptMenuWindow` 布局；只改必要的测试结果/功能。
- 数据存储仍走 ModHelper mod-data API；脚本名 `.pssh`；mod id `storehand`。
- 修改前先读文件；避免覆盖用户未提交的布局调整。
- 不要只写计划；要实际实现、构建、测试、部署。

## 验证要求

1. L0：
   ```powershell
   dotnet run --project tests/Storehand.Core.Tests/Storehand.Core.Tests.csproj -c Release
   ```
2. 开发构建自检（如可用）：
   ```bat
   tools\cycle.cmd -DevBuild -Suite all
   ```
3. 玩家构建至少验证：构建 0 错误、mod 加载、菜单能打开、脚本测试/保存/删除不回归。
4. 场景可达性需要至少实机/桥接验证：
   - store：`front`/`vending_*` 营业/打烊差异；
   - inventor：`inv` 不可达，ground/pockets/backpack 可达；
   - commissary / dumping_ground：ground/pockets/backpack；
   - `backpack_slot` 在 store 不可达、在三个 afterhours 地点可达；
   - 不可达地址被跳过且后续语句继续。

## 文档同步

完成后更新：
- `docs/ROOT_REGISTRY_PLAN.md`：状态、已实现项、偏差；
- `docs/GAME_ENUM_MAP.md`：根/虚拟根/场景最终结论；
- `docs/DEV_TEST_PLAN.md` / `docs/ACCEPTANCE.md`：新增用例和结果。

## 开始前先回答

1. 你打算把别名/场景资源放在哪里，玩家构建如何读取？
2. 如何判定 `Location` 并保证未识别场景安全返回空集？
3. 场景 `inventor` 的 `counter` 是否包含 `[back, front]`，你准备如何验证？

如果这三点无法核实，先做 P0 探测，不要直接写实现。
