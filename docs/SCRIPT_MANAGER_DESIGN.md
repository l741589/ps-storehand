# 脚本管理器（Script Manager）设计方案 v1.7

> **状态（2026-12-13）**：
> - 窗口布局、侧栏、编辑器、弹窗等 UI 已实现并实机验证；
> - 存储方案 **v1.7（运行时目录 + 存档快照）** 已定方向，**尚未改代码**；
> - 旧快照目录的清理策略**未定**，见 §12 开放问题。
>
> **命名**：正式名称为 **脚本管理器 / Script Manager**。设计期间曾用名“I 菜单”，
> 因打开快捷键可改绑，该叫法已废弃；文档文件名同步改为 `SCRIPT_MANAGER_DESIGN.md`。
>
> 日期：2026-12-13（v1.6：2026-12-12）
> 相关文档：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)、[DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)、[PROVIDER_SPEC.md](PROVIDER_SPEC.md)

---

## 0. 本轮结论

| 项 | 结论 |
|---|---|
| 存储方案 | **v1.7**：运行时工作副本 `ModData/storehand/runtime/scripts/` + 每次存档快照 `ModData/storehand/scriptsets/<scriptSetId>/scripts/`；`scriptSetId` 存进 `modData` |
| 存档隔离 | 每次游戏存档生成新 `scriptSetId`；旧当前档旋转成历史档时保留旧 ID，因此每个存档文件各自指向自己的快照 |
| 文件访问 | 使用官方 `ModHelper` 免能力文件方法；**不使用 `SaveFiles` / `System.IO` / 不新增 `files` 能力** |
| 全局脚本目录 | **不读**；`Mods/Storehand/scripts/` 不再是游戏内脚本来源 |
| 跨存档分享 | 玩家把 `.pssh` 复制进运行时目录，游戏内点“刷新”导入；下次游戏存档时生成新快照 |
| 同名优先级 | 不存在（没有全局目录参与） |
| 编码 | 读兼容 UTF-8 BOM；写 UTF-8 无 BOM |
| 外部变化 | 不自动监听；提供“刷新”按钮 |
| 编译消息 | 默认英文；内置中文；其他语言留注册口 |
| `test` | 只对当前脚本发送；同一脚本内所有绑 `test` 的块各执行一次；`pssh test <脚本名>` 只针对指定脚本，不广播 |
| 测试按钮 | 直接编译当前内存/运行时代码后测试；**不再自动保存** |
| 新建文件 | 自带 `-- lang: <zh/en>` 头 |
| 删除 | 二次确认 |
| 保存按钮 | **取消**；页面上不再有“保存”概念，只有游戏存档才是真正保存 |
| 未保存切换 | **不再弹窗**；编辑自动写入运行时目录，切换/关闭/刷新都不丢 |
| 快照清理 | **本期不做**；旧 `scriptsets/<id>/` 会累积，清理方案待定（§12） |
| 窗口 | 标题栏可拖动；位置持久化；跑出屏幕后自动夹回可拖动区域 |
| 名称 | **脚本管理器 / Script Manager**；不再用快捷键命名 |
| 打开快捷键 | 游戏原生可改绑按键；默认 `I`，可在游戏按键设置中修改 |
| F8 | 本期不做；玩家 DLL 不引用 Quantum Console |
| 游戏操作 | 禁止启停/点击游戏；只允许探测 |

**D21=A 已确认**：玩家构建拆掉开发自检/请求/报告代码，manifest 不声明 `files`。

---

## 1. 需求

### 1.1 必须满足

- 脚本管理器给**玩家**用，管理脚本文件。
- 侧边栏单层列表；允许新增；鼠标操作。
- 右侧纯文本编辑器；允许编辑；不做格式高亮；允许外部编辑后粘贴。
- 键盘编辑；删除 / 测试用鼠标；**没有“保存”按钮**。
- 按钮文本跟随语言，只做中/英；非中文回落英文。
- 脚本名由玩家输入。
- 打开不暂停游戏。
- 脚本管理器不能有开发/作弊功能。
- 脚本编辑自动写入运行时目录；**只有游戏存档才会把运行时目录快照进当前存档**，不读 mod 目录的全局脚本。
- 运行时/快照路径使用官方 ModHelper 文件方法；不直接写任意路径，不新增 `files` 能力。
- 读取兼容 BOM；写无 BOM。
- 提供“刷新”按钮；玩家把外部 `.pssh` 复制进运行时目录后点刷新导入。
- 编译消息默认英文，内置中文，其他语言留口子。
- `test` 只对当前脚本发送；`pssh test` 带脚本名，不广播。
- 新建文件带 `-- lang:` 头。
- 删除二次确认；**不再有未保存切换弹窗**。

### 1.2 不做

- 不做 F8 注册（本期）。
- 不做开发者命令界面（脚本管理器内不出现任何 `pssh` 命令）。
- 不做全局脚本目录读取/合并/优先。
- 不做自动文件监听。
- 不做旧快照自动清理（本期；方案见 §12）。
- 不使用 `SaveFiles`、不枚举游戏存档目录、不新增 `files` 能力。
- 不做语法高亮、文件夹、标签、搜索、重命名。
- 不暂停游戏，不改 `Time.timeScale`。
- 不做中英文以外的 UI 翻译（编译消息保留扩展口）。

---

## 2. 存储：运行时工作副本 + 存档快照（v1.7）

### 2.0 为什么换掉 S1-M

v1.6 的 S1-M 按 `saveSlotId` 把脚本放在
`ModData/storehand/slots/<saveSlotId>/scripts/`。游戏的一个 slot 下同时存在
当前档和多个历史档，它们共用这个目录，所以同 slot 的不同存档会串脚本。

不能直接用 `runID`（一局一个，同局历史档共享）或存档文件名（无法零能力枚举/预测，
且会随历史旋转变化）。v1.7 改为：

- **运行时目录**：玩家编辑和外部导入的工作副本；
- **存档快照**：每次游戏存档时，把运行时目录复制到一份新的、由 MOD 自己命名的快照；
- **间接层**：存档文件只通过 `modData` 记住当前快照的 `scriptSetId`。

### 2.1 官方依据

官方模组指南（开发者审阅）：
[ModdingGuide.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/f1ec77b3021af7124d01478aae58e7a754d43609/ModdingGuide.zh-CN.md)。

本方案只使用以下免能力 API：

- `ModHelper.SetModData` / `GetModData`：把 `scriptSetId` 存进当前存档文件；
- `ModHelper.ListModDataFiles` / `ReadModDataFileText` / `WriteModDataFileText` /
  `DeleteModDataFile` / `ModDataFileExists`：读写运行时目录和快照目录；
- `ModHelper.GetModDataFolder("storehand")`：给玩家显示目录。

明确不使用：

- `SaveFiles` 的任何方法都是 `[ModRestricted]`，调用会被扫描器按 `files` 能力处理；
- 不使用 `System.IO` / 不访问游戏存档目录，因此玩家版 manifest 仍不声明 `files`。

### 2.2 目录布局

