# I 菜单（玩家界面）设计讨论稿 v0.1

> **状态：讨论稿，未定稿。**
> 用途：在另一个会话里把设计决策敲定（填完 §9 的 D1–D12），然后回到实现会话按 §10 分期落地。
> 在 D 表填完之前，不要开始改代码。
>
> 相关文档：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)（语言）、[PROVIDER_SPEC.md](PROVIDER_SPEC.md)（字段）、
> [DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)（开发/测试门禁）、[ACCEPTANCE.md](ACCEPTANCE.md)（验收现状）。

---

## 0. 这份文档回答什么

- I 菜单现在是什么、为什么“不符合需求”（只列可核实的事实，不臆测需求）。
- 设计上有哪些可选形态，各自代价。
- 哪些决策必须由设计会话拍板（§9），哪些是实现细节可以后定。
- 定稿后怎么分期实现、怎么验收。

**不回答**：脚本语言语法、执行器语义（见 SCRIPT_SPEC）、Provider 字段（见 PROVIDER_SPEC）。

---

## 1. 现状（可核实的事实）

### 1.1 代码位置

| 文件 | 作用 |
|---|---|
| `src/Storehand.Game/ConsoleWindow.cs` | 当前 I 菜单：一个 IMGUI 控制台，170 行 |
| `src/Storehand.Game/StorehandDriver.cs` | `Update()` 里 `Input.GetKeyDown(KeyCode.I)` 切开关；`OnGUI` 调 `_console.Draw()` |
| `src/Storehand.Game/Scripts/ScriptRuntime.cs` | `DescribeBlocks` / `RunBlock` / `Load` / `HandleEvent` / `ActiveBlockCount` / `DisabledCount`，菜单目前通过命令间接用 |
| `src/Storehand.Game/SelfTest.cs` | `pssh selftest` 的入口；报告写到 `<workspace>/test-results/` |

### 1.2 当前行为

- **热键**：`I` 开关；只有当 `ConsoleWindow.IsInputFocused == false` 时才响应（避免在输入框里打 `I` 时关闭）。
- **窗口**：固定 `800×450`，位置 `(16,16)`，`GUI.depth = -1000`；`GUI.Box` + 标题行 + 滚动区 + 单行输入框。
- **输出**：环形缓冲 300 行，只有命令输出，没有游戏日志或执行日志的独立区域。
- **输入**：单行 `GUILayout.TextField`，`Enter`/小键盘 `Enter` 执行；无历史、无补全、无粘贴处理。
- **命令**（前缀 `pssh`）：

| 命令 | 作用 |
|---|---|
| `pssh help` | 打印写死的帮助文本 |
| `pssh status` | `worldReady` + `modDir` |
| `pssh selftest` | 跑全部自检并写报告 |
| `pssh check` | 编译 `scripts/*.pssh` 并列出诊断 |
| `pssh reload` | 重新加载脚本，打印块数 |
| `pssh list` | 列出已加载块（编号 + `path:line` + hooks 数）|
| `pssh run <n>` | 手动执行第 n 个块 |
| `pssh fire <event>` | 触发测试事件（`shutter_closed_late` / `nightly_services_late` 等）|

- **无**：关闭按钮、鼠标操作、标签页、状态栏、命令历史/补全、本地化、错误着色、破坏性操作确认、窗口位置/大小持久化、日志缓冲、gamepad 支持。

### 1.3 从代码直接可推出的问题（不含需求判断）

1. 固定 800×450 在 2560×1440 下偏小，且不随分辨率/缩放自适应。
2. 打开后没有“当前状态”面板，必须手动敲 `status`。
3. 块列表只能通过 `list` 命令看，无法点击/选择/确认执行。
4. `run` / `fire` / `selftest` 都是立即执行，没有二次确认。
5. 文案混排中英，且帮助文本与命令实现分离（改命令要改两处）。
6. 只有命令输出，看不到最近的 `[exec]` 事件/块执行记录（这些目前只进游戏日志）。
7. `I` 的判定只看自己的输入框，不考虑游戏其它输入框是否聚焦。
8. 输入框没有 IME 处理（中文输入法在 IMGUI 里的表现未验证）。
9. 没有“测试命令仅开发期可见”的机制；`run/fire/selftest` 与正式功能混在一起。

> 以上是“现状与差距清单”。**哪些算需求缺口、哪些可以接受，由设计会话决定**（§9）。

### 1.4 已确定的实现约束（来自本会话的历史决策与实测）

