# 文档整理报告（2026-12-20）

> **历史快照**　本报告保留整理时的判断和测试计数。2026-12-20 17:18 回归版本已禁用 `per`，统一标量比较，并修复脚本测试过滤和管理器交互。现行规则见 [脚本语言](SCRIPT_LANGUAGE.md)、[字段与本地化](FIELDS_AND_I18N.md)、[管理器](SCRIPT_MANAGER.md) 和 [测试记录](TESTING.md)。

> 范围：仓库 `D:\Git\dsh\ps-storage-task` 的 `docs/` 与根部 `README.md`；基线提交 `bf75178`（`feature support`，2026-12-20 00:21 +08:00）。
> 首轮整理时工作区干净。**没有修改 `MEMO.md`，没有修改任何源代码、配置、manifest 或测试文件。** 第二轮按用户明确要求：仅在 `CUSTOM_UI_API.md` 标题后新增局限前言（正文保持原样）、修订 `tools/Dump/README.md` 的旧文档指引，并更新报告/现行文档与新增 `docs/TODO.md`；仍无源码改动。
> 旧文档只做了读取与 `git mv` 原样移动；现行新文档均是新文件；归档正文未被改写。

## 1. 结论摘要

- `docs/` 原有 20 篇 Markdown 与 3 张配图。**19 篇旧文档全部原样移入 `docs/归档/`**，3 张配图移入 `docs/归档/assets/`；仅 `CUSTOM_UI_API.md` 作为仍适用于游戏 1.0.1.5 的独立 API 参考留在现行目录：首轮未改，第二轮只在开头加局限性前言，正文未改。
- 从旧文档中只提取经源码/实机核对仍有效的信息，合并产物 **6 篇**：[SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)、[FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)、[GAME_FACTS.md](GAME_FACTS.md)、[SCRIPT_MANAGER.md](SCRIPT_MANAGER.md)、[TESTING.md](TESTING.md) 与本报告；另加了只读索引 [归档/README.md](归档/README.md)、待办清单 [TODO.md](TODO.md) 并重写根 [README.md](../README.md) 导航。
- 根 README 已去掉指向旧阶段计划/旧验收的导航，更新为现行文档地图、已实测的构建/测试命令与协作规则。
- 核对发现旧文档不只是“旧”，还有不少**与当前源码直接矛盾、甚至被写成已实现但其实未实现**的内容。已按“源码 + 与源码一致的游戏探测”定稿现行文档；无法用一致版本支持或属于设计/实现冲突的逐项列在 §3，未偷偷沿用。
- 实测验证：当前源码重建 Core 单测 **66/66**；当前源码重建 dev 版在测试槽 6 跑游戏自检 `all` **100 通过 / 0 失败 / 0 跳过**（报告 `test-results/run-2026-12-20_10-25-06.json`）。测试后被改的存档、MOD 安装物与 ModData 已从备份恢复。
- 完整性：19 篇归档文档 + 3 张归档配图的 SHA-256 与移动前逐一相同（22/22）；`CUSTOM_UI_API.md` 除新增前言外正文与原件一致（剥离前言后哈希复核）。`MEMO.md` 首轮整理前后均为原始 0 字节（`e3b0c442…b855`）；第二轮复核时发现它在两轮之间被本 agent 之外的操作修改为 664 字节（mtime 2026-12-20 10:56:03），**不是本次文档操作所为，本 agent 没有修改、覆盖或回滚该文件**，也未把其内容纳入本次文档。

## 2. 做了哪些操作

### 2.1 基线、备份与指纹

1. 读取 `docs/*.md`、`README.md`、相关源码/配置/测试与 git 历史；建立原文件 SHA-256 清单（`.tmp/doc-audit/original-sha256.txt`，本地产物不入库）和行数基线。
2. 用 MCP 探测前先备份将受影响的游戏存档 `save_4/6/7.es3`、`saves_index.es3`、`SaveFile.es3`、`ModData/storehand`、已安装 `Mods/Storehand`、既有 `test-results/` 到 `.tmp/doc-audit/backup/`（仅本地忽略目录，约 151 MB，未提交）。原 `test-results/` 是历史本地报告，保留不动；新报告另写文件。
3. 首轮没有改 `MEMO.md`。它整理前就是空文件（0 字节），首轮前后哈希均为 `e3b0c442…b855`，不是被清空的。第二轮手动/外部编辑使它变为 664 字节；本 agent 只读取校验、未写入或恢复它，遵循“不要动 MEMO.md”。

### 2.2 旧文档去向（全部原样移动）

下表“原行数 / 哈希前 16 位”来自移动前原件；归档路径链接是现位置。完整哈希由 `sha256sum` 对比确认一致。

| 原文件 → 现位置 | 原行数 | SHA-256 前 16 位 | 判定与去向 |
|---|---:|---|---|
| [归档/ACCEPTANCE.md](归档/ACCEPTANCE.md) | 103 | `bd0d870f3503cbcf` | 分日期验收快照（12-18、v0.40、v0.39）混写，计数已被后续源码超过；有效验证方法/边界并入 [TESTING.md](TESTING.md)。 |
| [归档/DEV_TEST_PLAN.md](归档/DEV_TEST_PLAN.md) | 1428 | `de9373469889b799` | 自述“测试参考与历史记录”，含大量 v0.30–v0.40 草案/旧门禁/通过数；现行测试入口与结果改写为 [TESTING.md](TESTING.md)。 |
| [归档/EVENT_FRAME_PROBE.md](归档/EVENT_FRAME_PROBE.md) | 62 | `b8b3802ee86e3e8f` | 对同哈希程序集的静态 IL 证据仍有效；结论提炼进 [GAME_FACTS.md](GAME_FACTS.md) §5，原文作证据归档。 |
| [归档/FIELD_I18N_AUDIT.md](归档/FIELD_I18N_AUDIT.md) | 110 | `bfcce2acb577ef17` | 探测证据有效，但“建议/待扩展”多已落地或口径变了；实际资源与范围写入 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。 |
| [归档/FIELD_I18N_TABLES.md](归档/FIELD_I18N_TABLES.md) | 162 | `06bcccaeacf0a856` | `ProbeFieldNames.ps1` 生成的全量游戏译名证据，不是 Storehand 实际加载的字典；保留原表，现行映射说明在字段文档。 |
| [归档/GAME_ENUM_MAP.md](归档/GAME_ENUM_MAP.md) | 239 | `f4227385eb11f2eb` | 多轮更正叠加，背包聚合/afterhours 根/时机词/别名等多处已过期；有效根-成员关系和游戏事实并入 [GAME_FACTS.md](GAME_FACTS.md)。 |
| [归档/OUTDOOR_EVENT_PROBE.md](归档/OUTDOOR_EVENT_PROBE.md) | 90 | `634b3279be491897` | v0.40 实测基线（旧钩子数/字段未实现等），末尾另有 v0.41 决议；有效事件边界并入 [GAME_FACTS.md](GAME_FACTS.md) 与语言参考。 |
| [归档/PLAN.md](归档/PLAN.md) | 506 | `1611c90fd9484639` | v0.1 早期实施计划，自述 §5–6/§9/附录 B 已失效；少量 API/解析器选型线索仅供历史，归档不再作导航主项。 |
| [归档/PROVIDER_I18N.md](归档/PROVIDER_I18N.md) | 173 | `0e94cb143635f680` | 设计草案已大部分落地但 API 片段/计数/未来态过期；实际接口、目录、绑定与资源并入 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。 |
| [归档/PROVIDER_SPEC.md](归档/PROVIDER_SPEC.md) | 229 | `8e089b671d44f433` | 自述草案；JSON provider/`Storehand.Api` 未实现，模型细节多处被最终实现取代。保留草案历史，现行真实 provider 说明在字段文档。 |
| [归档/ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md](归档/ROOT_REGISTRY_IMPLEMENTATION_PROMPT.md) | 194 | `43cf33995bb07de1` | 一次性“新会话实现”提示，所提改造已由后续提交完成；归档。 |
| [归档/ROOT_REGISTRY_P0_PROBE.md](归档/ROOT_REGISTRY_P0_PROBE.md) | 436 | `da8c69f41e73e40b` | 2026-12-13 点时刻静态/部分实机探测；垃圾桶、场景、ModHelper 等仍有效事实并入 [GAME_FACTS.md](GAME_FACTS.md)，旧实现建议不照搬。 |
| [归档/ROOT_REGISTRY_PLAN.md](归档/ROOT_REGISTRY_PLAN.md) | 272 | `c7d251316e922772` | 目标 v0.40 的已实现首版设计，根名/虚拟根/背包后续被统一选择器与场景配置取代；归档。 |
| [归档/ROOT_TREE_SAVE6_D121.md](归档/ROOT_TREE_SAVE6_D121.md) | 889 | `5aef0896d94f4cf9` | 自述已废弃的按 itemId 折叠概览/旧存档样本；现代精确导出用 `tools/roottree`，不复制样本数据，归档。 |
| [归档/SCRIPT_LOCALIZATION.md](归档/SCRIPT_LOCALIZATION.md) | 145 | `b55b3feb3c32a3d5` | 改造前记录 + 已实现但用建议语气写的方案；现行行为并入 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。 |
| [归档/SCRIPT_MANAGER_DESIGN.md](归档/SCRIPT_MANAGER_DESIGN.md) | 1115 | `6e6320fa885552a5` | v1.8 存储主体有效，UI/诊断/测试/回退等多处与代码不符且内含旧六时机表；按源码重写为 [SCRIPT_MANAGER.md](SCRIPT_MANAGER.md)。 |
| [归档/SCRIPT_SESSION_PROMPT.md](归档/SCRIPT_SESSION_PROMPT.md) | 84 | `d99b405fe4676798` | 自述 2026-12-11 已归档的一次性语言设计提示（还引用 v0.30），纯历史。 |
| [归档/SCRIPT_SPEC.md](归档/SCRIPT_SPEC.md) | 1416 | `d8dda6bf46b7e987` | v0.41 语言说明书与迁移史，许多章节自带“已过期”并与新选择器章节交错；仅有效的现行规则提炼、纠错后写入 [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)。 |
| [归档/SELECTOR_DESIGN.md](归档/SELECTOR_DESIGN.md) | 510 | `80daed8c1a66afa4` | 统一选择器设计主体是现行语义来源，但部分是工程草案/验收目标，且有未按最终源码兑现的承诺；与语言规则合并核对为 [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)。 |