```text
persistentDataPath/ModData/storehand/
  runtime/
    scripts/
      daily.pssh
      selftest.pssh

  scriptsets/
    <scriptSetId>/
      scripts/
        daily.pssh
        selftest.pssh
```

- `runtime/scripts/`：**全局共用一个**工作副本。编辑自动写这里；玩家把外部脚本复制到这里后点“刷新”导入。
- `scriptsets/<id>/scripts/`：某个存档的快照；创建后不修改（除非玩家手动改，游戏不会写）。
- 存档文件里的 `modData`：

```text
storehand:scriptSetId = "<scriptSetId>"
```

- `scriptSetId` 由 MOD 生成，建议 `yyyyMMdd-HHmmss-<4位十六进制>` 或 GUID；文件名安全、唯一即可。
- **每次游戏存档生成新的 ID**；不按 slot、不按 runID、不按存档文件名。
- 没有 `scriptSetId` 的存档（新游戏初始档、旧版本存档）视为“无快照”。
- 旧快照不自动清理；`scriptsets/` 会随存档次数累积，清理方案见 §12。

本机实际路径（2026-12-13）：

```text
C:\Users\Administrator\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\storehand\
```

### 2.3 两个目录的职责

| 目录 | 角色 | 谁写 | 载入时 |
|---|---|---|---|
| `runtime/scripts/` | 工作副本 / 导入区 | 编辑器自动写；玩家外部复制 | 被当前存档的快照**覆盖** |
| `scriptsets/<id>/scripts/` | 某个存档的不可变快照 | 只在游戏存档时由 MOD 写 | 作为来源，不直接给编辑器用 |

- 运行时目录**不是存档数据**；载入任何存档时它都会被该存档的快照覆盖。
- 载入时必须是**覆盖**，不能合并，否则会把上一个存档的脚本带进来。
- 玩家在运行时目录里改过但还没游戏存档的内容，载入存档时会丢；这对应“只有游戏存档才是真正的保存”。

### 2.4 生命周期

#### 载入存档

1. `OnGameLoadedInit` 只设置“需要重新载入”标记（此时 `PlayerStore` 还没读完）；
2. 第一次访问 `ScriptStore`（通常在 `WorldReady` 后的 `ScriptRuntime.Load`）时：
   - 读 `ModHelper.GetModData("storehand", "scriptSetId", "")`；
   - 有 ID 且快照存在：清空运行时目录，把 `scriptsets/<id>/scripts/` 复制到 `runtime/scripts/`；
   - 有 ID 但快照不存在：运行时目录清空，记警告；
   - 无 ID：
     - 当前档（`NewGameData.saveFile` 为空）：可从旧 `slots/<slot>/scripts/` 导入一次到运行时；
     - 历史档（`NewGameData.saveFile` 非空）：运行时目录清空，不读旧 slot 目录（避免再次串档）；
3. `ScriptRuntime.Load` 从运行时目录列出并编译脚本。

#### 编辑

- 编辑器改内存；短 debounce 后自动写 `runtime/scripts/<name>.pssh`；
- 没有“保存”按钮、没有 `*` 脏标记、没有保存/放弃弹窗；
- 切换脚本、关闭菜单都不丢；运行时目录就是当前草稿；
- 只在文本实际变化后写，不做定时全量写，避免外部导入被旧内存覆盖。

#### 游戏存档

存档入口是睡觉后的 `EndOfDayUIManager`，时序已核实：

```text
PlayerStore.EndNight()
  -> FireOnGoingSleepEarly
  -> FireOnGoingSleepLate        ← MOD 在这里提交
EndOfDayUIManager 闭包
  -> PlayerStore.SaveGame()
```

`OnGoingSleepLate` 时执行：

1. 把运行时目录 flush 到磁盘；
2. 生成新 `scriptSetId`；
3. 把 `runtime/scripts/` 完整复制到 `scriptsets/<newId>/scripts/`；
4. `ModHelper.SetModData("storehand", "scriptSetId", newId)`；
5. 随后 `SaveGame()`：

   - 旧的当前档（里面是旧 ID）被旋转成历史档 → 继续指向旧快照；
   - 新的当前档写入新 ID → 指向新快照。

即使脚本没有改动，也必须生成新 ID；否则旧历史档和新当前档会共享同一个快照，之后编辑当前档时会污染历史档。

#### 载入历史档后继续游玩

- 历史档文件里的 ID 不变，仍指向旧快照；
- 从它继续游玩并游戏存档时，新当前档获得新 ID；旧历史档保持只读。
- 分支之间的脚本互不影响。

#### 导入 / 跨存档分享

1. 玩家把 `.pssh` 复制到 `runtime/scripts/`；
2. 游戏内点“刷新”；
3. `ScriptStore` 重新读运行时目录，重建列表和内存；
4. 下次游戏存档时，运行时目录被快照成新 ID。

玩家不需要知道 `scriptSetId`，也不需要操作 `scriptsets/`。跨玩家分享就是发 `.pssh` 文件；
跨存档分享就是“复制到运行时目录 → 刷新 → 游戏存档”。

### 2.5 文件操作

| 操作 | API | 需要 `files` 吗 |
|---|---|---|
| 读当前快照 ID | `ModHelper.GetModData("storehand", "scriptSetId", "")` | 否 |
| 写当前快照 ID | `ModHelper.SetModData("storehand", "scriptSetId", id)` | 否 |
| 列运行时脚本 | `ListModDataFiles("storehand")`，过滤 `runtime/scripts/` | 否 |
| 读/写/删运行时脚本 | `Read/Write/DeleteModDataFile` | 否 |
| 创建快照 | 列 `runtime/scripts/`，逐个 `Read` → `Write` 到 `scriptsets/<id>/scripts/` | 否 |
| 载入快照 | 列 `scriptsets/<id>/scripts/`，清空并写运行时目录 | 否 |
| 显示目录 | `GetModDataFolder("storehand")` | 否 |

- 所有路径用 `/` 相对路径拼接；只接受 `runtime/` 与 `scriptsets/` 下的路径。
- `DeleteModDataFile` 只能逐个文件删除；没有目录删除 API，空目录可能残留（不影响功能）。
- 快照复制/运行时覆盖失败时：保留内存内容，显示错误，不假装成功。

### 2.6 编码与文件规则

- 读取兼容 UTF-8 BOM；进入编辑器前剥掉 BOM。
- 写入 UTF-8 无 BOM；保留玩家换行，不主动改写。
- 只管理 `.pssh`，扁平目录，不支持子目录。
- 文件名由玩家输入；自动补 `.pssh`；最多 64 字符。
- 拒绝路径分隔符、`..`、以点开头、Windows 非法字符、保留设备名。
- 同名：运行时目录内拒绝新建；导入时同名需确认覆盖/改名。
- 排序：脚本名字典序（ordinal）。
- 删除：二次确认；只删运行时目录文件；快照不动。下次游戏存档时新快照自然不含它。

### 2.7 迁移与旧数据