| 约束 | 说明 |
|---|---|
| 只用公开 API | 不写 Harmony、不用 dynamiccode；读游戏私有成员必须走 `ModReflect`（裸 `System.Reflection` 会被模组扫描器拒绝加载，实测 `trust=Changed`）|
| 无 UI 资源 | MOD 只带 DLL + manifest（+ scripts），没有 AssetBundle/预制体；UI 只能代码构建（IMGUI 或 uGUI 代码）或复用游戏现有窗口类 |
| 运行时 | Unity 2021.3.45f2 / Mono / 游戏 1.0.1.5 |
| 存档安全 | 菜单可以触发真实搬运；任何破坏性动作要有可回退或确认 |
| 发布形态 | 目标玩家侧可用；测试命令（selftest/fire/run）应在正式版隐藏或需开关 |
| 现有测试 | `selftest.request` 热重跑、`pssh` 命令、报告文件都是既有契约，改动不能破坏 harness |

---

## 2. 需求草案（**待你补全 / 待确认**）

> 这一节故意留白：请把“目前不符合需求”具体化成下面几条，能写多少写多少。

- [ ] **目标用户**：只有你自己（开发/调试）？还是发布给玩家？两者界面可以不同。
- [ ] **核心用途**（可多选）：看状态 / 看块列表 / 手动触发 / 看执行日志 / 改配置 / 编辑脚本 / 诊断报错。
- [ ] **打开频率**：日常用（要快、要稳）还是排障用（要信息全）。
- [ ] **必须有的 3 件事**：
  1.
  2.
  3.
- [ ] **明确不要的**（避免范围膨胀）：
- [ ] **和游戏原生 UI 的关系**：独立浮层，还是希望靠近游戏风格（窗口/纸张 UI）？
- [ ] **和 F8 Quantum Console 的关系**：保留 `pssh` 注册到 QC，还是 I 菜单完全取代 QC 路径？

---

## 3. 设计空间：三种形态

### 方案 A：增强版控制台（保留命令行）

- 保留单行输入 + 输出滚动；加状态栏、命令历史（↑↓）、Tab 补全、错误着色、Esc 关闭、自适应尺寸。
- 优点：改动最小（只动 `ConsoleWindow`），与现有命令/测试完全兼容；实现风险低。
- 缺点：玩家不友好；块列表仍需输入 `list`；不是“菜单”。
- 适合：开发期自用。

### 方案 B：标签页菜单（命令 + 面板）

- 顶部标签：**状态 / 脚本 / 块 / 日志 / 设置 / 帮助**；保留一个“命令”标签或底部命令行。
- 状态页：世界是否就绪、day、现金、脚本目录、块数、禁用块数、最近一次执行统计。
- 脚本页：`scripts/*.pssh` 列表 + 编译诊断（点击展开）。
- 块页：块列表（`path:line`、hooks、启用/禁用），选中后可“执行一次”（确认弹窗）。
- 日志页：最近的 `[exec]`/`[event]` 记录（需要 ScriptRuntime 提供环形缓冲）。
- 优点：信息架构清晰，玩家可用；仍是纯代码 UI（IMGUI 可实现）。
- 缺点：代码量中等（约 500–800 行），需要给 ScriptRuntime 加只读查询接口。
- 适合：发布版 + 日常使用。

### 方案 C：仿游戏窗口的列表式菜单（鼠标为主）

- 用 uGUI 代码构建（无预制体），仿游戏 `CustomWindow` 风格；列表 + 按钮 + 确认框。
- 优点：观感最好；可复用游戏 UI 组件（需要 `ModReflect`/公开 API，风险中等）。
- 缺点：工作量最大；无资源时皮肤难做；多分辨率/输入法/焦点问题更多。
- 适合：确定要发布且在意观感。

**建议（可推翻）**：M1 先做 A 的增强（低风险、不阻塞功能），M2 升级到 B；C 只在明确要发布且 A/B 不够时再评估。

---

## 4. 交互与热键（选项）

| 项 | 选项 | 说明 |
|---|---|---|
| 开/关 | `I` / `Esc` / 右上角 × | 建议：`I` 开，`I`/`Esc` 关；输入框聚焦时 `I` 不关闭（现状已如此）|
| 游戏输入 | 打开时吞掉 / 不吞 | IMGUI 与 `Input` 的先后关系需要实测；若吞掉，要确认不会卡住角色移动 |
| 暂停 | 暂停 / 不暂停 | 搬运脚本执行很快，通常不必暂停；但 `selftest` 可能耗时，建议不暂停 |
| 鼠标 | 需要 / 不需要 | B/C 方案需要；A 方案可只用键盘 |
| 手柄 | 需要 / 不需要 | 若有，需要焦点导航；成本高 |
| 历史 | ↑/↓ 调命令 | A/B 都建议做 |
| 补全 | Tab 补全命令/块编号 | 可选 |
| 危险操作 | 二次确认 / 长按 / 直接执行 | `run`、`fire`、`selftest` 建议确认；确认框文案要能说清影响 |
| 关闭行为 | 保留输入与滚动 / 清空 | 建议保留 |