配图：[归档/assets/root-regions.png](归档/assets/root-regions.png)、[归档/assets/afterhours-regions.png](归档/assets/afterhours-regions.png)、[归档/assets/scavenge-regions.png](归档/assets/scavenge-regions.png) 随旧根容器文档移动，哈希分别保持 `3bb58a255d03599e…`、`83a3be2f6926db224514…`、`bd86c095f834d897…` 原值（完整哈希在本地基线清单）。归档说明见 [归档/README.md](归档/README.md)。

### 2.3 新产出的现行文档与合并关系

| 新/现行文档 | 提炼合并来源 | 只保留/新增了什么 |
|---|---|---|
| [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md) | `SCRIPT_SPEC.md` 的现行词法/事件/字段语义 + `SELECTOR_DESIGN.md` 统一路径/范围/排序/语句/迁移 + 最终源码核对 | 合并为一份统一选择器版参考；删除分散的“已过期”旧例/变更史/工程草案；纠正集合条件、按文件丢弃编译错误、`per`、`:cell`、产物边界等；以源码实际行为为准并标注未兑现处。 |
| [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md) | `PROVIDER_SPEC.md` 仍有效的 provider 模型 + `PROVIDER_I18N.md`、`SCRIPT_LOCALIZATION.md` 现行绑定/资源 + `FIELD_I18N_AUDIT.md`、`FIELD_I18N_TABLES.md` 的证据结论 | 实际 5 个 V2 provider、26 字段表、类型/可排序/翻译标记、19 内置译名+`event.location`=20 标签、实际目录/映射数量、绑定优先级/冲突/排序、未实现扩展与证据边界。原始大表不入正文。 |
| [GAME_FACTS.md](GAME_FACTS.md) | `GAME_ENUM_MAP.md` 有效根映射 + `ROOT_REGISTRY_P0_PROBE.md` 有效游戏事实 + `OUTDOOR_EVENT_PROBE.md` 有效实测 + `EVENT_FRAME_PROBE.md` 静态 IL + 当前 `scenes.json`/`RootRegistry`/`EventBridge` | 一份按当前源码校正的场景-根-成员表、虚拟根/背包/隐藏槽实际行为、垃圾桶家具真相、13 钩子与边界、同步派发/过夜顺序、ModHelper 配置限制、复测方法；删除旧 afterhours 根、旧时机枚举、错误背包聚合等。 |
| [SCRIPT_MANAGER.md](SCRIPT_MANAGER.md) | `SCRIPT_MANAGER_DESIGN.md` 仍成立的 v1.8 存储契约 + 当前 Menu/ScriptStore/SaveGamePatch 源码 | 现行菜单按钮与真实交互（含插入物品、禁用/启用、Esc/焦点现状）、运行时+zip 命名/meta/载入/提交/清理、dev 播种、回退无效等差异。 |
| [TESTING.md](TESTING.md) | `DEV_TEST_PLAN.md` 有参考价值的测试层次/流程 + `ACCEPTANCE.md` 的验收边界（作为历史）+ 本次实测 | 当前构建/测试命令、备份→dev 部署→自动读档→自检→恢复流程、Core 66/66 与游戏 100/100 明细、不能证明的范围与历史计数失效说明。 |
| [DOC_CLEANUP_REPORT.md](DOC_CLEANUP_REPORT.md) | 本次操作与核对 | 操作/哈希/游戏探测过程、全部冲突与未决问题。 |
| [TODO.md](TODO.md) | 第二轮用户反馈 | 只放尚未关闭的待决策、待批准提案、TODO 与计划中需求；已关闭决定留在本报告。 |
| [归档/README.md](归档/README.md) | 本次操作 | 归档只读声明、分组索引、失效链接说明。 |
| [../README.md](../README.md)（重写） | 原 README 的架构/构建/协作有效部分 + 新导航 | 现行入口、模块与运行时位置、已验证命令、Lite 探测、事实优先与 Core 纯净/加载器边界/dev 隔离/隐私规则。 |

没有把任何旧文件改名成新规范来伪装“未移动”：旧文件保留原名在 `docs/归档/`，新文档使用新文件名。`CUSTOM_UI_API.md` 保留原路径和原字节；它不是过期规范，而是游戏原生 API 参考，见 §4。

### 2.4 源码、游戏与测试环境核对操作