- v1.6 的 `slots/<saveSlotId>/scripts/` 只作为**旧数据**保留，不再直接参与新逻辑。
- 当前档首次载入且没有 `scriptSetId` 时，可以把旧 slot 目录导入运行时目录一次；
  历史档不自动导入，避免把当前 slot 的脚本复制进每个旧档。
- `Mods/Storehand/scripts/` 仍不参与游戏内读取；开发构建的示例播种逻辑除外。
- 旧快照目录不自动删除。

### 2.8 非目标与已知限制

- **不做快照清理**：旧 `scriptsets/<id>/` 会累积；清理需要知道哪些存档文件还存在，
  而零能力下没有合法的存档枚举接口，见 §12。
- 不自动监听文件系统；外部改动必须点“刷新”。
- 存档失败时可能留下孤儿快照（新 ID/目录已写、`.es3` 未写成）；无清理机制下接受。
- 不用 `SaveFiles`、不用 `files` 能力、不直接访问游戏存档目录。

---

## 3. 脚本管理器

### 3.1 布局

```
┌──────────────────────────────────────────────────────────────┐
│  店伙计 · 脚本管理器                                   ×     │
│  当前存档的 .pssh 脚本（编辑自动写入运行时目录）              │
├────────────────────┬─────────────────────────────────────────┤
│ [+ 新建] [刷新]    │  日常补货                               │
│                    │  ┌────────────────────────────────────┐  │
│ 日常补货           │  │ -- lang: zh                        │  │
│ 清仓               │  │ after shutter_closed do            │  │
│ 示例               │  │     take from front                │  │
│                    │  │     put to hidden                  │  │
│                    │  │ end                                │  │
│                    │  └────────────────────────────────────┘  │
│                    │  [测试]                          [删除] │
│                    │  状态 / 编译诊断 / 脚本数 / 块数        │
└────────────────────┴─────────────────────────────────────────┘
```

- 首次打开居中；之后恢复上次位置（见 §3.7）。
- 标题栏可拖动。
- 左侧：新建、刷新、单层列表；没有来源标签。
- 右侧：脚本名；编辑器；测试/删除；状态区。**没有保存按钮、没有脏标记。**
- 无存档：不显示脚本；新建/删除禁用，提示“请先载入存档”。
- 状态区可显示运行时目录路径（只读文本），方便玩家把 `.pssh` 复制进去后点刷新。

### 3.2 操作

| 操作 | 方式 | 行为 |
|---|---|---|
| 打开 | 打开快捷键（默认 `I`，可改绑） | 按当前存档的 `scriptSetId` 把快照覆盖到运行时目录；恢复上次选择；编译 |
| 关闭 | 打开快捷键 / `Esc` / × | 直接关闭，无保存/放弃弹窗 |
| 选择 | 鼠标点列表 | 直接载入；当前脚本的编辑已自动写入运行时目录 |
| 新建 | 鼠标点“新建” | 输入名称；在运行时目录创建；带 `-- lang:` 头；自动选中 |
| 刷新 | 鼠标点“刷新” | 重新读运行时目录（外部导入入口）；重建列表、重编译；以磁盘为准 |
| 编辑 | 键盘 | 多行纯文本；换行、退格、方向键、复制粘贴；修改自动写运行时目录 |
| 测试 | 鼠标点“测试” | 编译当前内存/运行时脚本；有错弹窗且不触发；无错只对当前脚本发一次 `test`；**不先保存** |
| 删除 | 鼠标点“删除” | 二次确认；删除运行时目录中的当前脚本；快照不动 |

- 新建内容：

  ```text
  -- lang: zh
  ```

  或

  ```text
  -- lang: en
  ```

  - `zh`：游戏 locale 以 `zh` 开头；
  - 其他 locale：`en`；
  - 头之后留一个空行，不写其它内容。

### 3.3 编辑、导入与删除

- 编辑：
  - 修改内存后自动写 `runtime/scripts/<name>.pssh`；
  - 不弹“保存/放弃”，没有“未保存”状态；
  - 切换脚本、关闭菜单都不丢；运行中的脚本编译以内存/运行时为准。
- 导入：
  1. 玩家游戏外把 `.pssh` 复制到 `runtime/scripts/`；
  2. 游戏内点“刷新”；
  3. 重新读运行时目录，重建列表和内存；
  4. 下次游戏存档时生成新快照。
- 载入存档会**覆盖**运行时目录；未游戏存档的编辑/导入内容会丢。这是 v1.7 的明确语义：
  **只有游戏存档才是真正的保存。**
- 删除：
  1. 点删除 → 二次确认弹窗，说明删除哪个脚本；
  2. 弹窗内点“删除”才真正删除；取消不动；
  3. 只删运行时目录文件，`scriptsets/` 中的旧快照不动。
- 删除后重新编译；如果当前选择消失，选第一个或空。

### 3.4 刷新

- 位置：左侧顶部 `[刷新]`。
- 行为：
  1. 以运行时目录为准，重新读取 `runtime/scripts/`；
  2. 重建脚本列表；
  3. 重新编译；更新诊断；
  4. 尽量保持当前选择；
  5. 丢弃编辑器里尚未落盘的短暂内容（自动写入应已覆盖正常编辑；导入时以磁盘文件为准）。
- 用途：外部导入 `.pssh`、手动修改运行时目录后重新加载。
- 不自动监听文件系统；载入存档、刷新、新建、删除、测试后刷新状态。
- 不再有“当前文件脏 → 保存/放弃/取消”的前置流程。

### 3.5 诊断与状态

- 当前脚本错误数/警告数 + 前 2–3 条；
- 全部脚本数、已加载块数；
- 最近操作结果（已删除/已刷新/测试执行 N 块、搬动 M 件）；
- 错误红色、成功绿色、普通灰色；
- 状态区可显示运行时目录路径：
  `ModHelper.GetModDataFolder("storehand") + "/runtime/scripts"`；
- 编译消息按 §5 本地化。

### 3.6 焦点、输入与不暂停

- 打开快捷键（默认 `I`，可在游戏按键设置中改绑）打开；编辑器聚焦时该快捷键是普通字符，不关闭。
- 游戏输入框聚焦时，该快捷键不打开菜单。
- `Esc`：对话框 → 关闭对话框；编辑器 → 取消焦点；否则直接关闭菜单（无脏检查）。
- 不修改 `Time.timeScale`；不暂停游戏。
- 已知限制：CustomUI/TMP 输入框无法在游戏 `Update` 前吞掉所有按键；游戏可能收到其它按键。
  本期接受，打开快捷键做焦点保护。
- 输入法不作为方案依赖：能键盘输入/系统粘贴即可；中文 IME 不阻塞，
  必要时玩家外部编辑后粘贴。

### 3.7 窗口拖动与位置持久化

- **拖动**：鼠标按住标题栏（关闭按钮以外的区域）拖动窗口；拖动事件由 `UIDragHandler` 处理。
  与其他菜单鼠标操作一样，不暂停游戏，不保证游戏世界完全收不到鼠标事件（见 §3.6）。