---

## 5. 视觉与本地化（选项）

- **尺寸**：按 `Screen.height` 比例（如 `min(900, 0.72*h)`），最小 640×360；B 方案两栏布局。
- **字体**：无内置字体资源时只能用 `GUI.skin.font`（游戏默认字体，含中文）；等宽字体需要系统字体，跨平台风险，先不做。
- **配色**：错误 `#FF6B6B`、成功 `#7BD88F`、提示灰；深色半透明底。
- **语言**：跟随游戏 locale（`LocalizationSettings.SelectedLocale`），中/英两份文案；文案表放代码内字典（无资源约束下最实际）。
- **分辨率验收**：1280×720、1920×1080、2560×1440（本机主屏）各看一次，不越界、不重叠。

---

## 6. 数据与接口（实现前需要定的最小面）

### 6.1 ScriptRuntime 需要暴露的只读数据

| 数据 | 现状 | 菜单需要 |
|---|---|---|
| 块列表 | `DescribeBlocks()` 返回字符串 | 结构化：`Path`、`Line`、`Hooks`、`Enabled`、`LastSummary` |
| 上次执行统计 | 只有日志 | 每个块最近一次 `taken/moved/failed` 与时间 |
| 禁用状态 | `DisabledCount` | 具体哪些块被禁用、原因 |
| 事件日志 | 只进游戏日志 | 最近 N 条 `[event]`/`[exec]` 环形缓冲 |
| 脚本诊断 | `CheckAll()` 已有 | 菜单直接消费 `CompileResult` |
| 世界状态 | 命令里零散取 | 统一 `MenuSnapshot`（day/cash/open/blocks）|

### 6.2 建议的类草图（名字可改，不是最终 API）

```
MenuWindow            // 替代/包装 ConsoleWindow：Open/Close/Draw
MenuPage              // 状态 / 脚本 / 块 / 日志 / 设置 / 帮助
MenuModel             // 只读快照 + 动作委托（Reload/ RunBlock/ FireEvent/ RunSelfTest）
CommandLine           // 现有 Execute 的解析器抽出，供命令行标签页复用
ScriptRuntime.*       // 增加：Blocks 只读视图、日志缓冲、事件计数
```

### 6.3 与现有代码的关系

- 现有 `ConsoleWindow` 可以作为 M1 的实现基底（改名 `MenuWindow` 或保留并加面板）。
- 命令解析器（`pssh ...`）建议抽成独立类，命令行标签页与 QC 注册共用。
- `selftest.request` 热重跑与报告路径不能变（harness 依赖）。

---

## 7. 验收标准（草案，可测）

| ID | 验收点 |
|---|---|
| UI1 | `I` 打开；`Esc`/`I` 关闭；输入框聚焦时 `I` 不关闭 |
| UI2 | 1280×720 与 2560×1440 下窗口不越界、文字不被裁切 |
| UI3 | 打开菜单时，按键不会同时触发游戏动作（或明确允许并记录）|
| UI4 | 状态页显示 worldReady / day / 块数 / 禁用数，且 1 秒内刷新 |
| UI5 | 块列表显示 ≥ 6 个块（`path:line` + hooks），`reload` 后自动刷新 |
| UI6 | `run` 需要确认；执行后显示 `taken/moved/failed` |
| UI7 | 编译错误以红色显示，可滚动；长诊断不卡帧（<16ms/帧）|
| UI8 | 日志页保留最近 200 条事件/执行记录，可滚动 |
| UI9 | 正式构建隐藏 `selftest/fire/run`（开关或编译符号）|
| UI10 | 不新增依赖；模组扫描器通过（无裸反射）；`pssh` 行为不回归 |

---

## 8. 必须敲定的决策（D 表）

> 填法：在「决定」栏写一句结论；未填的项视为未定稿。