1. **探测当前实例**：`GET http://127.0.0.1:18775/bridge/status` 返回 Lite 0.6.0、release `0.6.0-lite.2`、instanceId `03d53cddad704740b485349ca7cc1fc1`、`bridgeStartedAtUtc=2026-12-20T02:03:33.2657536Z`、磁盘与加载 release 匹配。`%LOCALAPPDATA%\PSBridgeLite\.runtime\instances\` 有 15 个历史实例文件，未按“最新文件”盲选。`get_game_status` 初始在 `EmporiumMenu`、`ready=false`；`get_development_environment` 确认 1.0.1.5 / Unity 2021.3.45f2 / Managed 路径。
2. **发现已安装 MOD 与 HEAD 源码不一致**：初始游戏加载的是 12-19 晚留下的 dev 安装物。把 HEAD 分别重建为玩家/dev 变体（`tools/deploy.ps1 -NoDeploy [-DevBuild]`），dev 新产物 `Storehand.dll=5b4c1c65…`、`Storehand.Core.dll=11c240f3…`；原安装 `5b2cd26d…`、`87796ecf…` 不同，源码 mtime 也晚于原安装构建。因此**最初实例不能作为 HEAD 行为的可靠证人**；没有直接拿旧安装的输出写结论。
3. **用 HEAD 重建并实机验证**：写 `test-results/load-slot.once=6`，运行 `tools/cycle.ps1 -DevBuild -Suite all`（停原游戏、重建部署 dev、Steam 启动、驱动自动读槽 6 跑全部套件）。新报告 `run-2026-12-20_10-25-06.json`：100/0/0，14 个套件全部通过；`Player.log` 看到 Core/清单加载、快捷键 `I`、13/13 钩子（脚本 10 + 内部 3）、`selftest loading save_6.es3`、`world ready; hooks=13 blocks=7`。随后只读 `get_game_status` 得 `ready=true, scene=InventoryScene, saveSlot=6, day=121, IN_STORE`；`query_items(root=inv)` 可见 `machine_bay_ext` UID 2865/7850 与中文名“机器区（扩建）”；`query_localization(Item, item_machine_bay_ext_name)` 返回同中文名，`item_raw_meat_name` 返回“生肉（标准）”。
4. **Core 测试从当前源码重建**：`dotnet build tests\Storehand.Core.Tests\... -c Release` 成功（netcoreapp3.1 EOL 警告 3 个、0 错误），运行输出 `用例总数: 66，通过: 66，失败: 0`。
5. **恢复环境**：停测试进程，把备份的存档/索引/ModData/已安装 MOD 全部恢复，校验 `save_6.es3` 与安装 `Storehand.dll` 哈希与备份一致，重新启动游戏到菜单。仅保留本次新报告在本地 `test-results/`（忽略，不入库）供复查。

## 3. 遇到的问题与冲突（按源码/探测定稿）

以下旧文本均可在 `docs/归档/` 对应文件查到；为便于后续修复，列的是实质冲突，不是措辞/排版差异。“处理”均为写入新文档的实际口径；本任务不改代码。

### 3.1 语言与执行：旧规范写了但代码没做到，或最终行为不同

| 主题 | 旧文档说法（归档位置） | 源码/探测事实 | 处理 |
|---|---|---|---|
| `category` 字段 | `SCRIPT_SPEC` §8.2 列 Item 字段；`SELECTOR_DESIGN` §6.4 示例用 `category in ("食品","饮料")` | `BuiltinProviders.ItemFieldProvider` 无 `category`，示例条件会被 `ScriptBinder` 报未知字段。分类是游戏 `type` 集合；应写 `type has …` | 两篇旧文归档；新字段/语言文档明确无此字段，示例不用。**用户确认：`category` 属于已移除能力，不再计划恢复。** |
| 液体成分字段与 Liquid 作用域 | `SCRIPT_SPEC` §8.2 写 `WATER`/`HEAVY_METAL` 等成分名可筛；`PROVIDER_SPEC` 列 Liquid 动态成分 | `LiquidFieldProvider` 只声明 `liquid`/`capacity`；`ItemLiquid` 也只转发这两项；`CondEvaluator.TryRead` 不构造 Liquid 作用域，脚本无法查询单个成分。F08 只实测总量/容量 | 新文档明确当前只有 `liquid`/`capacity`，不列“可用字段”。**用户确认：按成分名的查询属于计划中但尚未实现的需求**，记入 TODO/ROADMAP，不作为当前功能。 |
| 水龙头/排水口细节 | `SCRIPT_SPEC` §7.4 描述按解锁/水质等级补水、成分迁移细节，像完整移植游戏算法 | `LiquidOps.FillFromFaucet` 只查 `RUSTWATER_TAP`/`GUTTERFLOW_TAP` 解锁，按容量空余 `AddLiquid`，失败回退写普通 `CURRENT_PART_WATER`；未见旧文所述等级水质/`WaterHelper.AddWater`。`Drain` 用 `RemoveVolume+ZeroParts` 而非 `EmptyContainer` | 新语言文档只保留经核实的通用“倒液/端点限制/按比例迁移”描述；精确简化语义列为实现差异，不照抄旧算法承诺。 |
| 同容器倾倒 | `SCRIPT_SPEC` §7.4/编译模型声称同一容器是加载错误 | `Compiler.SamePourOperand` 只识别部分完全相同字面地址；`pour 瓶 into 瓶` 等可编译，`BlockExecutor` 运行时 `source != target` 才跳过 | 新文档不承诺“必报加载错”；报告列编译器校验仅语法级、执行跳过为现状。 |
| 双操作数空侧 | `SELECTOR_DESIGN` §6.2 称两侧都必须可识别，不能空文本触发 | 编译器只查引用对象非空；`pour into B`、`use on B`、`use A on` 可解析/编译，缺侧成隐式通配引用 | 新语言文档明确这是实现边界，示例/建议始终显式写两侧。**用户提出严格操作数提案**；可行性见 §5，尚未批准/实施。 |
| `per` 分组 | `SELECTOR_DESIGN` §8.2 称多条路径/地址指向同一来源实例合并一组、`put` 等共享分组 | `RunTake` 逐 `from`/范围展开的每个来源 Hit 各取前 N，重复来源各得一份配额，仅最终 UID 并集去重；顶层无 `from`/`within` 是单一默认根聚合 Hit；`RunPut` 完全不读 `Put.Per`；`from memory` 不分组 | **用户确认确实是问题，保留待决策**。当前算法/边界/例子已详述于 [SCRIPT_LANGUAGE.md §7.1.1](SCRIPT_LANGUAGE.md)，并登记 [TODO.md](TODO.md) DECISION-01；自检没有覆盖“多路径同来源 per”的断言。 |
| 编译错误影响范围 | `SCRIPT_SPEC` §9.3/设计叙述“只影响出错块，其他块照常” | `ScriptRuntime.Reload` 对 `!result.Success` 整文件 `continue`，`Success` 要求无 Error；一个块错 → 该 `.pssh` 全部块不加载。编译器内部仍能列出合法块供单测 | 新文档按**整份脚本一起语法检查/编译、整份不加载**描述；旧“坏块不拖累其他块”删除。**用户确认以当前最新实现为准，已关闭，不是待修项。** |
| 运行期异常 | 旧规范泛称只影响当前块/不崩游戏，语义不够精确 | `BlockExecutor.Run` 捕获内部异常→记日志结束该块、其他块继续；逃出 `Run` 的异常由 `ScriptRuntime.RunOne` 捕获→该块加入会话级禁用集合至 reload。动态禁用不是所有语句异常的必然结果 | 新文档精确区分两层；测试 harness 的强制注入只验证后者。 |
| 省略类别的 `feature` / 运行日志 | 旧 `SCRIPT_SPEC` §8.2.1 把 `feature = 状态` 当作在候选特性中任意匹配，且称日志区分未命中/不可操作/已满足/放置失败 | 未写类别的 feature 查询只扫描可见且 `IsEditableLabelFeature` 的可编辑特性；显式类别不受此限。执行统计主要是 `taken/moved/failed/skipped` 计数，仅部分动词有跳过日志，没有统一的逐原因日志 | 新语言文档补上可编辑子集、原生显示文本只在文件语言含当前玩家语言时参与、暂存排序平局按入队顺序、显式 tag 缺失记录不补默认值等边界；不把日志说成完整原因追踪。 |
| 未知字段候选/严格类型校验 | `PROVIDER_SPEC`、`SCRIPT_SPEC` 称未注册字段报错并列出候选、类型不匹配一律加载期报错 | 实际消息只有 `Unknown selector field: {0}`；`FieldRegistry.Candidates` 只自检用。严格加载校验只覆盖集合成员/键路径查询/排序键/字段存在；普通标量运行期会宽容转换（Bool 作等值、数值遇字符串转字符串比较、`like` 非字符串读空串、Bool/字符串字面量万能等值） | 新字段/语言文档改正诊断与校验边界；**完整宽容分支矩阵/示例已补入 [FIELDS_AND_I18N.md §5](FIELDS_AND_I18N.md)，供用户决策（TODO DECISION-02）；本次未改求值代码。** |
| `like` 转义/正则超时 | `SCRIPT_SPEC` §8.2 声称 `\%`/`\_` 字面量转义、超时可配置 | `EvalLike` 先 `Regex.Escape` 后直接替换 `%`→`.*`、`_`→`.`；`Regex.Escape` 不转义 `%/_`，反斜杠不保留字面通配。正则超时是 `CondEvaluator` 私有只读 200ms，非配置项 | 新文档写实际通配规则，不提供无效转义建议；“固定超时”不承诺可配。 |
| 选择器结果末尾 `:cell` | `SELECTOR_DESIGN` §2/§7.4 把 `箱:cell(1 2)` 当通用读占格物品 | 只在地址尾部或后有 `Next` 时走占格/下钻；物品选择列表末尾 `take 箱:cell(1 2)` 仍是箱本身。`take * from 箱:cell(1 2)`、`箱:cell(1 2) > *` 可用 | 新文档分开说明地址与物品选择末尾，给正确示例。 |
| 隐藏 `*_slot` 名 | `SELECTOR_DESIGN` §7.2 称隐藏槽位名不作脚本入口 | `RootNames.Names` 含 `doc_slot/backpack_slot/...`，`CompilerTests R01` 明确 `take from doc_slot`、`backpack_slot::0` 可解析；探测真实入口可到安装槽 | 新文档承认可按原始名解析，但注明无公开译名、诊断脱敏、不建议常规使用；README/GAME_FACTS 都不称其“不可作为入口”。 |
| `backpack` / `:root` 加栏 | `SELECTOR_DESIGN` 泛称 `A::chill` 对所有对象生效、可对根加栏 | `Compiler` 容许 `backpack::栏`；`Selector.Root("backpack", pane)`/`Root("default")` 实现忽略 pane，返回全部栏 | 新语言文档警告该后缀被忽略；`backpack` 只取装备背包、全局找背包用 `:root #BACKPACK_TAG`。 |
| `where`/`from` 顺序、`asc/desc` | `SCRIPT_SPEC` 文法/说明把子句顺序写死、把 `asc/desc` 列为保留排序词 | `ParseItemRef` 接受 `where … from …` 与 `from … where …`；排序只支持 `max/min by`，`asc/desc` 非关键字，写进尾随位置会被当路径词 | 新文法写规范顺序并注明解析宽松；新文档完全不列 `asc/desc`。 |
| 目标去重 | `SELECTOR_DESIGN` §7.3 称目标按库存实例+落位要求去重 | `Destinations` 对每个地址命中都加入，未按库存/落位去重；相同目标可能被重复尝试（结果通常同，但配额/诊断有差别） | 新文档不承诺去重；作为设计/实现差异记录，后续若改为优化需补测。 |