- **位置持久化**：
  - 只持久化窗口左上角 `(x, y)`，窗口大小仍由分辨率缩放决定；
  - 存储位置：`ModData/storehand/ui/window.json`（模组级 UI 偏好，跨存档共享；
    走 `ModHelper` 免能力文件方法，不依赖 `files`）；
  - 保存时机：拖动结束（MouseUp）以及关闭菜单时；
  - 载入时机：菜单创建/打开时；文件缺失或损坏则居中。
- **跑出屏幕的自动夹回**：
  - 恢复位置或分辨率变化后，必须保证标题栏至少有一部分在屏幕内，
    用户还能继续拖动；
  - 不要求窗口完整回到屏幕内（允许一部分在屏幕外）；
  - 建议夹取规则：至少在水平方向保留约 80px、垂直方向保留完整标题栏高度，
    使标题栏可抓取；窗口完全在屏幕外时移回最近边缘；
  - 拖动过程中允许越界，MouseUp 后夹回可拖动区域。
- 多显示器游戏窗口：以游戏窗口坐标系 `Screen.width/height` 为准；
  不跨物理显示器保存绝对桌面坐标。

### 3.8 本地化

- UI 语言：游戏 locale 以 `zh` 开头 → 中文；其它 → 英文。
- 按钮、标题、对话框、状态、校验错误走 zh/en 文案。
- 脚本名、脚本内容不翻译。
- 编译消息按 §5 单独本地化。

---

### 3.9 打开快捷键与改绑

- 菜单名称固定为 **脚本管理器 / Script Manager**；不要按快捷键叫它。
- 快捷键必须接游戏自己的按键系统，不能硬编码 `Input.GetKeyDown(KeyCode.I)`。
- 注册方式（P0 先验证）：
  - 使用游戏 `KeyBindHelper` 增加一个绑定；
  - id：`storehand.script_manager`；
  - 默认键：`I`（P0 需确认 `I` 未被游戏保留；若被占用，选一个空闲默认键并记录）；
  - 显示名：本地的“打开脚本管理器” / “Open Script Manager”；
  - 绑定加入 `KeyBindHelper.Bindings`，让游戏按键设置界面能显示并改绑；
  - 菜单打开判定用 `KeyBindHelper.GetKeyDown("storehand.script_manager")`；
  - 菜单底部显示当前键名：`KeyBindHelper.KeyName(KeyBindHelper.Get(id))`；
  - 改绑捕获期间用 `KeyBindHelper.IsCapturing` / `SuppressHotkeys` 防止误开菜单；
  - 按键持久化由 `KeyBindHelper` 自己的存档完成，不额外写文件。
- 若 P0 发现 `KeyBindHelper` 不能安全加入新绑定或不会显示在按键设置里：
  - 不静默硬编码；回到设计会话确认替代方案（例如模组配置键位 + 说明无法进原生改绑 UI）。
- 文档中涉及“打开/关闭”的地方统一写“打开快捷键”，默认值只在括号里注明，不作为名称。

---

## 4. `test` 事件

### 4.1 语义

- 事件名 `test`，mod 自定义，不是原生 `ModHook`。
- **只对当前脚本发送**。
- 所有时机词接受，且全部映射到同一内部派发名：

| 写法 | 一次测试执行次数 |
|---|---|
| `on test` | 1 |
| `before test` | 1 |
| `after test` | 1 |
| `very_before test` | 1 |
| `very_after test` | 1 |
| `init test` | 1 |

- 重复绑定（`on test, test`）在绑定层去重。
- **同一脚本内多个 `test` 块：每个块都收到一次，全部各执行一次**；
  这就是“一个事件被该脚本的每个绑定块各处理一次”，与其他事件的行为一致。
- 不跨脚本。

### 4.2 脚本身份

- 脚本名（不含 `.pssh`）即身份。
- 运行时的块记录来源脚本名；测试过滤用这个身份。
- 当前存档的脚本集合来自 `runtime/scripts/`；快照只用于载入时覆盖运行时，不直接参与身份比较。
- 已无“全局/存档同名覆盖”。

### 4.3 测试按钮流程

1. 不保存、不写快照；直接以当前内存/运行时脚本为准；
2. 重新编译所有脚本；
3. 当前文件有编译错误 → **不触发**，弹出明确提示：
   - 标题：“无法测试：当前脚本有 N 个错误”；
   - 正文前 1–3 条错误（行号 + 消息）；
   - 按钮“知道了”；
   - 同时右侧诊断区保持红色错误列表。
4. 无错误 → 调用一次 `TriggerTestEvent(scriptName)`；
5. 状态显示执行块数、搬动件数；没有块监听 `test` 时明确提示。

### 4.4 与 F8 的关系（本期不实现）

- 未来 `pssh test <脚本名>`：只触发指定脚本；不传参数报错，不广播。
- 本期 F8 不做，脚本管理器测试按钮是唯一入口。

### 4.5 验收

- 6 个时机词可编译；`on test` 只登记 1 个钩子。
- 两个脚本都有 `on test` 时，测试 A 只执行 A 的块。
- **同一脚本内有 3 个 `on test` 块时，一次点击使这 3 个块各执行一次**。
- 一次点击只派发一次。
- 测试前不要求保存；有错误时弹窗且不触发。

---

## 5. 编译消息本地化

### 5.1 目标

- 默认英文；内置中文；其他语言留口子。
- 覆盖词法/语法/编译/加载期诊断；运行期/UI 状态尽量复用。

### 5.2 结构

- `Diagnostic` 增加：
  - `Code`：稳定消息键，如 `compile.unknown_event`；
  - `Args`：格式化参数（事件名、候选列表等）；
  - `Fallback`：英文兜底文本。
- `MessageCatalog`（Core，纯 .NET）：
  - 内置英文表（默认）；
  - 内置中文表；
  - `RegisterLocale(locale, table)` 扩展口；
  - `Format(code, args, locale)`：缺表/缺键回落英文，再回落 `Fallback`。
- UI 按当前语言渲染诊断；日志默认英文。
- 第三方 provider 可用已知键 + 参数，或提供自定义 fallback 文本；
  未来可加载 `localization/<locale>.json`（只留口子，不做其他语言内容）。

### 5.3 语言选择

- 游戏 locale `zh*` → 中文表；
- 其他 → 英文；
- 注册了对应 locale 的表则使用（未来）；
- 缺表 → 英文。

### 5.4 风险

- 当前诊断点约 30 处；改造要把中文硬编码换成键 + 参数。
- 现有测试断言中文消息，需要同步改成断言 `Code` 或英文文本。
- 候选列表作为参数，不翻译。

---

## 6. 玩家侧架构（概念层）

| 组件 | 职责 |
|---|---|
| `ScriptMenuWindow` | 脚本管理器布局、焦点、对话框、按钮、状态 |
| `ScriptFileStore` | 存档侧 slot 路径、列表、读写、删除、BOM、名称校验、ModHelper 封装 |
| `ScriptSaveSlot` | `PlayerStore.saveSlotId` + `Application.persistentDataPath`；无存档/切档 |
| `MenuText` | UI zh/en 文案与语言判定 |
| `MessageCatalog` | 编译消息英文默认 + 中文 + 扩展注册 |
| `ScriptRuntime` | 从存档侧加载有效脚本、按脚本过滤 `test`、最近编译结果 |
| `Compiler` / `EventTable` | `test` 事件：6 个时机词 → 同一内部钩子 |
| `StorehandDriver` | 打开快捷键、菜单开关、不暂停、存档载入后重载脚本 |
| 旧 `ConsoleWindow` | 从 I 入口移除；开发者命令本期不暴露 |

