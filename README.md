# Storehand（店伙计）

《深空当铺 / Probably Stolen》1.0.1.5 的事件驱动仓储脚本 MOD。
玩家用 `.pssh` 脚本描述「在什么游戏事件、满足什么条件时，把哪些物品从哪个容器搬到哪个容器」；
MOD 负责解析脚本、订阅游戏事件、选择物品/容器并调用游戏原生搬运逻辑。

- 开发版脚本使用[统一选择器](docs/SELECTOR_DESIGN.md)，事件等未变更规则沿用 [v0.41](docs/SCRIPT_SPEC.md)。
- 模块 ID：`storehand`
- 脚本扩展名：`.pssh`
- 脚本管理器默认快捷键：`I`（可在游戏按键设置中改绑）
- 运行环境：Probably Stolen 1.0.1.5 / Unity 2021.3.45f2 / Mono

本文面向**开发者**与**AI agent**，说明仓库结构、构建方式、事实来源与协作边界。

---

## 1. 架构速览

仓库拆成两个程序集，核心原则是**语言层与游戏层物理隔离**：

```
Storehand.Core.dll      纯 .NET 语言层（零 Unity / 零游戏程序集引用）
  └─ 脚本解析、编译、诊断、字段值模型与纯逻辑匹配
        ▲
Storehand.Game.dll      游戏侧运行时（引用 Unity / Assembly-CSharp / Core）
  └─ 生命周期、事件桥、脚本加载与存储、规则执行、选择与搬运、
     字段 provider、脚本管理器界面、开发期自检与运行时图导出
        ▲
UnityEngine / Assembly-CSharp（游戏程序集）
```

运行链路：

1. 脚本管理器把 `.pssh` 写到运行时目录；游戏存档时把运行时目录快照进当前存档的 zip。
2. 脚本运行时调用 Core 编译脚本。
3. 事件桥收到游戏 `ModHook` 事件后分派给匹配的规则块。
4. 执行器通过选择器、搬运器和字段 provider 执行选择与搬运。

**硬约束**：`Storehand.Core` 不得引用 Unity、`Assembly-CSharp` 或 `Storehand.Game` 的类型；
这是靠工程引用物理保证的，不要绕过。`Storehand.Game` 的编译依赖游戏 Managed 目录。

---

## 2. 目录结构

```
ps-storage-task/
├─ src/          # MOD 源码（Core 纯 .NET 语言层 + Game 游戏侧实现）
├─ tests/        # 纯 .NET 单元测试（不依赖游戏）
├─ mod/          # 部署清单模板与开发用示例脚本夹具
├─ docs/         # 语言规范、设计文档、开发/测试计划、验收与探测记录
├─ tools/        # 构建部署脚本、游戏程序集检索、存档树导出、探针
├─ README.md
└─ .gitignore
```

### 主要模块

| 目录 | 负责什么 |
|---|---|
| `src/Storehand.Core` | 脚本语言层：词法/语法解析、AST、编译与诊断、事件表、字段值模型与名称匹配。只依赖 BCL，不引用 Unity 或游戏类型。 |
| `src/Storehand.Game` | 游戏侧运行时：MOD 入口与生命周期、`ModHook` 事件桥、脚本加载与运行时存储/存档快照、规则执行器、物品/容器选择与搬运、字段 provider、脚本管理器界面、开发期自检与运行时图导出。 |
| `tests` | 对 Core 语言层做脱离游戏的单元测试。 |
| `mod` | 玩家版/开发版 manifest 模板和开发构建播种的 `.pssh` 示例、自检脚本。 |
| `docs` | 当前规范与设计文档；改行为前先看这里的事实来源。 |
| `tools` | 构建与部署循环、游戏程序集反编译/IL 检索、只读导出游戏内根/容器/物品树，以及构建/运行时探针。 |

### 运行时位置（不在仓库内）

- MOD 安装目录：`<游戏>/Mods/Storehand/`
  - 运行时文件：`manifest.xml`（来自 `mod/manifest.xml` 或 `mod/manifest.dev.xml`）、`Storehand.dll`、`Storehand.Core.dll`、`config/`（场景、根别名与事件别名）
  - dev build 额外有：`scripts/`、`selftest.request[.done]`、`graphdump.request[.done]`、`graphdump.json`
- 脚本数据目录：`ModData/storehand/`
  - 运行时工作副本：`runtime/scripts/<name>.pssh`
  - 每个存档一份 zip 快照：`scriptsets/<scriptSetId>.zip`
  - 存档的 `modData` 只保存 `scriptSetId`。玩家版通过官方 `ModHelper` mod-data 文件接口读写，**不声明 `files` 能力**。
- `mod/scripts/` 只是 dev 构建的播种夹具；v1.8 后它**不是**游戏内脚本来源。

### 本地生成物（不要提交）

`bin/`、`obj/`、`test-results/`、`.tmp/`、`tools/Dump/*.exe`、`tools/Dump/*.pdb`、`tools/Dump/*.txt` 均由 `.gitignore` 忽略。
其中 `test-results/` 的自检报告包含 worldId、存档槽、物品 uid 等本机信息，只用于本机验证。
`tools/Dump/DseCecil.dll` 与 `tools/Dump/netstandard.dll` 是工具编译依赖，保留入库。