另：旧 `SCRIPT_SPEC` 里 `with`/裸空格栏/旧六种时机/`init`/`very_before`/`very_after` 等本就标“已过期”或已由 v0.41 明示废弃的规则没有删原文，只随原文归档；新文档不再包含其有效外衣，只在迁移表列必要替代。原 `SCRIPT_SPEC` 里 `tag.X`/feature 多值比较等最新实现细节经核对后保留摘要，未保留大段旧释义重复。

### 3.2 字段 Provider 与本地化：草案/探测附表 ≠ 已交付实现

| 主题 | 旧文档说法 | 源码/配置事实 | 处理 |
|---|---|---|---|
| 外部扩展 API/JSON provider | `PROVIDER_SPEC` §3–4 给出 `providers/*.json`、`Storehand.Api.Register/Unregister/Version/Ready`、schema/校验/能力限制 | 全仓没有 JSON loader 或 `Storehand.Api`；`ProviderRuntime` 内部静态注册 5 个内置实现。V1/V2 接口只在 Game 程序集，`FieldContext` 无 `EventArg`，不是旧稿签名 | 归档为草案；新文档明确未实现，不提供虚假扩展说明。 |
| “所有字段统一走 provider” | `PROVIDER_SPEC` 与旧本地化文档把 `event.location`、`tag.X`、容器字段等都写成 provider 字段 | World/Item 普通标量多数走 Registry；`tag.X`/feature 查询由 `ItemQuery` 直接读；`event.location`、`free/locked/kind`、非 World `depth` 在 `CondEvaluator` 特判；无 Event provider，Liquid 作用域脚本不派发 | 新文档说明真实分层；字段声明仍用于绑定/排序校验，不误称运行全部经 Registry。 |
| provider 注册/冲突保证 | 旧稿称任意多 provider、命名空间/重名规则、同 owner 重复必败、第三方不能与内置同名、裸名冲突会警告、支持静态缓存/跳过 Supports | 注册表只对 V2 做部分检查（同 owner 限定键重复等）；V1 路径宽松；不禁止第三方裸名 `value`（内置先注册仍先胜）；无注册警告钩子；`TryGet` 对每候选都调 Supports，无 `(scope,field,id)` 缓存 | 新文档只描述现有内置行为与 API 形状；这些泛化承诺列未实现/不保证。 |
| 实际规模与翻译 | `PROVIDER_I18N` 用设计片段/示例，称整数目录、`event.location` 翻译等尚待扩展；旧 `FIELD_I18N_AUDIT` 建议 19 译/5 保留/2 暂缓 | 已实现：5 个 V2 provider 实例、去重 26 个字段名；`Translate=true` 的内置字段名 19 个，另有 `event.location` 由 `eventField`/`event.fields.zh` 提供标签“地点”，实际字段标签资源 20 项；`contraband_level` 是已实现的整数目录，1–4 有标签，0 无确认标签。归档 `FIELD_I18N_TABLES` 的 64 类型/64 特性等是全表证据，实际加载候选是 62 类型、32 个 `itemFeature` 键、51 个可译标签 ID（6 显式+45 共享） | 新字段文档列实际数、实际文件名/数量、已实现边界；归档审计建议语气不算现状。 |
| `NOT_FOR_RESALE` / 标签覆盖 | 旧审计称 46 个共用同名标签（47 命中减 CONTRABAND）；附表标注“非卖品”有中文 | `ScriptTranslations.SharedTags` 实为 45，排除 `CONTRABAND` 与 `NOT_FOR_RESALE`；`itemTag.values` 也无后者。`@非卖品` 可通过 `itemType`（`type_not_for_resale`）工作，`#非卖品` 当前无译名 | 新文档记录精确集合与缺口，未把 46/47 照抄；是否补译列后续。 |
| Feature 映射范围 | 旧审计列 64 ID/66 行，建议对同名/多键先消歧；旧稿把语态写成未来，并暗示 `itemFeature` 映射表驱动 `feature = …` 译名 | 实际随附 `itemFeature.keys` 32 个：29 个单一候选 + `free/shabby/second_hand` 三个真假条件；33 个同名歧义、2 个多键、`replica` 未映射。该目录加载为 `storehand/itemFeature`，但正常条件绑定/菜单并不消费它（仅单测直接查询）；真正匹配用 `featureCategory.keys` 15 类、`condition.keys` 58 行类别/状态映射及原生显示，后者只在文件语言含当前语言时参与。省略类别的 `feature = …` 还只查可见且可编辑特性 | 新文档分两行说明实际交付子集、故意排除与索引的实际用途，不把 32 条表说成正常匹配主路径；原始表留档。 |
| 旧标签/裸标志 | 旧审计称 `#自有/#损坏` 兼容“留到迁移决定”；旧枚举文档称 `#损坏` 旧标签可用 | 显式标签译名是 `#已拥有/#已报废` 等；`Selector.MatchesFlag` 仍接受裸标志 `损坏/自有` 并把 `已报废→broken`、`已拥有→owned` 语言化映射。它们不是 `#` 标签词表项 | 新字段文档区分标志词与标签，建议新脚本用英文标志或字段。 |
| 实现本身的小不一致 | `PROVIDER_I18N` 称 `ProviderId` 在模组内唯一、重复标签资源有诊断等 | 两个内置液体 provider 都有 `ProviderId="liquid"`（共用资源是故意的），注册表不校验唯一；字段标签与游戏表标签同时存在时后者直接覆盖、无诊断；属实现现状而非文档错误可掩盖 | 新文档如实写共享/无强制唯一与当前行为；不声称不存在的诊断。 |