- 无 UI 资源；使用游戏原生 CustomUI，不再使用 IMGUI。
- 字体：游戏原生 TMP 字体/回退。
- 文件操作全部走 `ModHelper`；不做每帧 IO。

### 6.1 `ScriptLoader` 的改动方向

- 不再扫描 `Mods/Storehand/scripts/*.pssh`（开发构建的示例播种除外）。
- 通过 `ScriptStore.ListScriptNames()` 列出运行时 `runtime/scripts/` 下的 `.pssh`，
  再用 `Read` 读取；载入存档时运行时目录已经由当前快照覆盖。
- 没有存档时返回空结果，不抛异常。
- 文件名（相对路径最后一段）作为 `CompileResult.File.Path`，保证 `test` 按脚本过滤。
- 开发自检依赖脚本的用例需要改成在运行时目录创建测试脚本；
  或者只在开发构建中保留测试脚本通道。

---

## 7. 存档切换与生命周期

- 当前存档的脚本集合由存档内 `modData.scriptSetId` 决定，不再只看 `saveSlotId`。
- 载入存档（当前档或历史档）时，`ScriptStore` 必须：
  - 重置内存缓存；
  - 按该存档自己的 `scriptSetId` 把快照覆盖到 `runtime/scripts/`；
  - 无 ID 的当前档可从旧 `slots/<slot>/scripts/` 迁移一次；无 ID 的历史档不读旧 slot 目录。
- 切换存档后，旧存档的脚本不能混入新存档；运行时目录是共享的，因此必须在载入时覆盖。
- 无存档：只显示提示；不读任何脚本。
- 存档被删除/移动：`scriptsets/<id>` 不自动删除；清理方案见 §12。
- 现有 `Mods/Storehand/scripts/` 不再加载；首次打开菜单提示：
  “如需继续使用旧脚本，请把它们复制到运行时目录（<路径>），然后点刷新”。

---

## 8. F8 开发者控制台（本期不做）

### 8.1 已核实的阻塞

1. 玩家 DLL 直接引用 `QFSW.QC` → 扫描器判定 `reflection-external`，
   MOD 不加载（`trust=Changed`）。
2. 只在主 DLL 放 `[Command]` 特性 → MOD 能加载，但 F8 报
   `Command 'pssh' could not be found`；命令表在 MOD 加载前已生成。
3. MOD 自己调用 `ModLoader.SetDeveloperMode` 会被拒绝。
4. 新本地 MOD 被扫描拒绝后，模组面板没有开发者模式入口。
5. Quantum Console 对 MOD 开放的白名单成员只有界面/日志类，没有命令注册。

### 8.2 本期决定

- **不做 F8 注册**。
- 玩家构建不引用 `QFSW.QC`；脚本管理器移除旧 `pssh` 命令行。
- 开发者命令本期不可用；等 F8 问题有受支持方案后再单独立项。
- 不通过反射、改信任文件、伪装程序集名绕过扫描器。

### 8.3 未来接口

- `pssh test <脚本名>`：只触发指定脚本，不广播。
- 其他命令保持 `pssh` 前缀。

---

## 9. 玩家构建能力（D21=A）

当前 `manifest.xml` 声明了 `files`。脚本管理改成 ModHelper 后，**脚本功能本身
不再需要 `files`**，但现有开发自检代码仍在同一个程序集里使用 `System.IO`：

| 代码 | 用途 | 是否玩家需要 |
|---|---|---|
| `SelfTest.cs` | 游戏内自检、读写报告 | 否（开发用） |
| `Paths` 的 `selftest.request` 方法 | 热重跑自检 | 否（开发用） |
| `StorehandDriver.PollRequest` | 轮询自检请求 | 否（开发用） |
| `DeveloperCommands` | `pssh` 命令实现 | 否（本期无入口） |

### D21 决定：A（拆开发自检）

- **A（已选）：玩家构建拆掉开发自检**
  - 用编译符号或独立开发组件排除 `SelfTest`/`DeveloperCommands`/
    `selftest.request` 轮询；
  - 玩家 `manifest.xml` 改成 `<Capabilities />`；
  - 开发构建保留 `files`，用独立 manifest 或开发部署；
  - 玩家不再看到 `files` 的 Severe 提示。
  - 代价：构建/部署分两种；自检脚本用例要适配。
- **B（未选）**：保留 `files`；实现量小，但玩家仍看到 Severe 提示。

---

## 10. 决策表

| ID | 问题 | 选项 | 建议 | 你的决定 |
|---|---|---|---|---|
| D0 | 存储方案 | S1-M / v1.7 运行时+快照 | **v1.7**：运行时工作副本 + 每存档快照 + `scriptSetId` | 已确认（v1.7） |
| D1 | 存档侧路径 | 按 slot / 按快照 ID | `runtime/scripts/` + `scriptsets/<scriptSetId>/scripts/` | 已确认（v1.7） |
| D2 | 是否读全局目录 | 读 / 不读 | **不读** | 已确认 |
| D3 | 跨存档分享 | 游戏内导出 / 玩家手动复制 | **运行时目录 + 刷新** | 已确认（v1.7） |
| D4 | 同名优先级 | 无 / 有 | **无**（单目录） | 已确认 |
| D5 | 刷新按钮 | 有 / 无 | **有** | 已确认 |
| D6 | 读 BOM / 写无 BOM | 是 / 否 | **是** | 已确认 |
| D7 | 编译消息语言 | 英文默认 + 中文 / 只有中文 | **英文默认 + 中文，留扩展口** | 已确认 |
| D8 | `test` 范围 | 当前脚本 / 全局广播 | **当前脚本** | 已确认 |
| D9 | `pssh test` 参数 | 必填脚本名 / 无参数广播 | **必填，不广播** | 已确认（未来） |
| D10 | 测试自动保存 | 是 / 否 | **否**：直接编译当前内存/运行时代码 | 已确认（v1.7） |
| D11 | 新建文件头 | `-- lang:` / 无 | **有** | 已确认 |
| D12 | 删除确认 | 二次确认 / 直接删 | **二次确认** | 已确认 |
| D13 | 未保存切换 | 弹窗 / 自动写运行时 | **自动写运行时；不再弹窗** | 已确认（v1.7） |
| D14 | F8 | 本期做 / 不做 | **不做** | 已确认 |
| D15 | 有编译错误时测试 | 不触发+弹窗 / 触发其它块 | **不触发 + 明确错误弹窗** | 已确认 |
| D16 | 新建名重名 | 拒绝 / 覆盖 | **拒绝（单目录）** | 已确认 |
| D17 | 脚本管理器技术形态 | IMGUI / 游戏原生 CustomUI | **游戏原生 CustomUI（CustomUIManager/CustomUIBuilder）** | 已实现 |
| D18 | 窗口位置持久化 | 不做 / 做 | **做**：标题栏可拖动；保存位置；越界自动夹回可拖动区域 | 已确认 |
| D19 | 游戏输入 | 不暂停、不吞键 / 暂停 | **不暂停、不吞键** | 已确认 |
| D20 | 开发者命令实现 | 本期保留但不可达 / 移除 | **从 脚本管理器移除；玩家构建不引用 QC** | 已确认 |
| D21 | 玩家构建是否去掉 `files` | 拆开发自检 / 保留 | **拆（A）** | 已确认 |
| D22 | 打开快捷键 | 硬编码 `I` / 游戏原生可改绑 | **原生 `KeyBindHelper`，默认 I，可改绑** | 已确认（P0 验证技术可行性） |
| D23 | 旧快照清理 | 自动清理 / 不清理 | **暂不清理**；零能力下无法枚举存档文件，方案待定（§12） | 待定 |