---

## 3. 文档导航

| 文档 | 内容 | 使用建议 |
|---|---|---|
| [docs/SCRIPT_SPEC.md](docs/SCRIPT_SPEC.md) | 脚本语言说明书 **v0.41** | 现行语言基线及新版沿用的契约 |
| [docs/SELECTOR_DESIGN.md](docs/SELECTOR_DESIGN.md) | 统一选择器、递归搜索与搬运顺序 | 开发版实现与验收依据，旧脚本迁移见 §12 |
| [docs/EVENT_FRAME_PROBE.md](docs/EVENT_FRAME_PROBE.md) | 原生回调与设备夜间结算顺序 | 特定版本程序集的静态分析 |
| [docs/PROVIDER_SPEC.md](docs/PROVIDER_SPEC.md) | 字段 provider 规范 v0.2：内置字段与扩展方式 | 改条件字段/provider 时读 |
| [docs/DEV_TEST_PLAN.md](docs/DEV_TEST_PLAN.md) | 测试方法、夹具、历史用例与实测记录 | 按需查阅，旧门禁和测试结果不适用于新版验收 |
| [docs/SCRIPT_MANAGER_DESIGN.md](docs/SCRIPT_MANAGER_DESIGN.md) | 脚本管理器 v1.8：UI、运行时目录、zip 快照、保存拦截 | 改菜单/脚本存储时读 |
| [docs/ACCEPTANCE.md](docs/ACCEPTANCE.md) | 统一选择器开发版验收及旧版记录 | 核对实机覆盖范围、跳过项和测试环境 |
| [docs/GAME_ENUM_MAP.md](docs/GAME_ENUM_MAP.md) | 游戏根容器、枚举、别名与场景对象对照 | 写/改根与选择器时核对 |
| [docs/CUSTOM_UI_API.md](docs/CUSTOM_UI_API.md) | 游戏 CustomUI 组件族结构参考（1.0.1.5） | 改游戏 UI 集成时读 |
| [docs/PLAN.md](docs/PLAN.md) | 早期实施计划 v0.1（2026-12-11 移入 docs） | 游戏 API 核实结论 §1/§4.1、解析器选型 §7、风险 §10 仍有参考价值；§5/§6/§9 已被取代 |
| [docs/OUTDOOR_EVENT_PROBE.md](docs/OUTDOOR_EVENT_PROBE.md) | 外出根与事件实测（v0.40 基线） | 三处库存、地图回调顺序、读档时序、事件字段差异及 v0.41 取舍记录 |
| [docs/ROOT_REGISTRY_PLAN.md](docs/ROOT_REGISTRY_PLAN.md) | 根容器注册表 / 场景可达性改造设计 | 配套 [ROOT_REGISTRY_P0_PROBE.md](docs/ROOT_REGISTRY_P0_PROBE.md)、[ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md](docs/ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md) |
| [docs/ROOT_TREE_SAVE6_D121.md](docs/ROOT_TREE_SAVE6_D121.md) | 旧版按 itemId 折叠的根/物品树概览 | **已废弃**，仅作结构参考；精确导出用 `tools/roottree` |
| [docs/SCRIPT_SESSION_PROMPT.md](docs/SCRIPT_SESSION_PROMPT.md) | 最初语言设计会话的提示词 | **已归档**，历史保留 |
| [tools/Dump/README.md](tools/Dump/README.md) / [tools/roottree/README.md](tools/roottree/README.md) | 反编译工具与 roottree 工具的独立说明 | 需要核实游戏 API 或导出实际存档树时读 |

> 选择器以 `SELECTOR_DESIGN.md` 为准，其余语言行为沿用 `SCRIPT_SPEC.md`，脚本管理与存储以 `SCRIPT_MANAGER_DESIGN.md` 为准。
> 当前验收以 `ACCEPTANCE.md` 和实机结果为准；`docs/PLAN.md` 中的旧语法、旧阶段计划不要当作现状。

---

## 4. 构建、部署与测试

### 前置条件

- Windows
- .NET SDK **3.1**（工程使用 C# 8；`netstandard2.0` / `netcoreapp3.1`）
- 已安装 Probably Stolen **1.0.1.5**
- 游戏路径默认：`D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen`
  （脚本接受 `-Game <path>` 覆盖）
- 构建需要环境变量/属性 `GameManaged` 指向
  `<游戏>\Probably Stolen_Data\Managed`；两个 MOD 工程都从游戏 Managed 目录引用 `mscorlib.dll` / `System*.dll` / `Assembly-CSharp.dll` 等。

### 本地游戏调试

本机使用 [PS Bridge Lite](<D:/Git/dsh/ps-bridge-lite/README.md>)，MCP 地址为 `http://127.0.0.1:18775/mcp`。无需启用工坊原版。先查 `get_game_status` 确认 `edition=lite`，进入存档后核对 `ready`、存档槽和 `worldId`。菜单可用 `query_ui`，模拟点击和拖动仅适用于已加载店内的 `StoreUI` 面板。