### 3.3 脚本管理器与存储：v1.8 设计稿部分已落后于后续 UI/生命周期改动

| 主题 | 旧设计稿说法（`SCRIPT_MANAGER_DESIGN.md`） | 源码事实 | 处理 |
|---|---|---|---|
| 玩家 manifest 能力 | 中段称“当前 manifest.xml 声明了 files”，与后文 D21 自相矛盾 | `mod/manifest.xml` 为空 `<Capabilities />`；仅 `manifest.dev.xml` 有 `files` | 新文档与 README 统一为玩家空能力，dev 才需 `files`；旧稿归档不修。 |
| 菜单诊断/状态/提示 | 声称状态栏显示当前脚本错误/警告数、全脚本/块数、运行时路径；首次无脚本显示迁移提示；错误弹窗标题带 N、只列前三条等 | 实际只有一个 44px 最后操作状态文本；没有诊断列表/块数/路径显示；无脚本显示普通空列表文案；多个 `MenuText` 键未使用；测试错误标题不带数量、列全部错误并有“复制错误信息”按钮；无 `NoTestBlocks` 提示 | 新文档只写真实按钮/状态/测试弹窗；旧稿列为过时设计。 |
| 测试错误按文件名筛选 | 旧稿称测试只检查当前脚本错误 | `ScriptMenuWindow.TestCurrent` 用 `Path.StartsWith(脚本名)`，不是精确 basename；若同时存在 `a` 与 `ab.pssh`，测试 `a` 会把 `ab` 的错误收入并阻止触发。正常不互为前缀时行为符合直觉 | 新管理器文档标为已知边界并提醒避开纯前缀重名。**归类澄清：这是管理器“测试”按钮功能的实现缺陷，不是测试用例/自检 harness 的问题**；仍按要求登记为 [TODO.md](TODO.md) TODO-01（补精确匹配与 `a`/`ab.pssh` 回归）。 |
| Esc/焦点/快捷键 | 声称 Esc 有“对话框→关框、编辑器→失焦、否则关窗”状态机；游戏输入框聚焦不触发；菜单底部显示当前键名；改绑捕获保护 | 菜单无对话框时 Esc 直接关整个窗口（含编辑器聚焦）；普通对话框不处理 Esc（仅插入选择器自行处理）；只检查自身编辑器聚焦，不拦截游戏其他输入框；`CurrentKeyName` 只自检用，界面不显示 | 新文档写现状；不承诺未接通体验。 |
| 窗口位置/夹取 | 旧 `ui/window.json`、拖动 MouseUp/关闭保存、越界夹取已接入；同文后段又出现 `window.native.json` | 当前 `WindowPlacement` 用 `ui/window.native.json`，成功关闭时保存；`Clamp` 仅自检调用，恢复位置直接设坐标，无分辨率变化重排；MENU6 只测辅助 | 新文档写原生文件、仅关闭保存、夹取未接入；测试文档提醒 MENU6 不代表生产路径。 |
| 保存失败回退 | 称 Harmony 不可用时 `OnGoingSleepLate` 仍会提交快照 | `StorehandMod.OnEnable` 把 `SavePatchApplied=true`，事件分支 `!SavePatchApplied` 正常启用时不成立；当前提交走该标记控制的 Harmony `PlayerStore.SaveGame` Prefix | **用户确认以当前最新实现为准：走 `SavePatchApplied`。** 新文档已从“潜在健壮性缺口/建议修”改为记录确定的提交路径与旧分支不执行；不再列待修，也不宣称旧兜底有效。 |
| 刷新/导入同名 | 称同名导入提示覆盖/重命名，有确认流程 | `RefreshFromRuntime` 直接重读磁盘覆盖内存草稿，无确认；新文档写清。 | 新文档按现状。 |
| `files`/dev 播种/普通构建 | 部分处说绝不读 `Mods/Storehand/scripts`，部分处承认 dev 例外；默认构建含义易混 | 玩家版不读/不播种；`StorehandDevBuild` 默认 true，dev 每次 reload 只补缺失夹具不覆盖同名；发布必须显式玩家版 | README/新管理器/TESTING 统一区分，避免拿默认 dotnet build 当发布包。 |
| 测试/验收计数 | 文档末尾写 MENU1–5、55/0/1、自检待适配等 | 当前 14 套件 100/0/0（menu 7）；旧计数已过时 | 新 TESTING 记录本次实测并标日期；旧稿归档。 |
| 其他小漂移 | 校验错误声称已本地化；文档说开窗时编译等 | 部分名称校验/写入错误字符串硬编码中文；`Open` 只刷新/建窗，编译发生在关闭/刷新/新建/删除/切换启用/测试等路径。均不改变主流程 | 新管理文档以代码为准；未把这些当新契约。 |

### 3.4 游戏事实/旧探测：多次“更正”互相矛盾

| 主题 | 旧文档中的旧说法 | 源码 + 实际探测口径 | 处理 |
|---|---|---|---|
| `backpack` 根 | `GAME_ENUM_MAP` §2/§8 等称先取随行背包，再按场景顺序聚合同包 | `Selector.Backpacks()` 只 `PanesOf(EquippedBag())`；`EquippedBag` 只扫描 `backpack_slot` 的第一件自有 `BACKPACK_TAG`。店内场景没有 `backpack_slot` 可达，故 `backpack` 为空；要全局找背包 `:root #BACKPACK_TAG`。旧 SCRIPT_SPEC 自述此条已过期 | 新 GAME_FACTS/语言文档统一；旧文归档。 |
| 外出根/场景 | 旧文档先提 `afterhours_*` 提案、再纠正 `back_counter/trashcan` 等；枚举文档 §7–9 仍写 afterhours 未注册/建议改代码 | 现行 `scenes.json` + `RootNames` + `RootRegistry`：`dr_jackson→inventor`, `commissary`, `dumping_ground`；默认根 `ground,pocket1,pocket2,backpack_slot,backpack`，发明家另有 `back,front,counter`；`afterhours` 系列不是脚本根；外出判定先 `MapUIManager.IsOutside`，`playerLocation` 配给/拾荒可能仍 IN_STORE。实机 `all` roots 相关 self-check 通过（独立 roots 套件本次未重跑），当前实机槽6店内根解析通过 | 只保留最后一致的场景表进 GAME_FACTS；删除历史更正链。 |
| 垃圾桶/升级 | P0 之前旧计划称 `trash` 改 `trashcan` 两阶段根、`trashcanInvElement` 可读；后续 P0 更正但建议未全落地 | `trashInvElement` 是放 `trashcan` 家具的槽，实际存储在家具 `contentWindow.child`；未升级 10×10、升级 17×10 只改形状；`trashcanInvElement` 读档后可能失效，不可用；当前 Selector `trashbin` 取活家具内容，空桶不换根 | GAME_FACTS 记录活的家具内容/升级真相，旧计划不照搬。 |
| 事件/字段实现状态 | `OUTDOOR_EVENT_PROBE` 正文说只订 32/15 组、event.location 未实现；旧枚举表列 `init/very_before/very_after` 六种时机、空格栏/旧 cell 子句等 | `EventBridge` 实际订阅 10 脚本+3 内部=13；实机日志 `members=13/13 script=10 internal=3`，新自检 events 3/3。`EventTable/CondEvaluator` 已把 v0.41 五语义事件、`test` 三时机等价、location 当次快照实现；旧时机词报专用废弃错误，空格栏/旧 cell 被统一 `::`/`:cell()` 取代 | 新 GAME_FACTS/语言文档写现行 13 钩子与事件边界；旧调试基线留档。 |
| 别名/根名表 | `GAME_ENUM_MAP` 末尾称 `root.backpack_slot=背包槽`、`root.inv` 只有“仓库/物品栏”等 | 实际 `aliases.properties`：`root.inv=随身,仓库,物品栏`、`root.default=默认` 等；没有 `root.backpack_slot`；加载器支持 overlay 但仓库只有基表。`ScriptTranslations` 仅 zh 读含中文基表，其余语言不继承该中文基表；运行时 `RootRegistry.Reload` 总读基表+当前 locale | GAME_FACTS 列当前实际基表别名与加载差异；旧枚举文档归档。 |
| 旧存档树数字 | `ROOT_TREE_SAVE6_D121` 用旧样本、按 itemId 折叠的计数当概览 | 自述已废弃；工具和样本已变（`graphdump.json` 等只在本机，不入库），当前只读 `query_items(inv)` 返回的首页/总计数也与旧样本不同 | 不把旧树数字写进新事实文档；只保留“逐实例 roottree/graphdump”工具方法，原树归档。 |
| 测试通过数 | 旧 `ACCEPTANCE` 顶部 56 项 Core/64 项自检；`latest.json` 前几次本地报告有 60 项子集；历史全文 49 等 | 本次从 HEAD 重建：Core 66、游戏 `all` 100（含 localization 35、menu7 等）；旧日期结果是历史快照，不是当前通过证明 | TESTING 记日期、环境、完整套件计数与覆盖边界；旧验收归档。 |

