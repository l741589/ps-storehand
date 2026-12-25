# 脚本管理器与脚本存储（现行实现）

> **状态**：现行实现说明，2026-12-20 按 17:18 回归版本更新，合并并取代归档中的 `SCRIPT_MANAGER_DESIGN.md`。
> 旧稿 v1.8 的存储契约大部分仍成立，但其中有早期 UI/诊断/回滚叙述已与当前代码不一致；以本文和源码为准。
> 源码入口：`src/Storehand.Game/Menu/{ScriptMenuWindow,ItemInsertion,KeyBindHook,WindowPlacement,MenuText}.cs`、
> `src/Storehand.Game/Scripts/{ScriptStore,ScriptRuntime,ScriptLoader}.cs`、`src/Storehand.Game/{StorehandDriver,StorehandMod,SaveGamePatch}.cs`；
> 配置 `mod/manifest*.xml`、`mod/scripts/*.pssh`。

## 1. 入口与界面

- 正式名 **脚本管理器 / Script Manager**，用游戏原生 CustomUI（`CustomUIManager`/`CustomUIBuilder`）建窗，不用 IMGUI。游戏内 HUD 走 `LAYER_PAPER` + `Style.Meta`；通用 CustomUI 用法见 [CUSTOM_UI_API.md](CUSTOM_UI_API.md)。
- 打开快捷键注册到游戏原生 `KeyBindHelper`，id `storehand.script_manager`，默认 `I`（若被保留自动选备用 F9/F10/F11/F7/J），可在游戏按键设置改绑。标题显示当前绑定。菜单编辑器聚焦、对话框打开、游戏选中的 TMP 或 Unity 输入框聚焦，或游戏抑制热键时，管理器快捷键均不触发。
- 主窗口宽约 980、高约 600：左栏顶部一排图标从左到右为加号（新建）、环形箭头（刷新）、清单（全部脚本加载状态），悬停显示对应文字，下方是脚本列表；右栏多行编辑器 + 工具栏 + 一行状态。脚本列表按名称排序；标头禁用的脚本显示为灰色但仍可选、编辑、测试。窗口不暂停游戏；拖动/关闭等为原生行为。
- 窗口位置持久化到 `ModData/storehand/ui/window.native.json`（不是旧版 `ui/window.json`），成功关闭时保存；恢复位置和窗口显示期间按父画布可用范围修正位置，空间不足时等比缩小。

### 1.1 操作与真实边界

