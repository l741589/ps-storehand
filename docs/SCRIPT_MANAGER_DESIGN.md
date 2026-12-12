# 脚本管理器（Script Manager）设计方案 v1.6

> **状态：方案已确定（D21=A），尚未改代码。**
> 本文只描述方案与实施计划；等确认后再开始改代码。
>
> **命名**：正式名称为 **脚本管理器 / Script Manager**。设计期间曾用名“I 菜单”，
> 因打开快捷键可改绑，该叫法已废弃；文档文件名同步改为 `SCRIPT_MANAGER_DESIGN.md`。
>
> 日期：2026-12-12
> 相关文档：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)、[DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)、[PROVIDER_SPEC.md](PROVIDER_SPEC.md)

---

## 0. 本轮结论

| 项 | 结论 |
|---|---|
| 存储方案 | **S1-M**：存档侧 `ModData/storehand/slots/<saveSlotId>/scripts/` |
| 文件访问 | 使用官方 `ModHelper` 免能力文件方法；**不直接写任意路径** |
| 全局脚本目录 | **不读**；`Mods/Storehand/scripts/` 不再是游戏内脚本来源 |
| 跨存档分享 | 玩家自己在游戏外复制文件到另一个存档的 slot 目录 |
| 同名优先级 | 不存在（没有全局目录参与） |
| 编码 | 读兼容 UTF-8 BOM；写 UTF-8 无 BOM |
| 外部变化 | 不自动监听；提供“刷新”按钮 |
| 编译消息 | 默认英文；内置中文；其他语言留注册口 |
| `test` | 只对当前脚本发送；同一脚本内所有绑 `test` 的块各执行一次；`pssh test <脚本名>` 只针对指定脚本，不广播 |
| 测试按钮 | 自动保存后测试；有错弹窗且不触发 |
| 新建文件 | 自带 `-- lang: <zh/en>` 头 |
| 删除 | 二次确认 |
| 未保存切换 | 弹窗询问是否保存 |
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
- 键盘编辑；保存 / 删除 / 测试用鼠标。
- 按钮文本跟随语言，只做中/英；非中文回落英文。
- 脚本名由玩家输入。
- 打开不暂停游戏。
- 脚本管理器不能有开发/作弊功能。
- 脚本保存进存档侧，不读 mod 目录的全局脚本。
- 存档侧路径使用官方 ModHelper 文件方法；不直接写任意路径。
- 读取兼容 BOM；保存无 BOM。
- 提供“刷新”按钮。
- 编译消息默认英文，内置中文，其他语言留口子。
- `test` 只对当前脚本发送；`pssh test` 带脚本名，不广播。
- 新建文件带 `-- lang:` 头。
- 删除二次确认；未保存切换弹窗。

### 1.2 不做

- 不做 F8 注册（本期）。
- 不做开发者命令界面（脚本管理器内不出现任何 `pssh` 命令）。
- 不做全局脚本目录读取/合并/优先。
- 不做自动文件监听。
- 不做语法高亮、文件夹、标签、搜索、重命名。
- 不暂停游戏，不改 `Time.timeScale`。
- 不做中英文以外的 UI 翻译（编译消息保留扩展口）。

---

## 2. 存储：S1-M

### 2.1 官方依据