### 3.5 核对过程中遇到的操作/环境问题

1. **已安装 MOD 落后于源码**（见 §2.4）：先发现哈希不符，未拿初始实例作证；备份后部署 HEAD dev 才得到 100/100 的当前证据，结束后还原旧安装物/存档并重启。
2. **游戏初始在菜单而非可用存档**：直接只读能核版本/安装但无法验库存；用源码已有的 dev `load-slot.once` 机制载入槽 6，并经备份/恢复保护。未修改玩家主档。
3. **桥多实例/旧端口线索**：`.runtime/instances` 有 15 个历史文件，旧 `.tmp/mcp_client.py` 写死 `18774`；本次按技能入口读当前 `/bridge/status` 的 `18775`/instanceId/release，并用新探测辅助（忽略目录）调用。Lite 的 `inspect_runtime` 必填 `kind`（不是 `section`）是工具参数细节，不是文档矛盾。
4. **静态 IL 未重做**：本次重新核对 `Assembly-CSharp.dll` 哈希与 12-18 相同，并对当前事件桥/执行器源码、自检做了同步性核对；没有重新从 IL 逐指令反编译过夜调用链，旧 `EVENT_FRAME_PROBE` 的偏移结论仅按“同哈希静态证据”保留，未宣称再次实机验证真实过夜设备顺序。该覆盖空白同时写入 TESTING。
5. **归档相对链接不可修**：旧文原地址链接 `../src` 等，移到 `docs/归档/` 后多一层会失效；规则禁止改旧正文，所以在 [归档/README.md](归档/README.md) 明确说明，不改链接、不做反向兼容路径。
6. **仓库内仍有指向旧文档名的非 docs 文本**：首轮发现 `tools/Dump/README.md` 仍提 `docs/PLAN.md`、`docs/SCRIPT_SPEC.md`，部分源码 XML 注释仍提 `SCRIPT_SPEC v0.41/appendix A`。第二轮按用户要求已修订 `tools/Dump/README.md`，改指 `docs/GAME_FACTS.md`、`docs/CUSTOM_UI_API.md` 等现行文档并注明归档仅历史（见 §4.2）。源码 XML 注释不在文档范围、未改代码，其提及的旧规范名已归档；不影响构建测试。
7. **测试报告旧本地值污染判断**：`test-results/` 有 12-18/12-19 多份旧计数（如 47/1、90/1、93/0、60/0 子集）；未拿它们混充当前全通过。本次只用新 `run-2026-12-20_10-25-06.json`；旧报告未删，仍在忽略目录中，只作本地历史。

## 4. 保留的现行 API 参考与工具说明（第二轮按要求修订）

### 4.1 `CUSTOM_UI_API.md`：正文不动，仅加局限前言

[CUSTOM_UI_API.md](CUSTOM_UI_API.md) 不是项目历史计划，而是 Probably Stolen 1.0.1.5 原生 CustomUI 的结构/IL 行为参考，主体与当前游戏一致，因此留在现行目录。首轮保持原字节未改；第二轮按用户明确指示“不改正文，在前面写明局限性即可”，只在该文标题后插入一段“整理补充｜使用局限”，原正文保持原样。插入内容包括：

- 这是 1.0.1.5 的静态参考快照，不随游戏/Storehand 源码自动更新，签名/行锚点可能漂移，冲突时以当前程序集/源码为准；行号按类名/方法定位。
- 开头通用示例的 `LAYER_META + Style.Auto` 不保证是 Storehand 当前用法：项目脚本管理器实际为店内 `LAYER_PAPER + Style.Meta`、菜单 `LAYER_MENU + Style.Auto`（§1.5 与 `ScriptMenuWindow.NewWindow` 为准）；本文也不是 Storehand 语言/字段/存储/测试规范，分别指向现行专题文档。
- §13.8“挂进 F8 调试菜单”是游戏原生 `CustomUIDebugPanel` 的通用配方；当前 Storehand 未注册 F8/Quantum Console 自定义命令，玩家版不依赖它，不应以为 MOD 已提供 F8 入口。

原正文里的上述示例/锚点按用户要求不修，由前言声明局限。完整性：原件 SHA-256 `1cc57eab6f8ed88f…`；第二轮改后整文件哈希自然变化，在本地复核时把插入的前言段落剥离可还原原件哈希。

### 4.2 `tools/Dump/README.md`：旧文档指引改指现行

用户要求修订工具说明。本次只改文档，不动 `Dump.cs`/`Probe.cs` 或工具二进制：

- 用途段由“`docs/PLAN.md` 和 docs 里所有结论…”改为指出现行 `docs/GAME_FACTS.md`、`docs/CUSTOM_UI_API.md` 等，并说明部分结论也来自实机探测；把已过时的“`EmporiumEntry` 的 12 个容器根”例子改为库存成员/窗口挂接。
- “长期保留结论摘录处”由 `docs/PLAN.md`/`docs/` 改为对应现行专题：游戏事实→`GAME_FACTS.md`，原生 UI→`CUSTOM_UI_API.md`，语言/字段→`SCRIPT_LANGUAGE.md`/`FIELDS_AND_I18N.md`；明确 `docs/归档/` 是冻结历史不作现行落点。
- 相关工具末条由“反编译结论存档位置：`docs/PLAN.md` §1/§4、`docs/SCRIPT_SPEC.md`”改为现行 `GAME_FACTS.md`/`CUSTOM_UI_API.md`，并注明旧长文在 `归档/` 只供追溯、哈希/版本变化后重新核对。

## 5. 第二轮用户反馈落实：决策、可行性评估与待办（2026-12-20）

首轮报告的 9 项建议已逐条处理。本轮仍**不改代码**；需要跟踪的行动项已集中登记到 [TODO.md](TODO.md)。状态如下。

### 5.1 已关闭 / 已确定的边界

| 首轮项 | 用户决定 | 文档落实 |
|---|---|---|
| 2 编译失败隔离 | **以当前最新实现为准：整个脚本一起进行语法检查/编译** | [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md) §8 已是文件级口径；本报告 §3.1 删除“可按块容错”的待决措辞。整份脚本任一 Error → 该文件所有块不加载，不再列待修/待决策。 |
| 4 Harmony 保存提交 | **以当前最新实现为准：走 `SavePatchApplied`** | [SCRIPT_MANAGER.md](SCRIPT_MANAGER.md) §2 将“回退现状/潜在健壮性缺口”改为确定的保存提交路径：`OnEnable` 置 `SavePatchApplied=true`，提交走 Harmony `PlayerStore.SaveGame` Prefix；正常启用时旧 `OnGoingSleepLate` 分支不执行，不安排恢复旧兜底。 |
| 5 `category` / 液体成分 | **`category` 属于已移除能力；液体成分属于计划中但尚未实现的需求** | [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md) §5、[FIELDS_AND_I18N.md](FIELDS_AND_I18N.md) §2/§4、[TESTING.md](TESTING.md) 已改成两种不同状态：`category` 不再计划恢复（用 `type`）；成分查询当前不可用，作为计划需求登记 [TODO.md](TODO.md) ROADMAP-01。 |
| 8 API 参考与工具说明 | **`CUSTOM_UI_API` 不改正文，前面写局限性；修订 `tools/Dump/README`** | 已加前言并改旧链接，见 §4；未改 API 正文/工具代码。 |