| ID | 问题 | 选项 | 建议 | 决定 |
|---|---|---|---|---|
| D1 | 菜单形态 | A 控制台增强 / B 标签页 / C 仿游戏窗口 | B（A 作为 M1） | |
| D2 | 目标用户 | 仅开发 / 玩家 / 都要 | 都要（功能分层） | |
| D3 | 是否保留命令行 | 保留 / 隐藏 / 删除 | 保留（开发期） | |
| D4 | 鼠标交互 | 需要 / 不需要 | B 需要 | |
| D5 | 打开时是否暂停游戏 | 暂停 / 不暂停 | 不暂停 | |
| D6 | 游戏输入是否被吞 | 吞 / 不吞 / 仅输入框焦点时 | 仅焦点时 | |
| D7 | 语言 | 跟随游戏 / 仅中文 / 仅英文 | 跟随游戏 | |
| D8 | 危险操作确认 | 弹窗 / 长按 / 直接执行 | 弹窗（run/fire/selftest） | |
| D9 | 测试命令可见性 | 永远可见 / 开关 / 正式构建隐藏 | 正式构建隐藏 | |
| D10 | 窗口尺寸持久化 | 是 / 否 | 否（M1），M2 用配置 | |
| D11 | 与 F8 QC 的关系 | 保留注册 / 不注册 / 替代 | 保留注册（若 QC 存在） | |
| D12 | 发布版是否带菜单 | 带 / 不带（仅脚本）| 带（玩家需要查看状态） | |

---

## 9. 实现分期（建议，定稿后按 D 表调整）

| 期 | 内容 | 涉及文件 | 验收 |
|---|---|---|---|
| M1 | 平价增强：自适应尺寸、状态栏、Esc 关闭、历史、错误着色、隐藏测试命令的开关 | `ConsoleWindow.cs`、`StorehandDriver.cs` | UI1–UI3、UI9（部分）|
| M2 | 标签页：状态 / 块 / 日志；ScriptRuntime 只读接口；执行确认 | 新增 `Menu/` 若干类、`ScriptRuntime.cs` | UI4–UI8 |
| M3 | 本地化、持久化、打磨（字体/布局/滚轮/手柄可选） | 文案表、配置 | UI7、UI10 全量 |

**M1 不依赖任何设计争议**，可以在 D 表只填 D1=A 时先做；M2 需要 D1/D4/D8 定稿。

---

## 10. 风险与开放问题

1. **IMGUI 与游戏输入**：`Input.GetKeyDown` 在 `Update` 里先于 IMGUI 事件；打开菜单时游戏仍可能收到按键。需要在 M1 实测并记录。
2. **IME**：中文输入法在 IMGUI `TextField` 的表现未验证；若不行，考虑只读命令 + 按钮（B 方案）。
3. **反射限制**：读游戏窗口类做“仿游戏风格”需要 `ModReflect`，且成员可能随版本变；C 方案风险最高。
4. **无资源**：字体/图标只能用默认资源，观感受限。
5. **扫描器**：任何新代码不得引入裸 `System.Reflection`（会被拒绝加载）。
6. **存档安全**：菜单若允许直接 `run` 真实块，必须有确认与结果可见；建议默认只允许“查看”，执行需要显式点击。
7. **性能**：IMGUI 每帧布局；日志 200 行 + 块列表 20 行应无压力，但要在 60fps 下测。
8. **发布分层**：测试命令隐藏机制（编译符号 vs 配置）需要在 M1 定，避免发布版误跑 selftest。

---

## 11. 设计会话产出物（checklist）

- [ ] §2 需求草案填完（目标用户、3 件必须有的、明确不要的）
- [ ] §8 D1–D12 全部有「决定」
- [ ] 选定形态（A/B/C）与 M1 范围
- [ ] 确认 §6 的数据接口够用（不够就补字段）
- [ ] 确认 §7 验收标准（增删条目）
- [ ] 把结论回写到本文件（版本号升到 v1.0，标日期）

---

## 12. 参考：现有事实与代码位置

- 控制台实现：[`src/Storehand.Game/ConsoleWindow.cs`](../src/Storehand.Game/ConsoleWindow.cs)
- 热键与绘制：[`src/Storehand.Game/StorehandDriver.cs`](../src/Storehand.Game/StorehandDriver.cs)
- 块/事件运行时：[`src/Storehand.Game/Scripts/ScriptRuntime.cs`](../src/Storehand.Game/Scripts/ScriptRuntime.cs)
- 脚本加载与诊断：[`src/Storehand.Game/Scripts/ScriptLoader.cs`](../src/Storehand.Game/Scripts/ScriptLoader.cs)
- 自检与报告：`src/Storehand.Game/SelfTest.cs`、`test-results/`
- 语言与字段：[SCRIPT_SPEC.md](SCRIPT_SPEC.md)、[PROVIDER_SPEC.md](PROVIDER_SPEC.md)
- 开发/测试门禁：[DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)
- 当前验收结论：[ACCEPTANCE.md](ACCEPTANCE.md)