官方模组指南（开发者审阅）：
[ModdingGuide.zh-CN.md](https://github.com/dragonpan2/probably-stolen-modding/blob/f1ec77b3021af7124d01478aae58e7a754d43609/ModdingGuide.zh-CN.md)。

相关章节与结论：

- **“保存模组数据”**：
  - `ModHelper.SetModData*` 是按局保存的键值存储，适合小数据。
  - 缓存、导出、玩家手动编辑的文件，用 `ModHelper` 的免能力文件方法。
- **“不声明能力也能读写文件”**：
  - 读写目录：`persistentDataPath/ModData/<modId>/`；
  - 只读模组目录：`Mods/<modFolder>/`；
  - 只接受相对路径；绝对路径、`../` 会被拒绝；
  - 不要往模组文件夹里写入。
- **“能力声明与扫描器 / 声明能力”**：
  - `System.IO.File`、`Directory` 等触发 `files` 能力；
  - 免能力替代：`ReadModFile*` / `*ModDataFile*`、`GetConfig`、`SetModData`；
  - `SaveFiles` 的每个方法都是 `[ModRestricted]`，不要用。

本方案只使用 **ModHelper 的 ModData 文件方法**，存档侧脚本不新增 `files` 依赖。

### 2.2 路径

```
persistentDataPath/ModData/storehand/slots/<saveSlotId>/scripts/
```

本机实际路径（2026-12-12 探测）：

```
存档目录 / persistentDataPath:
C:\Users\Administrator\AppData\LocalLow\Questing Goose Studio\Probably Stolen\

存档侧脚本目录（当前 slot=4）:
C:\Users\Administrator\AppData\LocalLow\Questing Goose Studio\Probably Stolen\ModData\storehand\slots\4\scripts\

全局目录（不再读取，只保留给玩家游戏外参考/复制）:
D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Mods\Storehand\scripts\
```

- `saveSlotId` 来自 `PlayerStore.saveSlotId`。
- 存档目录来自 `Application.persistentDataPath`。
- 不使用 `SaveFiles`。
- `ModData/storehand` 由 `ModHelper.GetModDataFolder("storehand")` 创建；
  slot 子目录是我们自己的约定，用来隔离不同存档。
- 没有存档（主菜单/未载入）：不能管理存档侧脚本；脚本管理器可以显示提示，
  不显示任何脚本，新建/保存/删除禁用。

### 2.3 文件操作

| 操作 | API | 需要 `files` 吗 |
|---|---|---|
| 列脚本 | `ModHelper.ListModDataFiles("storehand")`，过滤 `slots/<slot>/scripts/` | 否 |
| 读脚本 | `ModHelper.ReadModDataFileText("storehand", "slots/<slot>/scripts/x.pssh")` | 否 |
| 写脚本 | `ModHelper.WriteModDataFileText(...)` | 否 |
| 删除脚本 | `ModHelper.DeleteModDataFile(...)` | 否 |
| 判断存在 | `ModHelper.ModDataFileExists(...)` | 否 |
| 显示目录 | `ModHelper.GetModDataFolder("storehand")` | 否 |

- 所有路径用 `/` 相对路径拼接，禁止 `../`；名称校验在拼接前完成。
- 读写失败：保留内存编辑内容，显示错误，不静默丢内容。
- 原子写：ModHelper 只提供整文件写；如果 P0 确认它没有临时文件语义，
  写入失败时至少保留内存内容并提示，不做半写“假装成功”。

### 2.4 编码

- 读取：`ReadModDataFileText` 内部是 `File.ReadAllText`，兼容 UTF-8 BOM；
  BOM 在进入编辑器前剥掉。
- 保存：`WriteModDataFileText` 内部是 `File.WriteAllText(string,string)`；
  P0 需要确认产物为 UTF-8 无 BOM。若不是，改用写字节的方法或自行处理。
- 换行：保留玩家文本内容，不主动改写。

### 2.5 跨存档分享

- 游戏内没有“导出到全局/导入”按钮。
- 玩家在游戏外把文件从一个存档的
  `ModData/storehand/slots/<slotA>/scripts/` 复制到
  `ModData/storehand/slots/<slotB>/scripts/` 即完成分享。
- `Mods/Storehand/scripts/` 不再参与游戏内加载；可以保留为示例/参考目录，
  但文档必须明确“游戏不会读取它”。
- 现有放在 `Mods/Storehand/scripts/` 的脚本不会自动迁移；玩家需要手动复制到
  存档侧目录。首次打开菜单时应显示一次迁移提示（只提示，不自动读全局）。

### 2.6 生命周期

- `ModData/storehand` 是**模组级**目录，位于存档位置下，但不按 `.es3` 存档自动删除。
- 我们用 `slots/<saveSlotId>` 隔离；切换存档就切换子目录。
- 删除/重命名存档不会自动删除 `slots/<id>`；文档说明玩家可自行清理。
- 云同步/备份是否包含 `ModData` 取决于平台；文档说明。

### 2.7 文件规则

- 只管理 `.pssh`。
- 文件名由玩家输入；自动补 `.pssh`；最多 64 字符。
- 拒绝路径分隔符、`..`、以点开头、Windows 非法字符、保留设备名。
- 存档侧同名：拒绝新建。
- 排序：按脚本名字典序（ordinal）。
- 删除：二次确认；删除的是当前存档侧文件，不涉及任何全局目录。

---

## 3. 脚本管理器

### 3.1 布局

```
┌──────────────────────────────────────────────────────────────┐
│  店伙计 · 脚本管理器                                   ×     │
│  管理当前存档的 .pssh 脚本                                   │
├────────────────────┬─────────────────────────────────────────┤
│ [+ 新建] [刷新]    │  日常补货                            *   │
│                    │  ┌────────────────────────────────────┐  │
│ 日常补货           │  │ -- lang: zh                        │  │
│ 清仓               │  │ after shutter_closed do            │  │
│ 示例               │  │     take from front                │  │
│                    │  │     put to hidden                  │  │
│                    │  │ end                                │  │
│                    │  └────────────────────────────────────┘  │
│                    │  [保存]  [测试]                  [删除] │
│                    │  状态 / 编译诊断 / 脚本数 / 块数        │
└────────────────────┴─────────────────────────────────────────┘
```

- 首次打开居中；之后恢复上次位置（见 §3.7）。
- 标题栏可拖动；窗口大小仍按屏幕高度缩放。
- 左侧：新建、刷新、单层列表；没有来源标签（全部是存档侧）。
- 右侧：脚本名、脏标记；编辑器；保存/测试/删除；状态区。
- 无存档：不显示脚本；新建/保存/删除禁用，提示“请先载入存档”。
- 状态区可显示当前脚本目录（只读文本），方便玩家去游戏外复制。

### 3.2 操作

| 操作 | 方式 | 行为 |
|---|---|---|
| 打开 | 打开快捷键（默认 `I`，可改绑） | 读取当前存档侧脚本；恢复上次选择；编译 |
| 关闭 | 打开快捷键 / `Esc` / × | 有脏内容先弹保存/放弃/取消 |
| 选择 | 鼠标点列表 | 有脏内容先弹确认；载入 |
| 新建 | 鼠标点“新建” | 输入名称；创建到存档侧；带 `-- lang:` 头；自动选中 |
| 刷新 | 鼠标点“刷新” | 有脏内容先确认；重读 slot 目录、重编译、重建列表 |
| 编辑 | 键盘 | 多行纯文本；换行、退格、方向键、复制粘贴 |
| 保存 | 鼠标点“保存” | 写当前存档侧文件；重新编译；显示诊断 |
| 测试 | 鼠标点“测试” | 自动保存 → 编译 → 有错弹窗且不触发；无错只对当前脚本发一次 `test` |
| 删除 | 鼠标点“删除” | 二次确认；删除当前存档侧文件 |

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

### 3.3 未保存与删除

- 切换/刷新/关闭/打开新建：脏 → 弹“保存 / 放弃 / 取消”。
- 删除：
  1. 点删除 → 二次确认弹窗，说明删除哪个脚本；
  2. 弹窗内点“删除”才真正删除；取消不动。
- 删除后重新编译；如果当前选择消失，选第一个或空。

### 3.4 刷新

- 位置：左侧顶部 `[刷新]`。
- 行为：
  1. 当前文件脏 → 保存/放弃/取消；
  2. 重新读取 `PlayerStore.saveSlotId` 和 ModData 目录；
  3. 重读当前 slot 的脚本列表；
  4. 重新编译；更新诊断；
  5. 尽量保持当前选择。
- 不自动监听文件系统；打开菜单/刷新/保存/测试/删除/新建后刷新。

### 3.5 诊断与状态

- 当前脚本错误数/警告数 + 前 2–3 条；
- 全部脚本数、已加载块数；
- 最近操作结果（已保存/已删除/已刷新/测试执行 N 块、搬动 M 件）；
- 错误红色、成功绿色、普通灰色；
- 编译消息按 §5 本地化。

### 3.6 焦点、输入与不暂停

- 打开快捷键（默认 `I`，可在游戏按键设置中改绑）打开；编辑器聚焦时该快捷键是普通字符，不关闭。
- 游戏输入框聚焦时，该快捷键不打开菜单。
- `Esc`：对话框 → 关闭对话框；编辑器 → 取消焦点；否则关闭菜单（脏则先问）。
- 不修改 `Time.timeScale`；不暂停游戏。
- 已知限制：IMGUI 无法在游戏 `Update` 前吞掉所有按键；游戏可能收到其它按键。
  本期接受，打开快捷键做焦点保护。
- 输入法不作为方案依赖：能键盘输入/系统粘贴即可；中文 IME 不阻塞，
  必要时玩家外部编辑后粘贴。

### 3.7 窗口拖动与位置持久化

- **拖动**：鼠标按住标题栏（关闭按钮以外的区域）拖动窗口；拖动事件由 IMGUI 处理。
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
- 只存在存档侧一份，已无“全局/存档同名覆盖”。

### 4.3 测试按钮流程

1. 当前文件脏 → 自动保存；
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
- 测试前自动保存；有错误时弹窗且不触发。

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

- 无 UI 资源；纯 IMGUI。
- 字体：系统中文字体优先，回落 `GUI.skin.font`。
- 文件操作全部走 `ModHelper`；不做每帧 IO。

### 6.1 `ScriptLoader` 的改动方向

- 不再扫描 `Mods/Storehand/scripts/*.pssh`。
- 通过 `ModHelper.ListModDataFiles("storehand")` 列出 files，过滤
  `slots/<saveSlotId>/scripts/`，再用 `ReadModDataFileText` 读取。
- 没有存档时返回空结果，不抛异常。
- 文件名（相对路径最后一段）作为 `CompileResult.File.Path`，保证 `test` 按脚本过滤。
- 开发自检依赖脚本的用例需要改成在 ModData 临时目录创建测试脚本；
  或者只在开发构建中保留测试脚本通道。

---

## 7. 存档切换与生命周期

- 当前存档：`PlayerStore.Instance.saveSlotId`。
- 打开菜单/刷新时重新解析 slot；切换存档后旧 slot 的列表不混入新 slot。
- 无存档：只显示提示；不读任何脚本。
- 存档被删除/移动：`ModData/storehand/slots/<id>` 不自动删除；
  文档说明玩家可自行清理。
- 现有 `Mods/Storehand/scripts/` 中的文件不再加载；首次打开菜单显示迁移提示：
  “如需继续使用旧脚本，请把它们复制到 <当前存档脚本目录>”。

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
| D0 | 存储方案 | S1-M / S2 | **S1-M** | 已确认 |
| D1 | 存档侧路径 | `ModData/storehand/slots/<slot>/scripts/` / 其它 | 上述 | 已确认 |
| D2 | 是否读全局目录 | 读 / 不读 | **不读** | 已确认 |
| D3 | 跨存档分享 | 游戏内导出 / 玩家手动复制 | **手动复制** | 已确认 |
| D4 | 同名优先级 | 无 / 有 | **无**（单目录） | 已确认 |
| D5 | 刷新按钮 | 有 / 无 | **有** | 已确认 |
| D6 | 读 BOM / 写无 BOM | 是 / 否 | **是** | 已确认 |
| D7 | 编译消息语言 | 英文默认 + 中文 / 只有中文 | **英文默认 + 中文，留扩展口** | 已确认 |
| D8 | `test` 范围 | 当前脚本 / 全局广播 | **当前脚本** | 已确认 |
| D9 | `pssh test` 参数 | 必填脚本名 / 无参数广播 | **必填，不广播** | 已确认（未来） |
| D10 | 测试自动保存 | 是 / 否 | **是** | 已确认 |
| D11 | 新建文件头 | `-- lang:` / 无 | **有** | 已确认 |
| D12 | 删除确认 | 二次确认 / 直接删 | **二次确认** | 已确认 |
| D13 | 未保存切换 | 弹窗 / 自动保存 | **弹窗询问** | 已确认 |
| D14 | F8 | 本期做 / 不做 | **不做** | 已确认 |
| D15 | 有编译错误时测试 | 不触发+弹窗 / 触发其它块 | **不触发 + 明确错误弹窗** | 已确认 |
| D16 | 新建名重名 | 拒绝 / 覆盖 | **拒绝（单目录）** | 已确认 |
| D17 | 脚本管理器技术形态 | IMGUI / uGUI+TMP | **IMGUI；不依赖 IME，复制粘贴即可** | 已确认 |
| D18 | 窗口位置持久化 | 不做 / 做 | **做**：标题栏可拖动；保存位置；越界自动夹回可拖动区域 | 已确认 |
| D19 | 游戏输入 | 不暂停、不吞键 / 暂停 | **不暂停、不吞键** | 已确认 |
| D20 | 开发者命令实现 | 本期保留但不可达 / 移除 | **从 脚本管理器移除；玩家构建不引用 QC** | 已确认 |
| D21 | 玩家构建是否去掉 `files` | 拆开发自检 / 保留 | **拆（A）** | 已确认 |
| D22 | 打开快捷键 | 硬编码 `I` / 游戏原生可改绑 | **原生 `KeyBindHelper`，默认 I，可改绑** | 已确认（P0 验证技术可行性） |

---

## 11. 实施计划（尚未执行）

### 11.0 文件级清单

> 这里只写“要做什么”，不写实现代码。确认后按顺序执行。

#### A. 存储层

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Scripts/ScriptStore.cs` | **新增**：ModHelper 封装；slot 路径；列表/读/写/创建/删除/BOM/名称校验 |
| `src/Storehand.Game/Scripts/ScriptLoader.cs` | **改**：从 `Mods/Storehand/scripts` 改为 `ScriptStore.ListFiles/Read`；去除 `File`/`Directory` |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | **改**：增加 `LastResults`、`Reload(out results)`；增加按脚本过滤的 `TriggerTestEvent(scriptName)`；移除全局 `test` 广播 |
| `src/Storehand.Game/Paths.cs` | **改**：`selftest.request` / 报告方法用 `#if STOREHAND_DEV_BUILD` 包住；玩家构建不引用 `File` |

#### B. 脚本管理器

| 文件 | 动作 |
|---|---|
| `src/Storehand.Game/Menu/MenuText.cs` | **新增**：zh/en UI 文案；新增 refresh/no_save/folder_hint/test_error 等键 |
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **新增**：双栏窗口、列表、编辑器、保存/测试/删除、新建、刷新、未保存弹窗、删除确认、测试错误弹窗、中文字体回退、标题栏拖动 |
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
| `src/Storehand.Game/Menu/ScriptMenuWindow.cs` | **改**：测试按钮先自动保存；有错时弹窗不触发；无错调用一次 |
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
| P0 | 静态核实 ModHelper API/递归列表/BOM、`PlayerStore.saveSlotId`、无存档/切档；核对现有 `test` 事件；**核实 `KeyBindHelper` 能否加入新绑定并显示在按键设置/保存** | 不操作游戏 |
| P1 | 存储层（A） | 纯逻辑可单测 |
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
| M6 | 编辑、复制粘贴、长脚本滚动正常；保存无 BOM；不依赖游戏内 IME |
| M7 | 有 BOM 的脚本能正常读取并在编辑器显示 |
| M8 | 脚本保存在当前 slot 的 ModData 目录；切换存档后列表切换 |
| M9 | 删除二次确认；删除后列表/编辑器/块数更新 |
| M10 | 刷新能同步外部新增/修改/删除；脏内容先询问 |
| M11 | 测试只影响当前脚本；两个脚本都有 test 时互不影响 |
| M12 | `on/before/after/very_*/init test` 都可编译；**同一脚本 3 个 on test 块时 3 个各执行一次**；点一次只派发一次 |
| M13 | 测试前自动保存；当前文件有错误时**弹窗提示且不触发**；无监听块也有提示 |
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

1. **ModData 目录生命周期**：删存档/重命名/云同步/备份是否带走
   `ModData/storehand` 需要确认；至少要在文档里写清楚。
2. **旧脚本迁移**：`Mods/Storehand/scripts/` 不再加载；玩家需手动复制到
   `ModData/storehand/slots/<slot>/scripts/`。首次打开菜单给提示。
3. **`files` 能力**：脚本功能本身不需要，但现有自检/请求/报告仍在同一程序集；
   不拆开发自检，玩家仍会看到 Severe 提示（D21）。
4. **自检适配**：P20/I01 等依赖 `Mods/Storehand/scripts` 的用例需要改成
   ModData 临时脚本，或只在开发构建中保留测试脚本通道。
5. **ModHelper 写入 BOM**：`WriteModDataFileText` 内部是 `File.WriteAllText`，
   P0 需确认产物无 BOM；读取 BOM 兼容由 `File.ReadAllText` 负责。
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

- D21 选 **A**：玩家构建拆掉开发自检/请求/报告代码，`<Capabilities />`；
  开发构建保留 `files` 和自检。
- D0–D21 已确认。
- **实现完成（2026-12-12 23:45）**：P0、P1、P2、P3、P4、P5 完成；P6 已做自动可验证部分。
  **P2 最终改为游戏原生 CustomUI**（CustomUIManager/CustomUIBuilder，API 参考
  [CUSTOM_UI_API.md](CUSTOM_UI_API.md)），不再使用 IMGUI；
  窗口、标题栏、关闭/拖动、按钮、输入框和弹窗都使用游戏 prefab，与 F5 存档等 mod 同款风格。
  P4 覆盖 `MessageCatalog` + `Diagnostic.Code/Args/Fallback`，词法/编译/解析三类诊断全部迁移
  （`lex.*` 8 条、`compile.*` 14 条、`parse.*` 45 条）；旧的无键构造仅留 `LegacyError` API。
- 原生窗口实测（玩家构建 + 真实按键/鼠标注入）：
  - 按 I 打开：`[menu] open slot=4 scripts=2`；
  - 截图确认：游戏风格窗口、左栏脚本列表、右侧多行编辑器从首行显示、保存/测试/删除/关闭按钮；
  - 新建弹窗为原生小窗口，支持关闭 X、名称输入；
  - 原生标题栏关闭按钮已替换为 `AttemptClose`（有未保存修改时先弹确认）；
  - Tab 键插入 4 个空格（导航事件已临时关闭）；
  - 列表按钮统一 236×36、工具栏按钮 120×36；移除 ">" 选中前缀，选中用按钮底色；
    超长名称用 TMP 实测宽度截断并加 "…"；标题栏固定高度（内容面板定高）；
    编辑器输入框 prefab 无 Scrollbar（实测 `editor scrollbars=0`），暂无滚动条。
  - 位置写入 `ModData/storehand/ui/window.native.json`（与旧 IMGUI 位置文件分离）。
  - 已知限制：TMP_InputField 无法安全做语法高亮；Windows 输入法候选框是系统浮层。
- 已落地文件：
  - `ScriptStore.cs`（ModData 存档侧读写/列表/删除/名称校验/BOM 剥离）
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
- 待办：原生窗口的按钮/拖动/改绑最终人工验收；P6 验收表；语法高亮（TMP 输入框限制）。
- 注意：开发构建与玩家构建的 capabilities 不同，切换后扫描器会要求重新信任（本次切回玩家版后开发版被拒载）。