### 5.2 DECISION-01：`per` 保留待决策，当前行为已详述

用户确认“多来源/重复命中不按实际来源合并配额”确实是问题，保留待决策状态。当前**实际实现**已详细记录在 [SCRIPT_LANGUAGE.md §7.1.1](SCRIPT_LANGUAGE.md)（并在 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md) 等不重述另一套推测），要点：

1. **只对 `take` 且同时写了计数、来源不是 `memory` 生效**。`per` 语法上必须紧跟数量。`take ... from memory` 忽略 `per`，按入队顺序全局限量；`put ... per` 能解析但 `RunPut` 从不读取 `Put.Per`，完全没有分组效果；其他动词没有该功能。
2. **“组”是当前作用域/`from` 展开后的 Hit**，不是语义上的每个容器或每个库存实例。没有 `within` 时基础作用域是**一个** Hit，其空间集合包含全部默认根；写了 `from` 才用 `Expand` 按地址分支/路径命中拆成多个 Hit，`Expand` 不按实际库存/UID 合并。
3. **每个 Hit 独立**：只从该 Hit 的空间按 `what` 选择器和来源 `where` 筛选，组内按 UID 去重；先剔除 `Mover.CanTake=false` 的不可搬运项，再按显式排序或默认顺序取前 `min(N,数量)`，把 UID 并入 `selected`。不可搬物不占名额。
4. **最终**：对整个作用域重新选一遍、按 UID 去重，只保留 `selected` 中的 UID，再按同一排序规则全局排序执行。不是逐组依次执行；重复入选只执行一次、不补位；后续目标满/overflow 仍按普通逐件规则。
5. **推论/例子**：显式 `from 医疗箱` 时每只命中箱子一般各是一个 Hit，`take 2 per 绷带 from 医疗箱` 可让两箱（5 件、1 件）合计最多取 3 件，去掉 `per` 最多 2 件；但顶层无 `from`/无 `within` 的 `take 2 per 绷带` 只有一个聚合 Hit，实际只全局取 2 件，不会每箱/每根各 2 件。同一来源经多路径重复命中各有独立配额（候选完全相同时并集仍可能只是同样 N 件；覆盖不同时合计可超过单组 N），最终 UID 只执行一次。

待决策的是期望语义：按实际库存身份合并重复 Hit、重新定义分组，还是保留当前按命中分组并文档化；同时要决定 `put per` 是支持还是拒绝。决定前不修实现、不按旧设计文案宣称“已按来源合并”。TODO 为 DECISION-01。

### 5.3 DECISION-02：当前普通标量比较的宽容策略（供决策）

完整矩阵、例子和副作用已写入 [FIELDS_AND_I18N.md §5](FIELDS_AND_I18N.md)。摘要：

- **加载期只严管一部分**：未注册字段、不可排序键、`type`/`tag` 的非法等值/旧 `in`/属性路径、`tag.X`/`feature` 键路径的成员与字面量兼容性会被拒绝。普通标量运算符/字面量类型组合大多不在加载期检查，留给运行期分支。
- **Set**：`=`/`!=` 是包含/不包含，`like`/`regexp` 任一元素匹配，`in` 任一候选包含；`>`/`>=`/`<`/`<=` 恒 false（内置 `type`/`tag` 已被加载期限制为 `has` 系列）。
- **Bool 或右侧布尔字面量**：只做等值，`>`/`>=`/`<`/`<=` 与 `=` 完全相同，只有 `!=` 取反。Bool 字段遇到非布尔字面量时一律当作期望 true：`broken > 1`、`broken = 2`、`broken = "false"` 都等价于 `broken = true`。非 Bool 字段遇到 `true`/`false`：`=` 恒 false、`!=` 恒 true、其他比较恒 false（`value > true` false、`value != true` true）。
- **String 或右侧 String/Identifier**：序数字符串比较，区分大小写。数字字段遇字符串先 `AsLong().ToString()` 再字典序：`value=9` 时 `value > "50"` 为 true（`"9">"50"`），`value=100` 时反而 false；字符串字段遇数字字面量比较原文与数字原始 token 文本：`id = 2865` 可匹配 `"2865"`，若 `id` 为 `"10"` 则 `id < 2` 为 true，若 `id` 为 `"09"` 则 `id = 9` 为 false。Float 转字符串也先截断为 long。
- **数值与数值字面量**：统一转 `double` 比较；容量 `L/ml/ul` 换游戏单位，`10%` 按数 10 不除 100；超过 2^53 的 Long 可能丢精度。值目录（如类型/违禁等级）只在 `=`/`!=`/`in` 翻译：整数字段可把译名转成整数；排序比较符 `>` 等不翻译，`contraband_level > "高级违禁品"` 会退化成字典序，不是等级大小。
- **`like`/`regexp` 的非字符串宽容**：只读取 `StringValue ?? ""`，所以数字/Bool 等实际按空串匹配：`value like "%"`、`value regexp "^$"` 为 true，`value like "1"` false；Set 逐元素。`like` 把 `%`→`.*`、`_`→`.`，`\%`/`\_` 不是字面量转义。`regexp` 整串匹配、200ms 固定超时，非法/超时静默 false。
- **`in (...)`**：逐候选复用上面的 `=` 规则，所以混类型列表各候选可走不同分支（`broken in (1)` 对 Bool 字段等价 true 检查；若 `value=9`，`value in ("09", 9)` 的第一个候选按字符串为 false、第二个按数值为 true）。**裸字段真值** `where field`：Bool 自身；数字 `AsLong()!=0`（0.5 截断成 0→false）；Set 非空；String 非空；Object 走空串判断 false。读取失败直接 false，`not` 可翻转；`!=` 不会把读取失败变 true。

这些均按 `CondEvaluator` 当前代码记录，未改求值。待用户决定：保持宽容（最多补警告/文档）、还是把特定混用收紧为加载期类型错误；若收紧需评估旧脚本迁移与诊断。TODO 为 DECISION-02。

### 5.4 PROPOSAL-01：严格操作数非空提案的可行性（未批准，不实施）

**结论：技术上可行，改动主要集中在递归下降解析器及诊断，运行期模式无需重写；但这是破坏性语法变更，不是小修补。** 需您确认是否采纳及范围后再实施。按提案文字逐项核对当前 `Parser`：

