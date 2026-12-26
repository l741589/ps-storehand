# Storehand（店伙计）

《深空当铺 / Probably Stolen》的事件驱动仓储脚本 MOD。玩家用 `.pssh` 脚本描述「在哪个游戏事件、满足什么条件时，把哪些物品从哪个容器/空间搬到哪个空间」；MOD 负责解析脚本、订阅白名单游戏事件、按统一选择器寻找物品与目标并调用游戏原生搬运逻辑。

- 模块 ID：`storehand`；版本 `0.0.1`；脚本扩展名 `.pssh`
- 最近实测环境：Probably Stolen 1.0.2.2 / Unity 2021.3.45f2 / Mono；程序集 `Storehand.Core.dll` + `Storehand.dll`
- 脚本管理器快捷键：默认 `I`，通过游戏原生按键设置改绑
- 现行脚本写法：**统一选择器**，见 [脚本语言参考](docs/SCRIPT_LANGUAGE.md)。旧版 `SCRIPT_SPEC.md` / `SELECTOR_DESIGN.md` 已原样归档到 [docs/归档](docs/归档/README.md)，不要从那里复制脚本。

本文面向开发者与 AI agent：仓库结构、构建方式、事实来源和协作边界。**做任何修改前先看 [文档整理报告](docs/DOC_CLEANUP_REPORT.md)**——报告记录整理时的源码基线。后续行为以专题文档和源码为准。

### 现有脚本升级提示