[roottree](tools/roottree/README.md) 在线导出需显式指定本地桥地址。Lite 的 `query_probes` 仅查询示例，不能动态执行探针或热重载 MOD。

### 命令

```powershell
# 手动构建/跑测试前设置
$env:GameManaged = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed"

# Core 单元测试（词法/语法/编译）
dotnet run --project tests\Storehand.Core.Tests\Storehand.Core.Tests.csproj -c Release

# 只构建、不部署
powershell -File tools\deploy.ps1 -NoDeploy

# 玩家构建并部署（manifest.xml；关掉 STOREHAND_DEV_BUILD；移除 dev 脚本与请求文件）
powershell -File tools\deploy.ps1

# 开发构建并部署（manifest.dev.xml；复制 mod/scripts；写 selftest.request；清理/写入 test-results）
powershell -File tools\deploy.ps1 -DevBuild -Suite all

# 完整开发循环：停止游戏 → 构建部署 → 通过 Steam 启动（AppId 4348910）
tools\cycle.cmd -DevBuild -Suite all
tools\cycle.cmd -DevBuild -Suite all -NoLaunch
```

说明：

- `tools\deploy.ps1` 会设置 `GameManaged` 并调用 `dotnet build src\Storehand.Game\Storehand.Game.csproj`，
  产物从 `src\Storehand.Game\bin\Release\` 复制 `Storehand.dll` 与 `Storehand.Core.dll` 到游戏 `Mods\Storehand\`。
- 直接 `dotnet build` Game 工程时，`StorehandDevBuild` 默认是 `true`；**发布玩家版必须显式传 `-p:StorehandDevBuild=false`**
  或使用 `deploy.ps1`（默认即玩家版），否则会把自检/请求/图导出代码打进产物并错配 manifest。
- 开发构建会写 `test-results/` 下的报告；`-Suite all` 等套件参数通过 `selftest.request` 传给游戏内 harness。
- 当前没有可靠的热重载流程，改代码后通常需要重启游戏；用 `cycle.cmd` 走完整循环。
- 实机写操作测试前先确认测试存档槽并做好备份，避免影响玩家存档。

---

## 5. 面向 AI / 开发者的协作约定

1. **先查事实，再改代码。** 游戏 API（类型、字段、方法、IL 调用链、hook 名）必须用 `tools/Dump` 或 `tools/IlScan`
   对当前 `Assembly-CSharp.dll` 核实，不要凭记忆编造。长期保留的结论应摘录进 `docs/`，不要提交整份 dump。
   需要重新反编译工具时见 [tools/Dump/README.md](tools/Dump/README.md)。
2. **按目标版本选择规范。** 维护现行语言读 `docs/SCRIPT_SPEC.md`，实现新版选择器先读 `docs/SELECTOR_DESIGN.md`。实现变更时同步更新语言规范与测试。
3. **保持 Core 纯净。** 不要在 `Storehand.Core` 引入 `UnityEngine`、`Assembly-CSharp` 类型或游戏侧接口实现；
   游戏依赖放 `Storehand.Game`。测试优先放进 `tests/Storehand.Core.Tests`，用纯 .NET 毫秒级验证。
4. **C# 8 / netstandard2.0 / NoStdLib。** 引用来自游戏 Mono 程序集；Game 侧注意 `Assembly-CSharp` 在全局命名空间
   定义了 `Directory` 等类型，需要 `System.IO.*` 时写全名（例如 `System.IO.File`），避免 CS0576/名称冲突。
5. **遵守游戏 MOD 加载器限制：**
   - 事件订阅走 `ModReflect`，裸 `System.Reflection` 会被 MOD 扫描器拒绝；
   - 玩家版不注册/不依赖 Quantum Console 自定义命令；需要在 F8 中触发时只能用已有 `call-static`；
   - 玩家版脚本存储使用官方 `ModHelper` mod-data 接口，不声明 `files`、不直接写任意路径、不使用 `ZipFile`；
   - Harmony 由游戏提供：事件桥不使用 Harmony 补丁；存档拦截只用 Harmony Prefix 在 `PlayerStore.SaveGame` 前提交脚本快照
     （旧 `docs/PLAN.md` 中“完全不碰 Harmony”的表述指事件来源，不是否掉这个存档拦截）。
6. **dev 代码隔离。** 自检、请求轮询、运行时图导出等开发功能必须放在
   `#if STOREHAND_DEV_BUILD` 内；玩家版 `mod/manifest.xml` 不声明任何能力。
7. **不要提交本机生成物/隐私数据。** 不要把 `test-results/`、`.tmp/`、`bin/`、`obj/`、`tools/Dump/*.exe|*.txt`
   加回版本库；不要把含 worldId/存档槽/物品 uid 的报告或存档写进仓库。
8. **文档会演进。** 改动实现后，若影响规范、设计或验收结论，同步更新对应 `docs/` 文档，而不是只改代码。