| 操作 | 实际行为 |
|---|---|
| 新建 | 始终可点。弹窗输入脚本名，校验文件名规则（不含扩展名/非法字符；重名或非法时显示错误），创建时写入当前界面的规范语言码（例如 `-- lang: ptBR`）并立即载入。若生成 `-- lang: tr`，需暂改为[脚本支持的语言码](SCRIPT_LANGUAGE.md#21-文件标头)。名称校验、重名和写入失败提示跟随界面语言。 |
| 切换脚本/关闭菜单 | 先把未落盘的编辑草稿写入运行时目录。每 0.25 秒左右自动写运行时；切换/关闭/测试/游戏保存前会把内存草稿落盘，不丢编辑。没有保存按钮、脏标记或未保存切换确认。**刷新是例外**：它会重读磁盘并放弃未落盘草稿。 |
| 刷新 | 从运行时目录重新读取文件，**静默放弃内存里尚未落盘的草稿**，然后重载脚本运行时；没有同名导入覆盖确认框。 |
| 测试 | 先把当前草稿落盘并重载全部脚本；测试前收集当前脚本的编译错误，若有则只弹错误对话框（列出错误，带“复制错误信息”按钮）且不触发；无错误时调用 `TriggerTestEvent(当前脚本名)` 一次并显示执行块数/搬动件数。只触发当前脚本中监听 `test` 的块；不存档、不写快照。按含扩展名的完整文件名精确筛选。 |
| 启用/禁用 | 工具栏“禁用/启用”按当前文本切换 `-- disabled: true`，立即写运行时目录并重载。重新加载后只有产出 `test` 钩子的块保留测试能力，其余块不订阅、不执行；脚本仍编译检查。 |
| 删除 | 有确认弹窗；无选中时静默无操作。 |
| 导出运行时图 | 仅 dev 构建显示；写 `Mods/Storehand/graphdump.json` 供 roottree 精确 tab 图使用，玩家构建不编译此按钮/相关功能。 |
| 状态栏 | 只有一条约 44px 高的文本，显示最后一次操作的结果（就绪/刷新/测试块数与搬动量/写入错误等）。 |
| 全部脚本加载状态 | 显示所有脚本上次加载的结果、错误总数、各文件状态及错误行列。不会重新编译或执行当前草稿。 |

Esc 每帧检查，优先取消当前对话框，无对话框时关闭管理器。插入选择器仍支持右键取消。

### 1.2 插入物品

“插入物品”按 JSON 复合类型的定义顺序列出有值的成员。默认成员只显示简写（如 `gun:accuracy=80`），其余使用完整成员路径（如 `gun:accuracy.base=60`）。复合类型不生成 `has` 选项。

- 先在编辑器放好光标，再点“插入物品”。编辑器焦点被记录；悬浮选择器出现时隐藏管理器、临时关闭 InputActionManager 并提示操作。左键选择条目/确认，右键或 Esc 取消；选择器显示后点击外部非条目不会取消（没有编辑器失焦自动取消逻辑）。
- 核心名单选：列出 UID（如 `` `2865` ``，本存档活实例）、内部 id、标头各语言的可用译名，同名去重；玩家改名时用改名代替译名。选择“（无）”表示不插入核心。
- 右侧附加名语言页切换附加项名称语言（括号统计当前页已选数量）；默认跟随标头首选语言，`ja` 等按游戏代码。切换语言保留选择。TYPE（`@`）、已启用 TAG（`#`）、当前可见 Feature（`[...]`）可多选；Feature 只列可见状态，内部名页用稳定类别/状态 ID（如 `feature.CATEGORY_SHABBY=shabby`），水质用稳定本地化键，自由文本只在游戏语言页显示。多选 TYPE/TAG 紧贴、Feature 合并进一对方括号（逗号=同时满足）；名称含空格/特殊字符自动加引号。
- 物品专属标量可插入限定名等值条件，Percent 用原量。Set 按成员提供 has 条件。内部名页使用原始键，译名页仅列出可唯一绑定的字段。`plant:traits` 和 `recipe:ingredients` 按当前物品的有效键提供 `has`、等级或数量等值条件。配方还提供 `.in_uses`，同一材料混用不同单位时只提供 `has`。译名无法反查回原键时保留原始 ID。
- 底部预览显示完整插入代码；左键预览项不改变选择，右键点击核心名或已选项可移除。核心为“（无）”且所有附加项清空时原文保持不变、不写空文本。

## 2. 存储契约

所有文件经官方 `ModHelper` mod-data 文件接口（`GetModData/SetModData`、`Read/Write/List/DeleteModDataFile`、字节读写）完成；玩家版 `mod/manifest.xml` 能力为空、**不声明 `files`**、不使用 `System.IO.File` 写存档或 `ZipFile`（用 `ZipArchive` + `MemoryStream`）。`files` 只在 `manifest.dev.xml` 为自检/图导出等 dev 代码声明。

```text
ModData/storehand/
├─ runtime/scripts/<name>.pssh       当前工作副本，扁平文件名、UTF-8 无 BOM
├─ scriptsets/<scriptSetId>.zip      每次游戏存档的只读快照
├─ ui/window.native.json             窗口位置（玩家版也写 modData）
├─ slots/<slot>/scripts/             旧版遗留，仅当前主档无 ID 时一次性迁移读取
└─ probe/ ...                        自检/诊断另用，不是脚本源
```

- 存档的 `modData` 只保存 `scriptSetId`。运行时目录所有存档共用，载入时会被该存档对应快照覆盖；未游戏存档的编辑只是运行时草稿，不写进旧存档快照。
- 快照是单个 zip：`meta.txt`（`id`、`slot`、`day`、`created` 等）+ `scripts/*.pssh`，格式版本 `1`。ID 文件名 `s<slot>_d<day>_<utcstamp>_<nonce>.zip`，各段可变宽（slot/day 不假定固定位数）；载入只认 modData 的 ID，清理按文件名索引并校验 zip 内 meta。单条目读取上限 4 MiB；文件名大小写不敏感、扩展名 `.pssh`、去 BOM、拒绝非法/保留设备名/路径分隔符。
- **载入**：世界载入/新游戏事件先 `ResetForLoad`；首次访问时按当前存档 `scriptSetId` 读快照，校验后覆盖运行时目录并载入内存；快照不可读则警告并清空运行时。旧 `slots/<slot>/scripts/` 只在当前活跃主档没有 `scriptSetId` 时迁移一次；历史档（有独立 `saveFile`）无 ID 时不读旧 slot 目录。v1.7 目录式快照若存在不自动迁移/读取。
- **保存提交**：`PlayerStore.SaveGame` 的 Harmony Prefix（`SaveGamePatch`，由游戏载入器应用，不在代码里 `PatchAll`）调用 `ScriptStore.CommitForSave()`。它先把内存文本刷到运行时，再**无论脚本是否改动都生成新唯一 ID**（避免历史档与新当前档共享可变 zip），构建 zip 写 `scriptsets/<id>.zip`，最后把新 id 写 `modData.scriptSetId`。快照写/读失败会告警并尽量保留旧 ID；已存在的快照创建后不再修改。
- **清理**：`OnWakingUpLate`（存档完成、游戏按 SaveHistoryDays 裁剪历史之后）调用 `CleanupAfterSave`。只扫描当前 slot 的快照，按新→旧排序；`N = EmporiumOption.SaveHistoryDays`（读取失败回退 3，下限 1），保守窗口 `keep = 2N`。`i < keep` 或 `最新 day − 该快照 day ≤ keep` 的保留；当前 id 永不删；真正删除前核对 zip 的 meta 与文件名一致，只通过 `ModHelper.DeleteModDataFile` 删当前档旧快照，不触碰其他槽、运行时或玩家文件。
- **保存提交路径（已确认以当前实现为准）**：快照提交走 `SavePatchApplied` 标记控制的 Harmony `PlayerStore.SaveGame` Prefix。`StorehandMod.OnEnable` 把 `SavePatchApplied=true`，`OnGameEvent` 只有在 `!SavePatchApplied` 时才在 `OnGoingSleepLate` 调 `CommitForSave`；因此 MOD 正常启用时提交只走 Prefix，旧的 `OnGoingSleepLate` 分支不会执行。旧设计“Harmony 不可用仍有 `OnGoingSleepLate` 兜底”的描述与当前代码不符；当前约定不把该分支当备用提交路径，也不需要为它安排修复。
- **开发版例外**：`src/Storehand.Game/Storehand.Game.csproj` 的 `StorehandDevBuild` 默认 `true`，会编入自检/请求轮询/图导出；dev 每次 `ScriptLoader.CheckAll()` / `ScriptRuntime.Reload()` 时 `SeedDevScripts` 只把 `Mods/Storehand/scripts/*.pssh` 中**缺少**的夹具复制到运行时，不覆盖已有同名脚本；删掉的夹具会在之后的重新加载再次补回，不只发生在启动瞬间。玩家版不包含这段播种代码、发布部署会移除 dev 脚本与请求文件；`mod/scripts/` 只是 dev 夹具，不是玩家脚本来源。
- 发布必须用 `deploy.ps1`（默认玩家版）或显式 `-p:StorehandDevBuild=false`，避免把自检/请求/图导出混进玩家包；当前 `mod/manifest.xml` 已是空能力玩家清单。

## 3. 编译诊断与运行态

“全部脚本加载状态”展示上次编译的结果，打开面板不会重新编译或执行脚本。修改后若只想检查语法，先等待草稿写入，再刷新并查看加载状态。刷新会从运行时副本重读脚本。

例如同时存在 `a.pssh` 和 `ab.pssh`，后者有错时，汇总仍列出其错误，但测试 `a` 不受影响。错误位置 `L12:7` 表示第 12 行第 7 列。

- 管理器测试/刷新/启用切换/新建/删除等触发 `ScriptRuntime.Reload`：重新读场景别名与全部脚本，逐文件编译。**任一文件编译失败则该文件所有块不加载**；其他成功文件可加载。编译结果保存在 `LastResults`，可通过“全部脚本加载状态”查看。
- 已加载块按 `Hooks` 分派；`test` 只发给指定脚本名且只执行一次该脚本所有 `test` 块（每块一次）。编译入口捕获语句异常后只结束该块本次执行并记日志。若异常传到 `ScriptRuntime.RunOne`，该块会加入会话级禁用集合，直至重新加载。无持久化“已崩溃禁用”标志。
- 脚本管理器只操作当前 `ModData/storehand/runtime/scripts`；读取/写入/删除都走 `ScriptStore`，不直接读写游戏存档 zip。游戏存档本身由官方流程打包 modData；MOD 只准备脚本快照并设置当前 `scriptSetId`。

## 4. 与旧设计稿的差异索引

原 `SCRIPT_MANAGER_DESIGN.md` v1.8 中仍有效的思想（运行时副本 + 保存时 zip + 保守清理、无需 `files`、无保存按钮）已并入本文；与源码不一致的旧叙述（保存后诊断列表、玩家清单仍声明 `files`、回退事件有效、错误弹窗标题带数量/最多前三条、旧 `window.json` 等）不再重复为规范。逐项对照和影响见 [DOC_CLEANUP_REPORT.md](DOC_CLEANUP_REPORT.md)。