---

## 11. 实施计划（尚未执行）

### 11.0 文件级清单

> 这里只写“要做什么”，不写实现代码。确认后按顺序执行。

#### A. 存储层（v1.7 修订）

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Scripts/ScriptStore.cs` | **重做**：`runtime/scripts` 工作副本 + `scriptsets/<id>/scripts` 快照；`scriptSetId` 读写；载入时快照覆盖运行时；编辑自动写运行时；`OnGoingSleepLate` 生成新 ID 并复制快照；BOM/名称校验 |
| `src/Storehand.Game/Scripts/ScriptLoader.cs` | **改**：从 `ScriptStore` 列/读运行时脚本；玩家构建去除 `File`/`Directory`（示例播种仅保留在 `#if STOREHAND_DEV_BUILD`） |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | **改**：增加 `LastResults`、`Reload(out results)`；按脚本过滤的 `TriggerTestEvent(scriptName)`；从运行时内存/文件加载 |
| `src/Storehand.Game/StorehandMod.cs` | **改**：`OnGameLoadedInit` 重置脚本缓存；`OnGoingSleepLate` 提交快照（必须在 `SaveGame` 前）；预留 `OnWakingUpLate` 做清理 |
| `src/Storehand.Game/Paths.cs` | **改**：`selftest.request` / 报告方法用 `#if STOREHAND_DEV_BUILD` 包住；玩家构建不引用 `File` |

#### B. 脚本管理器

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Menu/MenuText.cs` | **新增**：zh/en UI 文案；新增 refresh/no_save/folder_hint/test_error 等键 |
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **改**：双栏窗口、列表、编辑器、测试/删除、新建、刷新；**移除保存按钮、脏标记、未保存弹窗**；编辑自动写运行时；刷新重新读运行时；删除确认、测试错误弹窗、中文字体回退、标题栏拖动 |
| `src/Storehand.Game/Menu/WindowPlacement.cs` | **新增**：位置读取/保存/夹回；`ModHelper` 的 `ui/window.json`；分辨率变化时重夹 |
| `src/Storehand.Game/Menu/KeyBindHook.cs` | **新增**：向 `KeyBindHelper.Bindings` 注册 `storehand.script_manager`；默认 `I`；提供“是否按下”“当前键名” |
| `src/Storehand.Game/ConsoleWindow.cs` | **删除**：旧 脚本管理器控制台；开发命令不再从这里进入 |
| `src/Storehand.Game/StorehandDriver.cs` | **改**：打开快捷键改为可改绑按键 + `ScriptMenuWindow`；不暂停；存档载入/切换后重载；开发轮询/自检用 `#if` 包住 |
| `src/Storehand.Game/StorehandMod.cs` | **检查**：只保留生命周期/事件桥；移除对旧控制台的隐含依赖 |

#### C. `test` 事件

| 文件 | 动作 |
|---|---|
| `src/Storehand.Core/Lang/Compiler.cs` | **核对/调整**：已有 `test` 事件 6 个时机词绑同一钩子；确认 `on/before/after/very_*/init test` 都能编译 |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | **改**：`TriggerTestEvent(scriptName)` 用 `Block.Path` 过滤；遍历**所有**匹配块，每个块执行一次，不在第一个块后提前结束 |
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **改**：测试按钮直接编译当前内存/运行时脚本；有错时弹窗不触发；无错调用一次；**不保存/不写快照** |
| `src/Storehand.Game/ConsoleWindow.cs` | 删除后不再有 `pssh test` 入口；F8 本期不做 |

#### D. 编译消息本地化

| 文件 | 动作 |
|---|---|
| `src/Storehand.Core/Lang/Diagnostics.cs` | **改**：`Diagnostic` 增加 `Code`/`Args`/`Fallback`；默认英文 `ToString` |
| `src/Storehand.Core/Lang/MessageCatalog.cs` | **新增**：英文默认表、中文表、`RegisterLocale` 扩展口、缺键回落 |
| `src/Storehand.Core/Lang/*` 的 30 处诊断点 | **改**：中文硬编码换成 key + 参数 |
| `src/Storehand.Game` 注册中文表 | 由 Game 层在启动时注册；UI 按当前 locale 渲染 |
| `tests/Storehand.Core.Tests/*` | **改**：断言 `Code` 或英文文本，避免依赖中文 |

#### E. 构建分层（D21=A）

| 文件/配置 | 动作 |
|---|---|
| `src/Storehand.Game/Storehand.Game.csproj` | **改**：`StorehandDevBuild=true` 时定义 `STOREHAND_DEV_BUILD`；玩家默认不定义 |
| `src/Storehand.Game/SelfTest.cs` | **改**：整文件用 `#if STOREHAND_DEV_BUILD` 包住；玩家构建不编译 |
| `src/Storehand.Game/Paths.cs` | **改**：请求/报告方法只在开发构建存在 |
| `src/Storehand.Game/StorehandDriver.cs` | **改**：`PollRequest` / `SelfTest` 只在开发构建存在 |
| `mod/manifest.xml` | **改**：玩家版 `<Capabilities />`，无 `files` |
| `mod/manifest.dev.xml` | **新增**：开发版声明 `files`（自检/报告需要） |
| `tools/deploy.ps1` | **改**：`-DevBuild` 构建/部署开发版；玩家版不写 `selftest.request`；选择对应 manifest |
| `src/Storehand.Game/Scripts/ScriptStore.cs` 等 | 确认玩家构建无 `System.IO.File/Directory`、无 `QFSW.QC` 引用 |

> 若现有 `SelfTest` 太大不便整文件 guard，可把它移到独立开发工程/程序集；
> 目标相同：玩家 DLL 不包含文件 IO 与自检代码。