- 支持 `if … then … elseif … else … end` 和 `exists/count/sum/avg/max/min`。普通比较右侧的裸词优先绑定字段，固定文本请加引号。新增分支关键字作为物品名时也请加引号。详见[条件分支和聚合](docs/SCRIPT_LANGUAGE.md#43-条件分支和聚合)。

- 除 `put` 的暂存筛选外，物品操作数必须显式书写。将 `take from back` 改为 `take * from back`。每组路径可独立指定数量和排序，例如 `use 1 A on 1 max by age B`。

- 字段限定名统一使用 ProviderId，例如 `world:day`、`item:value`、`inventory:free` 和 `part:水`。旧的 `storehand:字段` 不再识别。自定义译名需在 [i18n 清单](mod/config/i18n/index.json) 中登记。旧版 aliases 目录可用[离线迁移工具](docs/FIELDS_AND_I18N.md#旧别名离线迁移)转换，先保留原文件。

- 裸关键字 `per` 会阻止整份脚本加载。删除它后，数量上限由全部来源共享。需要分别限额时，为每个明确来源单独写一条语句。
- 数字和布尔参与比较时按数值判断。只有两个字符串才按序数比较。升级前请检查依赖旧排序、布尔大小比较或数字模式匹配的条件。详见 [比较规则](docs/FIELDS_AND_I18N.md#5-标量比较)。
- 基因字段另有比较规则：数字仍比较原始值；`A/B/C/S`（大小写不敏感）先分档再按 `C < B < A < S` 比较；`120%` 等百分比按“物种基因基础值 × 百分比”得到数值阈值。基因上的其他字符串一律不匹配，包括 `!=`。详见[基因比较与配置](docs/GENE_COMPARISON_DESIGN.md)。
- 管理器标题显示当前快捷键。左栏顶部的清单图标（悬停显示“全部脚本加载状态”）列出上次加载结果和错误行列。“测试”只执行当前文件的测试块，可能实际移动物品。建议先在测试档验证。

## 1. 架构速览

仓库拆成两个程序集，核心原则是语言层与游戏层物理隔离：

```text
Storehand.Core.dll      纯 .NET 语言层（不引用 Unity / Assembly-CSharp / Game 类型）
  └─ 词法、解析、AST、编译诊断、事件表、字段定义/值模型、名称索引、别名配置
        ▲
Storehand.dll           游戏侧运行时（引用 Unity / Assembly-CSharp / Core）
  └─ MOD 入口与生命周期、EventBridge、脚本加载/存储/存档快照、规则执行器、
     路径查询与选择器、字段 provider、本地化绑定、脚本管理器 UI、选择器生成、
     开发期自检与运行时图导出
        ▲
UnityEngine / Assembly-CSharp（游戏程序集）
```

**硬约束**：`Storehand.Core` 不得引用 Unity、`Assembly-CSharp` 或 `Storehand.Game` 的类型；由工程引用和代码边界保证，不要绕过。`Storehand.Game` 编译依赖游戏 Managed 目录。

运行链路：

1. 脚本管理器把 `.pssh` 写到 `ModData/storehand/runtime/scripts/`；编辑自动落盘，界面没有“保存”按钮，只有游戏存档才把运行时脚本集合快照进 `scriptsets/<scriptSetId>.zip`。
2. 游戏每次 `PlayerStore.SaveGame` 前由 Harmony Prefix 提交新脚本快照；载入存档时按 `modData.scriptSetId` 用快照覆盖运行时。
3. `ScriptBinder` 绑定译名和别名，Core 校验脚本。游戏侧的 `BlockExecutor.Compiler` 用本次加载的字段注册表把合法块编译成委托。`ScriptRuntime` 仅发布整份文件都编译成功的块，并按钩子建立索引。
4. `EventBridge` 订阅 13 个 `ModHook` 成员：10 个白名单钩子派发给脚本（映射为 5 个语义事件 + `test`），另 3 个内部钩子只用于脚本存储生命周期。
5. `ScriptRuntime` 在事件回调内同步执行匹配块。每次调用都创建独立的 `Selector`、`Mover` 和 `BlockExecutor`。同一份[编译结果](docs/DELEGATE_COMPILER_DESIGN.md#3-编译产物与生命周期)可以重复使用，每次查询都读取当前库存。

详见 [SCRIPT_LANGUAGE.md](docs/SCRIPT_LANGUAGE.md)、[FIELDS_AND_I18N.md](docs/FIELDS_AND_I18N.md)、[GAME_FACTS.md](docs/GAME_FACTS.md)、[SCRIPT_MANAGER.md](docs/SCRIPT_MANAGER.md)。

## 2. 目录结构

```text
ps-storage-task/
├─ src/Storehand.Core/   纯 .NET 语言层
├─ src/Storehand.Game/   游戏侧运行时、选择器、provider、菜单、图导出
├─ tests/Storehand.Core.Tests/  脱离游戏的 Core 单测
├─ tests/Storehand.Game.Tests/  开发版游戏内自检、测试夹具、对拍与生命周期测试
├─ mod/                  发布/开发 manifest 模板、config（场景、根/事件别名、i18n）、dev 示例夹具
├─ docs/                 现行文档；docs/归档/ 为原样保存的历史资料
├─ tools/                构建/部署/循环、反编译与 IL 扫描、roottree、译名探测脚本
├─ README.md
└─ MEMO.md               个人备忘，整理时未改动
```

| 目录 | 负责什么 |
|---|---|
| `src/Storehand.Core` | `Lang/` 解析/编译/事件表/别名、`Fields/` 字段定义与值模型、`Select/` 名称规格。只依赖 BCL，不引用 Unity/游戏类型。 |
| `src/Storehand.Game` | `StorehandMod`/`StorehandDriver` 生命周期、`Events/` 事件桥、`Scripts/` 运行时/存储/本地化绑定、`Exec/` 条件与块执行、`Select/` 根表与选择/Mover、`Providers/` 内置字段、`Menu/` 原生 CustomUI 脚本管理器与插入物品、`GraphDump` 等 dev 功能。 |
| `tests` | Core 和 Catalog 单测可独立运行。游戏内测试随开发版编译，包含旧执行器对拍和委托生命周期检查，见[测试记录](docs/TESTING.md)。 |
| `mod` | `manifest.xml`（玩家版，空能力）与 `manifest.dev.xml`（`files` 能力，自检/图导出）；`config/scenes.json`、`config/i18n/index.json` 与清单所列资源；`scripts/*.pssh` 仅是 dev 夹具。 |
| `docs` | 见下一节。改行为前先查现行事实来源；归档只读。 |
| `tools` | `deploy.ps1`/`cycle.ps1` 构建部署与启停；`Dump`/`IlScan` 游戏程序集核实；`roottree` 逐实例导出；`ProbeFieldNames.ps1` 译名探测。 |

### 运行时位置（不在仓库内）

- 游戏根默认 `D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen`（构建脚本可 `-Game` 覆盖）。
- MOD 安装目录 `<游戏>/Mods/Storehand/`：`manifest.xml`、`Storehand.dll`、`Storehand.Core.dll`、`config/`；dev build 另有 `scripts/`、`selftest.request[.done]`、`graphdump.request[.done]`、`graphdump.json` 等。
- 数据目录 `ModData/storehand/`：`runtime/scripts/<name>.pssh` 工作副本；`scriptsets/<scriptSetId>.zip` 每存档快照；`ui/window.native.json` 窗口位置；旧 `slots/<slot>/scripts/` 只供当前主档一次性迁移。
- 玩家版不声明 `files` 能力，脚本数据经官方 `ModHelper` ModData 接口读写，不直接写任意文件、不使用 `ZipFile`。`mod/scripts/` 只在 dev 构建播种缺失夹具，不是玩家脚本来源。

### 本地生成物（不要提交）

`bin/`、`obj/`、`test-results/`、`.tmp/`、`tools/Dump/*.exe`、`*.pdb` 及部分反编译/导出临时文件由 `.gitignore` 忽略。`test-results/` 自检报告含 worldId、存档槽、物品 UID 等本机信息，只用于本机验证。`tools/Dump/DseCecil.dll`、`tools/Dump/netstandard.dll` 是工具编译依赖，保留入库。真实存档、MOD 安装物、样本导出不写入仓库。

## 3. 文档导航（现行，按需要读）

| 文档 | 内容 | 什么时候读 |
|---|---|---|
| [docs/SCRIPT_LANGUAGE.md](docs/SCRIPT_LANGUAGE.md) | 统一选择器版语言参考：词法/标头、根与路径、选择器、全部语句文法、条件/字段写法、事件、排序/限量/落位、迁移 | 写/改脚本、解析器、编译器、执行器、选择器行为 |
| [Catalog 设计](docs/I18N_DESIGN.md) · [迁移前盘点](docs/I18N_INVENTORY.md) · [验收记录](docs/TESTING.md) | 资源目录、绑定顺序、旧版 60 个输入的归属及尚未验证的场景 | 修改加载器、迁移或复测 |
| [docs/FIELDS_AND_I18N.md](docs/FIELDS_AND_I18N.md) | 4 个内置 provider、成分字段及其他字段/类型/可排序性、值目录、脚本语言绑定、翻译资源、已实现与未实现边界 | 改字段、条件、排序、本地化、菜单插入物品 |
| [docs/GAME_FACTS.md](docs/GAME_FACTS.md) | 游戏基线/哈希、场景匹配与可达根、根↔`EmporiumEntry` 成员、垃圾桶家具、13 钩子/事件边界、同步派发与过夜设备顺序、ModHelper 配置边界、复测方法 | 涉及游戏内容、根/场景、事件时序、游戏 API 时先核对 |
| [docs/MOUSE_GENETICS_AND_BREEDING.md](docs/MOUSE_GENETICS_AND_BREEDING.md) | Probably Stolen 1.0.2.2 原生老鼠七基因、突变/繁殖、环境修正与实现偏差；原版染色与 Item Details 1.0.1 的 S/A/B/C 分档及理论分位来源 | 查老鼠遗传机制、配种规则、基因等级，或区分原版颜色与第三方评级 |
| [基因比较与配置](docs/GENE_COMPARISON_DESIGN.md) | 基因数字、等级字符串和基础值百分比的比较语义，`gene_number` provider、游戏数据读取与 `animal.json` 配置 | 写基因筛选脚本，或修改基因比较实现与配置时 |
| [docs/SCRIPT_MANAGER.md](docs/SCRIPT_MANAGER.md) | 脚本管理器实际按钮/焦点/插入物品/禁用、运行时目录+zip 快照+清理、保存提交（`SavePatchApplied` 的 Harmony Prefix） | 改菜单 UI、脚本存储、存档生命周期 |
| [docs/TESTING.md](docs/TESTING.md) | 构建/测试命令、自检夹具、2026-12-20 实测（Core 73/73，游戏 all 120/120）、覆盖边界与恢复流程 | 改代码后复测、判断旧通过数是否可信 |
| [docs/CUSTOM_UI_API.md](docs/CUSTOM_UI_API.md) | Probably Stolen 1.0.1.5 CustomUI 组件族结构与 IL 行为参考（正文保留，开头已注明局限性） | 需要游戏原生 UI API 结构时 |
| [docs/DOC_CLEANUP_REPORT.md](docs/DOC_CLEANUP_REPORT.md) | 2026-12-20 文档整理：操作清单、哈希校验、旧文档与源码不一致项、第二轮决策/可行性评估与未决说明 | 想了解为何归档/重写、哪些旧说法已失效、哪些决定已关闭 |
| [docs/TODO.md](docs/TODO.md) | 待补的验收场景与 ROADMAP | 接手后续工作时先看；不要把 TODO/提案当已实现 |
| [脚本委托编译设计](docs/DELEGATE_COMPILER_DESIGN.md) | 从已绑定 AST 迁移到委托执行的设计、边界与验收 | 已实现，差分测试仅开发版启用 |
| [聚合表达式与 if 设计](docs/AGGREGATE_AND_IF_DESIGN.md) | 聚合器注册、字段投影、集合枚举与分支文法 | 编写聚合查询或扩展聚合器 |
| [docs/归档/README.md](docs/归档/README.md) | 19 篇旧文档 + 3 张截图的只读索引与去向 | 仅追溯历史；不要当现状 |

工具独立说明：[tools/Dump/README.md](tools/Dump/README.md)（反编译/IL 检索）、[tools/roottree/README.md](tools/roottree/README.md)（逐实例根树导出，在线需显式桥 URL）。工具参数以其 README 和脚本 `--help` 为准。

## 4. 构建、部署与测试

### 前置条件

- Windows；.NET SDK 3.1 或更高（本次用 **11.0.101** 构建成功；`netcoreapp3.1` 测试目标有 EOL 警告但可运行，机器也有 3.1/6/11 运行时）。
- 已安装 Probably Stolen（本轮实测 **1.0.2.2**），`GameManaged` 指向 `<游戏>\Probably Stolen_Data\Managed`；`Directory.Build.props` 提供默认本机路径，显式环境变量/`-p:GameManaged=` 优先。
- 工程使用 C# 8、`netstandard2.0`、`NoStdLib`，运行时引用来自游戏 Mono 程序集。

### 常用命令（Core 测试、玩家/dev 只构建、dev 完整循环已于 2026-12-20 实测；直接部署玩家版前请按需自行确认游戏目录）

```powershell
# Core 单元测试（不启动游戏，当前 101 项）
dotnet build tests\Storehand.Core.Tests\Storehand.Core.Tests.csproj -c Release
dotnet tests\Storehand.Core.Tests\bin\Release\netcoreapp3.1\Storehand.Core.Tests.dll
dotnet build tests\Storehand.Catalog.Tests -c Release
dotnet tests\Storehand.Catalog.Tests\bin\Release\netcoreapp3.1\Storehand.Catalog.Tests.dll

# 离线表达式和执行器测试（需要本机 GameManaged）
dotnet build tests\Storehand.Expression.Tests -c Release
dotnet tests\Storehand.Expression.Tests\bin\Release\netcoreapp3.1\Storehand.Expression.Tests.dll

# 只构建、不部署：默认玩家版 / 开发版
powershell -File tools\deploy.ps1 -NoDeploy
powershell -File tools\deploy.ps1 -NoDeploy -DevBuild

# 玩家版构建并部署（manifest.xml，StorehandDevBuild=false，清理 dev 脚本/请求文件）
powershell -File tools\deploy.ps1

# 开发版构建并部署（manifest.dev.xml，复制 mod/scripts，写自检请求与报告目录）
powershell -File tools\deploy.ps1 -DevBuild -Suite all

# 完整开发循环：停游戏 → 构建部署 → 通过 Steam 启动（AppId 4348910）
powershell -File tools\cycle.ps1 -DevBuild -Suite all
powershell -File tools\cycle.ps1 -DevBuild -Suite all -NoLaunch

# 本地化、字段提供器和选择器回归（先按 TESTING.md 备份测试档）
powershell -File tools\cycle.ps1 -DevBuild -Suite i18n
```

注意：

- `tools\deploy.ps1` 会构建 Game 工程（连带 Core），把 `src\Storehand.Game\bin\Release` 的 `Storehand.dll`、`Storehand.Core.dll` 复制到游戏 `Mods\Storehand\`，同步 `mod\config` 与对应 manifest。**直接 `dotnet build` Game 工程默认 `StorehandDevBuild=true`**；发布必须用 `deploy.ps1` 默认玩家版或显式 `-p:StorehandDevBuild=false`。
- dev 自检写 `test-results/run-<时间>.json`/`latest.json`。可先写 `test-results/load-slot.once`（单个槽号）让 dev 驱动启动后自动加载测试档；写入套件改库存/脚本/窗口位置，**先用独立测试档并备份**，完成后恢复。详细步骤、套件覆盖与本次结果见 [TESTING.md](docs/TESTING.md)。
- 没有可靠的 MOD 热重载；改代码通常需重新构建、重启游戏。Core 测试可毫秒级迭代。
- 实机行为以当前游戏安装与源码为准；旧验收计数（49/56/64 等）只是历史快照，不是当前门禁。

### 本地游戏探测（PS Bridge Lite）

本机使用 [PS Bridge Lite](<D:/Git/dsh/ps-bridge-lite/README.md>)，MCP `http://127.0.0.1:18775/mcp`，无需启用工坊原版。先 `get_game_status` 确认 `edition=lite`、`ready`、存档槽和 `worldId`；多实例时查 `/bridge/status` 与 `%LOCALAPPDATA%\PSBridgeLite\.runtime\instances\`，核对 `instanceId/releaseId/bridgeStartedAtUtc`，不要盲用旧文件。菜单可 `query_ui`，原生 `operate_ui` 仅已载入店内的 `StoreUI`。Lite 的 `query_probes` 只查询示例，不能动态执行探针或热重载 MOD。`roottree` 在线导出需显式 `--url http://127.0.0.1:18775/mcp`。本次探测/自检结束后已恢复原存档与安装物并重启游戏到菜单。

## 5. 面向开发者 / AI 的协作约定

1. **先查事实再改。** 当前实现以 `src/`、`mod/config/`、tests 为准；游戏 API、字段、钩子、容器结构以当前 `Assembly-CSharp.dll`（本次哈希见 [GAME_FACTS.md](docs/GAME_FACTS.md)）和实机探测为准。旧文档与源码冲突时用一致的那一版；只有设计稿/旧说明没有代码或探测支持时，写进整理报告/新文档的“未实现/缺口”，不要当现状实现。长期结论摘录到 `docs/` 现行文档，不提交整份 dump、保存样本或隐私报告。
2. **现行文档只从导航进入。** `docs/归档/` 冻结只读：只允许阅读和原样移动，不修改旧正文，不把旧示例/旧计数抄回现行文档。新增结论先更新 `SCRIPT_LANGUAGE`/`FIELDS_AND_I18N`/`GAME_FACTS`/`SCRIPT_MANAGER`/`TESTING` 中对应的一篇；整理报告记录已纠正问题，不再是操作日志追加处。
3. **保持 Core 纯净。** 不在 `Storehand.Core` 引入 UnityEngine、Assembly-CSharp 类型或 Game 接口实现；游戏依赖放 `Storehand.Game`；纯语言逻辑优先加 `tests/Storehand.Core.Tests`。C# 8/netstandard2.0/NoStdLib；`Assembly-CSharp` 全局命名空间有 `Directory`/`File` 等类型，Game 侧写 `System.IO.File` 等全名避免 CS0576。
4. **遵守 MOD 加载器限制。** 事件订阅/成员访问走 `ModReflect`，裸 `System.Reflection` 会被扫描器拒绝；玩家版不注册 F8/Quantum Console 自定义命令、不依赖 `dynamiccode`；脚本存储走官方 `ModHelper` ModData API，不声明 `files`、不直接写任意路径、不用 `ZipFile`；Harmony 由游戏提供，仅 `PlayerStore.SaveGame` Prefix 提交脚本快照，事件桥不用 Harmony 补丁。
5. **dev 代码隔离。** 自检、请求轮询、运行时图导出等只在 `#if STOREHAND_DEV_BUILD`；玩家 `mod/manifest.xml` 保持空能力，dev `manifest.dev.xml` 才 `files`。发布前同时核对产物与 manifest 配套。
6. **改行为同步改现行文档和测试。** 待决策/待办见 [TODO.md](docs/TODO.md)；若采纳严格操作数提案等，以新源码+实测重新定稿，不默默沿用旧行为或旧设计文字。保存提交已确认走 `SavePatchApplied` 的当前实现，不再按旧稿恢复回退分支。不要把本机生成物/存档/worldId/UID 报告提交版本库。
7. **默认允许** 除非用户明文禁止，默认允许自行启停游戏、修改存档、部署 MOD，测试前备份，结束后恢复存档，保留新mod安装。
8. **默认禁止** 除非用户明文允许，默认禁止使用compute use, browser skill等工具直接操作电脑和浏览器，需要调试时应该使用 tools 目录的脚本和 PS Bridge Lite
8. **不用考虑向前兼容** 当前尚未发布，默认不用考虑向前兼容。当会话提到已发布时，提醒用户修改这段内容。