| 语句/位置 | 当前实现 | 按提案需要的改动与影响 |
|---|---|---|
| `take` 左侧来源 | `ParseItemRef` 在 `CanStartSelectorItem()` 为假时不解析 `What`（留 null）；执行器把 null 当隐式 `*`。所以 `take`、`take from 后台`、`take from fridge::chill` 都合法。 | 必须要求非空选择器；要通配写 `take * from 后台`；`take from fridge::chill` → `take * from fridge::chill`。解析器可在 `from`/`where`/`to`/`overflow`/块结尾等子句边界之前若没读到操作数就抛专用诊断（带建议 `*`）。大量现有示例/夹具/自测都用了省略形，需同步迁移。 |
| `take` 右侧目标 | 只有出现 `to` 才解析目标；`take X`/`take X to memory` 合法；`take X to` 已因缺少路径报解析错。 | “允许连着 `to` 一起省略”：不写 `to` 仍合法；写了 `to` 后必须显式非空目标（`to memory` 是合法显式目标）。“一起省略”不需要新语法，保持现结构；补专门错误消息、验证 `to` 后不能直接是 `overflow`/下一条语句/`end`。目标通配按提案也可显式 `to *`。 |
| `put` 右侧/左定义 | 语法上 `put` 没有物品选择左操作数（来源固定暂存）；`[flatList]` 只是可选筛选，省略表示全部暂存；`to target` 必填。 | 保持 `put [count/sort] [列表] [where] to target`：不得要求 `put * to`，否则违背“put 定义上就没有左操作数”。只补强 `to` 后非空目标的诊断。 |
| `activate`/`toggle`/`unload`、`pin` | `ParseVerb`/`ParsePin` 对 `Target=ParseItemRef()`，空则 What null；`pin` 的 `on`/`off` 是必填状态关键字。 | 左/唯一物品操作数要求非空显式；`activate`/`toggle`/`unload` 单独写不再合法，须 `activate *` 等；`pin * on` 合法。状态字仍必需。 |
| `use A on B` | 两侧各自 `ParseItemRef`；`use on B` 左空、`use A on` 右空都能通过。 | 两侧都要求非空：`use * on B` 左显式通配可，但 `use A on`右侧空必须报错，`use * on *` 显式通配；补缺左/缺右诊断。 |
| `pour X into Y` | `ParsePourOperand` 允许 `faucet`/`drain` 关键字，否则 `ParseItemRef` 可为空引用；`pour into B`、`pour A into` 可编译，运行时空引用通配/端点特殊处理。 | `faucet`/`drain` 作为明确端点继续合法；作为物品操作数时必须显式非空（想通配写 `*`）。左右都补要求；`pour faucet into B`、`pour A into drain` 合法。注意同容器检查仍只有旧的有限字面识别，本提案本身不等于修复 `pour 瓶 into 瓶`，那是独立问题。 |
| `within` 范围/`from`/`to` 地址、`:has(...)` 等 | `within`/`from`/`to` 的地址解析在空位置通常已报 `parse.selector_required`；`:has(...)` 同样要求内部路径/选择。 | 属“左操作数”范式的地址也统一为显式非空；建议把散落的 `parse.selector_required` 归一到清晰诊断（说明此处必须写选择器或 `*`）。地址后缀如 `#TAG` 是另一层面的“隐式通配核心”问题，见下。 |
| `forget` | 无操作数。 | 不受影响。 |

**需要您拍板的语义边界**：

1. **是否也禁止“后缀省略核心”的隐式通配？** 当前 `take #BACKPACK_TAG`、`take @WATER`、`take [free>=4]`、`:root` 等以修饰词/伪类开头的选择器由 `ParseSelItem` 在无核心时补 `AnyName`（文档有“缺核心补 `*`”）。它们不是“整个操作数为空”，但仍隐式代表通配。如果提案只 ban “空操作数”（`What == null`），这些后缀写法可保留；如果要求“想通配必须字面写 `*`”，则这些也必须改成 `*#BACKPACK_TAG`、`*@WATER`、`*[free>=4]`（`:root` 是显式全局根伪类，建议保留视为显式范围），影响面更大、AST 还需区分“显式星号”和“后缀补的通配”。**按最小破坏解释，建议只 ban 空操作数、保留后缀过滤；请确认。**
2. **兼容策略**：是直接硬错误（与提案“不允许为空”一致，推荐作为明确 breaking change 并升语法版本），还是先给一个过渡期警告？当前没有脚本版本字段，旧脚本会突然加载失败；`mod/scripts` 夹具、自测内嵌脚本、Core Parser/Localization 测试及文档例子都需要迁移。建议如采纳则直接硬错误并把迁移表写进语言文档，不保留静默兼容（隐式兼容正是问题根源）。

**可行性实现路线（仅评估）**：① 在 `Parser.ParseItemRef` 区分合法调用场景（`put` 不走它）并返回“是否缺少必需核心/完整空引用”，让 `take`、动词、`pin`、`use` 两侧、`pour` 物品侧使用严格版本；或把必需参数传给 `ParseItemRef/ParseVerb/ParsePin/ParseUseOn/ParsePourOperand`（均为当前解析器内的入口）。② 为每种缺侧给独立诊断键（如 `parse.take_source_required`/`parse.use_target_required`），消息明确提示“要通配请写 `*`”。③ 对 `take` 右侧显式 `to` 后做 required target 检查；`memory` 特判。④ 编译/执行层保留非空防御（或在 Compiler 再报一次），确保手写 AST/其它入口不绕过。⑤ 更新 `ParserTests`、`CompilerTests`、`LocalizationTests` 的样例与新增正反例、`mod/scripts/daily.pssh`/`selftest.pssh`、`SelfTest` 内嵌脚本、现行文档示例；跑 Core 与实机套件。工作量预计解析器/诊断+测试迁移为主，远小于运行期改动，但测试夹具迁移范围需先清点。**当前未改任何代码/夹具。**

### 5.5 TODO 与其余开放项

- **首轮第 7 项归类说明**：其中“测试错误按 `StartsWith(脚本名)` 误收前缀脚本错误”经复核是 `ScriptMenuWindow.TestCurrent` 的**实现缺陷**（管理器“测试”功能），不是测试用例或自检 harness 的问题；仍按要求登记为 [TODO.md](TODO.md) TODO-01，修法为精确脚本名匹配+回归。该项其余 UI/UX 欠账（Esc、焦点/热键、键名显示、夹取接线、诊断摘要、英文校验串等）是管理器实现/交互 backlog，登记 TODO-02，不冒充测试问题。
- **首轮第 9 项覆盖空白**：按用户“记为 todo”登记 TODO-03：过夜设备实际前后对照、`per` 重叠（待 DECISION-01）、`roots`/`rootmove` 重跑、第三方 MOD 组合、真实原生窗口交互验收。本次未新增实机测试。
- **第 3 项同容器倾倒校验**：本提案不自动修复；`pour 瓶 into 瓶` 的有限检测/运行期跳过仍是独立待决/待办（若需要，可在批准操作数改动时一并设计）。
- **第 5 项其余 i18n 数据缺口**：用户答复明确了 `category` 与液体成分状态；此前报告的 `NOT_FOR_RESALE` 无 `#非卖品` 标签译名及若干同名特性未映射仍按现状保留，未获指示增删，后续若决定补译按 FIELDS 实际表处理，不阻塞本次。

## 6. 最终校验（含第二轮）

- 归档/只读完整性：19 篇旧文档 + 3 张配图共 22 个文件哈希逐一等于移动前原件；`git status` 对这 22 个移动识别为 100% 重命名、无内容变更；移动由 `git mv` 完成，未绕过只读约束。`MEMO.md` 本 agent 两轮均未写入：首轮前后为原空文件；第二轮最终校验时它是外部修改后的 664 字节版本（mtime 10:56:03），未回滚、未纳入整理产物。
- `CUSTOM_UI_API.md`：首轮整文件与原件同哈希；第二轮标题后新增局限前言、正文保持原样，剥离新增前言后哈希与原件 `1cc57eab6f8ed88f…` 相同（已复验 true；当前整文件哈希为 `1bf2c71b9baaed49…`，变化仅来自前言）。
- 变更范围（两轮累计）：`README.md`、`docs/` 下新增/更新文档、归档移动，以及第二轮按要求修订的 `tools/Dump/README.md`。`src/`、`tests/`、`mod/`、manifest、`.gitignore` 无改动；未改任何代码或工具二进制，测试/构建产物在忽略目录，不纳入交付。
- 文档质量：现行 README、docs 根下 Markdown、归档索引及修订后的 `tools/Dump/README.md` 的相对文件链接复跑检查 **165 项、0 缺失**；归档原文旧链接限制已披露。新增 TODO、报告中的决定/待办与专题文档口径一致。
- 功能验证：仍为首轮同一源码基线的实测——Core 66/66；当前源码 dev 全量游戏自检 100/100/0；`Player.log`/bridge/只读查询与源码结论一致；游戏/存档/安装物恢复完成。第二轮纯文档修改未改动可执行代码，因此未无故重跑可能改动测试档的游戏套件。

> 本报告是整理时的快照；后续代码行为若变化，应更新对应现行专题文档、TESTING 与 TODO 的状态，并把已解决项标为关闭，而不是修改 `docs/归档/` 里的历史原件。