#### F. 自检适配（开发构建）

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/SelfTest.cs` | **改**：P20/I01 等依赖 `Mods/Storehand/scripts` 的用例改为 ModData 临时脚本，或仅在存在脚本时运行；新增 `menu` 套件覆盖存储/测试事件 |
| `mod/scripts/*.pssh` | **改**：不再作为运行时数据；保留为示例/测试夹具时需在文档里注明不加载 |

### 11.1 分期

| 期 | 内容 | 备注 |
|---|---|---|
| P0 | 静态核实 ModHelper API/递归列表/BOM、`PlayerStore.saveSlotId`、无存档/切档；核对现有 `test` 事件；核实 `OnGoingSleepLate` 在 `SaveGame` 之前的时序、`scriptSetId` 写入；**核实 `KeyBindHelper` 能否加入新绑定并显示在按键设置/保存** | 不操作游戏 |
| P1 | 存储层（v1.7 A）：运行时目录 + 快照 + ID；移除保存语义 | 纯逻辑可单测 |
| P2 | 脚本管理器（B）+ 窗口拖动/位置持久化 + 可改绑快捷键 | 不暂停 |
| P3 | `test` 按脚本过滤（C） | 一次点击一次 |
| P4 | 编译消息 i18n（D） | 同步改测试 |
| P5 | 构建分层（E）+ 自检适配（F） | 玩家版无 `files` |
| P6 | 硬化、文档、静态验收 | 游戏空闲时再做游戏内验证 |

### 11.2 验收

| ID | 验收点 |
|---|---|
| M1 | 打开快捷键（默认 I，可改绑）打开；快捷键/`Esc`/× 关闭；编辑器聚焦时快捷键不关闭 |
| M2 | 不改变 `Time.timeScale`；游戏继续运行 |
| M3 | 默认/首次打开时三种分辨率不越界、文字不裁切；恢复保存位置后夹回可拖动区域 |
| M4 | zh/en 按钮文案；非中文 locale 英文 |
| M5 | 新建带 `-- lang:` 头；名称校验；重名拒绝 |
| M6 | 编辑、复制粘贴、长脚本滚动正常；写运行时无 BOM；不依赖游戏内 IME |
| M7 | 有 BOM 的脚本能正常读取并在编辑器显示 |
| M8 | 载入存档时按 `scriptSetId` 把快照覆盖到运行时；不同存档/历史档互不串脚本 |
| M9 | 删除二次确认；删除后列表/编辑器/块数更新 |
| M10 | 刷新能同步运行时目录的外部新增/修改/删除；以磁盘为准，不再弹脏确认 |
| M11 | 测试只影响当前脚本；两个脚本都有 test 时互不影响 |
| M12 | `on/before/after/very_*/init test` 都可编译；**同一脚本 3 个 on test 块时 3 个各执行一次**；点一次只派发一次 |
| M13 | 测试前不保存；当前文件有错误时**弹窗提示且不触发**；无监听块也有提示 |
| M14 | 脚本管理器无任何 `pssh`/selftest/run/fire/作弊入口 |
| M15 | 编译消息英文默认、中文可用；未知键回退英文；第三方可注册 |
| M16 | 不读 `Mods/Storehand/scripts`；无存档时不显示脚本、禁用写操作 |
| M17 | 玩家构建扫描通过；若 D21=A，玩家构建无 `files` 能力、无 QC 引用 |
| M18 | 现有脚本/事件/自检不回归（自检用例按新存储适配） |
| M19 | 标题栏可拖动；关闭后重开/重启后位置保持 |
| M20 | 位置在屏幕外或分辨率变化后，标题栏仍有可拖动区域；不要求完整回到屏幕内 |
| M21 | 打开快捷键在游戏按键设置中可见、可改绑；改绑后菜单按新键打开；菜单底部显示当前键名 |

---

## 12. 风险与开放问题

1. **旧快照清理（未决）**：`scriptsets/<id>/` 会随每次游戏存档累积。
   零能力下不能枚举/判断存档文件是否还存在：`SaveFiles` 全部是 `[ModRestricted]`，
   调用会引入 `files` 能力；`ModHelper` 只能看到自己的 ModData 目录。
   可选方向见下方“清理候选”，本期不做。
2. **运行时覆盖语义**：载入存档必须用该存档快照覆盖 `runtime/scripts/`；
   未游戏存档的编辑/导入会丢。玩家需要理解“只有游戏存档才是真正保存”。
3. **存档失败留下孤儿快照**：`OnGoingSleepLate` 先生成新 ID/写快照，再 `SaveGame()`；
   若 `.es3` 写入失败，新快照无存档引用。无清理机制下会累积。
4. **自动保存与外部导入的竞态**：编辑自动写运行时；玩家把文件复制进运行时后点刷新，
   必须以磁盘为准，不能再用编辑器里的旧内存回写。实现上只在文本实际变化后写，
   并让刷新丢弃未落盘草稿。
5. **旧数据迁移**：v1.6 `slots/<slot>/scripts/` 只在当前档首次载入且无 `scriptSetId` 时导入一次；
   历史档不自动导入，避免再次串档。旧 `Mods/Storehand/scripts/` 不参与游戏内读取。
6. **`ModHelper` 写入 BOM**：`WriteModDataFileText` 内部是 `File.WriteAllText`；
   需确认产物无 BOM，读取 BOM 兼容由 `File.ReadAllText` 负责。
7. **`scriptSetId` 写入时机**：必须在 `PlayerStore.SaveGame()` 之前 `SetModData`；
   已核实 `OnGoingSleepLate` 在 `EndNight()` 内、存档之前触发。未来若新增其他存档入口，
   必须重新审计该时序，否则新档拿不到 ID。
8. **输入法**：不阻塞；复制粘贴即可。
9. **不暂停的输入副作用**：游戏仍可能收到菜单里的按键/鼠标；本期接受。
10. **编译消息改造**：30 处诊断换键 + 参数，现有测试需同步调整。
11. **禁止操作游戏**：开发期间不能启停/点击游戏；游戏内验收等空闲时。
12. **旧 ConsoleWindow**：从 I 入口移除后，开发命令本期无入口。
13. **窗口位置持久化**：跨分辨率/多显示器需要夹回；JSON 损坏要回落居中；
    拖动标题栏不能误触关闭按钮；位置写入失败不能阻塞菜单。
14. **快捷键改绑**：`KeyBindHelper` 加入新绑定是否会被按键设置界面显示、
    默认 `I` 是否被保留、冲突检测是否覆盖 MOD 绑定，都需要 P0 验证；
    验证失败时不硬编码，回到设计会话确认替代方案。
15. **`files` 能力（D21）**：脚本功能本身不需要，但现有自检/请求/报告仍在同一程序集；
    玩家构建必须拆掉开发自检，manifest 才能保持 `<Capabilities />`。
16. **自检适配**：P20/I01 等依赖 `Mods/Storehand/scripts` 的用例需要改成
    运行时目录临时脚本，或只在开发构建中保留测试脚本通道。

### 清理候选（待讨论）

- **A. 不清理**：当前选择；快照随存档次数增长，脚本小的话可接受。
- **B. 按保留数量粗清理**：读 `EmporiumOption.SaveHistoryDays`，按快照名/创建顺序保留最近 N 份；
  不需要 `files`，但不知道用户手动删除了哪个存档，可能误删仍被引用的旧快照。
- **C. 加 `files` 能力**：用 `SaveFiles`/存档目录枚举精确判断哪些 `.es3` 还存在，
  只删除无引用的 `scriptsets/<id>`；精确但玩家会看到文件能力提示，需重新审核。
- **D. 手动清理**：提供“清理旧快照”按钮/对话框，列出 `scriptsets/*` 让玩家选择；
  或只保留最近 N 份。零能力、简单，但不是自动。
- **E. 引用计数/清单**：在 ModData 维护已见 `scriptSetId`→save 映射；仍无法得知游戏侧删除，
  只能做提示/手动清理。
6. **输入法**：不阻塞；复制粘贴即可。
7. **不暂停的输入副作用**：游戏仍可能收到菜单里的按键/鼠标；本期接受。
8. **编译消息改造**：30 处诊断换键 + 参数，现有测试需同步调整。
9. **禁止操作游戏**：开发期间不能启停/点击游戏；游戏内验收等空闲时。
10. **旧 ConsoleWindow**：从 I 入口移除后，开发命令本期无入口。
11. **窗口位置持久化**：跨分辨率/多显示器需要夹回；JSON 损坏要回落居中；
    拖动标题栏不能误触关闭按钮；位置写入失败不能阻塞菜单。
12. **快捷键改绑**：`KeyBindHelper` 加入新绑定是否会被按键设置界面显示、
    默认 `I` 是否被保留、冲突检测是否覆盖 MOD 绑定，都需要 P0 验证；
    验证失败时不硬编码，回到设计会话确认替代方案。

---

## 13. 状态

- **2026-12-13 v1.7 存储方案**：运行时目录 + 存档快照 + `scriptSetId` 已定稿，**尚未改代码**。
  - 待实现：`ScriptStore` 改造、`OnGoingSleepLate` 提交、载入覆盖运行时、移除保存按钮/脏标记/未保存弹窗、刷新重读运行时。
  - 待定：旧 `scriptsets/<id>` 的清理策略（§12）。
- **2026-12-12 v1.6 UI**：窗口布局/侧栏/编辑器/弹窗已实机验证；保存按钮、脏标记、未保存弹窗是 v1.6 的旧语义，v1.7 将移除。
- D21 选 **A**：玩家构建拆掉开发自检/请求/报告代码，`<Capabilities />`；
  开发构建保留 `files` 和自检。
- D0–D22 已确认；D23（旧快照清理）待定。
- **v1.6 实现完成（2026-12-12 23:45）**：P0、P1、P2、P3、P4、P5 完成；P6 已做自动可验证部分。
  **P2 最终改为游戏原生 CustomUI**（CustomUIManager/CustomUIBuilder，API 参考
  [CUSTOM_UI_API.md](CUSTOM_UI_API.md)），不再使用 IMGUI；
  窗口、标题栏、关闭/拖动、按钮、输入框和弹窗都使用游戏 prefab，与 F5 存档等 mod 同款风格。
  P4 覆盖 `MessageCatalog` + `Diagnostic.Code/Args/Fallback`，词法/编译/解析三类诊断全部迁移
  （`lex.*` 8 条、`compile.*` 14 条、`parse.*` 45 条）；旧的无键构造仅留 `LegacyError` API。
- 原生窗口实测（v1.6 玩家构建 + 真实按键/鼠标注入）：
  - 按 I 打开：`[menu] open slot=4 scripts=2`；
  - 截图确认：游戏风格窗口、左栏脚本列表、右侧多行编辑器从首行显示、保存/测试/删除/关闭按钮
    （按钮布局将在 v1.7 改为“测试/删除”，去掉保存）；
  - 新建弹窗为原生小窗口，支持关闭 X、名称输入；
  - 原生标题栏关闭按钮已替换为 `AttemptClose`（v1.6 有未保存修改时先弹确认；v1.7 取消该弹窗）；
  - Tab 键插入 4 个空格（导航事件已临时关闭）；
  - 列表按钮统一 236×36、工具栏按钮 120×36；移除 ">" 选中前缀，选中用按钮底色；
    超长名称用 TMP 实测宽度截断并加 "…"；标题栏固定高度（内容面板定高）；
    编辑器输入框 prefab 无 Scrollbar（实测 `editor scrollbars=0`），暂无滚动条。
  - 位置写入 `ModData/storehand/ui/window.native.json`（与旧 IMGUI 位置文件分离）。
  - 已知限制：TMP_InputField 无法安全做语法高亮；Windows 输入法候选框是系统浮层。
- 已落地文件（v1.6；v1.7 将重做 `ScriptStore` 并改 `ScriptMenuWindow`）：
  - `ScriptStore.cs`（v1.6：按 slot 的 ModData 读写/列表/删除/名称校验/BOM 剥离）
  - `ScriptLoader.cs`/`ScriptRuntime.cs`（改读 ModData；`Reload`/`LastResults`/`TriggerTestEvent(name)`）
  - `Menu/MenuText.cs`、`KeyBindHook.cs`、`WindowPlacement.cs`、`ScriptMenuWindow.cs`
  - `StorehandDriver.cs`（KeyBindHelper 打开、菜单替换旧控制台、自检/请求 `#if STOREHAND_DEV_BUILD`）
  - `ConsoleWindow.cs` 已删除；`SelfTest.cs`/`Paths.cs` 整文件 dev guard；`StorehandDevBuild` 默认 true
  - `mod/manifest.xml`（玩家，`<Capabilities />`）/ `mod/manifest.dev.xml`（开发，`files`）
  - `tools/deploy.ps1 -DevBuild`：开发版写 request/脚本、选 dev manifest；玩家版清掉 request/脚本、选玩家 manifest
- P0 静态结论：`ModHelper` 文件方法是 **static**；`ListModDataFiles` 递归返回相对路径；
  `WriteModDataFileText` 用 `File.WriteAllText`（UTF-8 无 BOM）；`PlayerStore.Instance.saveSlotId` 可读；
  `KeyBindHelper.Bindings` 是 public 静态列表，`GetKeyDown` 对未加载 id 回落 `GetDefault`，
  因此运行期追加 Binding 可生效（MENU2 实测键名 I）。
- 玩家构建验证：`DevBuild=false` 编译 0 错误；DLL 中 `System.IO` / `QFSW` / `SelfTest` 引用均为 0；
  用玩家 manifest 启动游戏后 mod 正常加载（hook probe 32/32）。
- 开发自检新增 `menu` 套件（MENU1–MENU5），当前结果 **55 通过 / 0 失败 / 1 跳过（M07）**。
- 迁移提示已加（列表为空时在左栏常驻显示）；仍非“只首次显示”的严格实现。
- 旧 IMGUI 实现（MenuSkin.cs）已删除；ScriptMenuWindow 只保留原生 UI。
- 待办：v1.7 存储改造（§2/§11A）、旧快照清理方案（§12）、原生窗口的按钮/拖动/改绑最终人工验收；
  P6 验收表；语法高亮（TMP 输入框限制）。
- 注意：开发构建与玩家构建的 capabilities 不同，切换后扫描器会要求重新信任（本次切回玩家版后开发版被拒载）。
