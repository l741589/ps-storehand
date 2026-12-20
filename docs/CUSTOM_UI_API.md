# CustomUI 组件族结构参考

> **整理补充（2026-12-20，仅新增此前言，正文保持原样）｜使用局限**
>
> - 本文是对 Probably Stolen **1.0.1.5** 程序集的静态参考快照，不是会自动跟随游戏或 Storehand 源码更新的规范；游戏更新、方法签名变化或与当前源码冲突时，以当前游戏程序集和实际源码为准。行号锚点可能随改动漂移，请按类名/方法名定位。
> - 文中的通用 API 示例不保证都是 Storehand 当前用法。尤其开头的 `LAYER_META + Style.Auto` 只是通用建窗示例；Storehand 脚本管理器当前用店内 `LAYER_PAPER + Style.Meta`、菜单 `LAYER_MENU + Style.Auto`（见 §1.5 与 `ScriptMenuWindow.NewWindow`）。它也不是 Storehand 脚本语言、字段、脚本存储或测试规范，那些请看 [SCRIPT_LANGUAGE.md](SCRIPT_LANGUAGE.md)、[FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)、[SCRIPT_MANAGER.md](SCRIPT_MANAGER.md)。
> - §13.8“挂进 F8 调试菜单”是游戏原生 `CustomUIDebugPanel` 的通用扩展配方。当前 Storehand 并未注册 F8/Quantum Console 自定义命令，玩家版不依赖该配方；不要据此认为本 MOD 已提供 F8 入口。本文保留原正文供查阅游戏 API 结构。

> **适用版本**：Probably Stolen **1.0.1.5**（Unity 2021.3.45f2，类型在 `Assembly-CSharp.dll`，非独立 MOD 程序集）。
> **核实方式**：`tools/Dump/Dump.exe` 反编译类型表 + 逐方法读 IL。文中「行为」一栏均来自 IL，
> 只有少数标注「推断」的条目是命名/字符串表推断。
> **复现命令**见 §15。游戏更新后重跑即可复核。

---

## 0. 速览

```csharp
CustomUIManager ui = CustomUIManager.Instance;                       // ① 单例入口
CustomUIBuilder b = ui.CreateWindow("id", "标题", CustomUIManager.LAYER_META,
                                    null, CustomUIManager.Style.Auto); // ② 建窗
b.AddHeader("常规", "h").AddToggle("启用", true, OnToggle, "t");
CustomUIWindow win = b.Show();                                        // ③ 显示
CustomUIElement e = win.Get("t");                                     // ④ 之后取控件
```

| 要点 | 说明 |
|---|---|
| 四个角色 | `CustomUIManager`（工厂/注册表）→ `CustomUIWindow`（窗口句柄）→ `CustomUIBuilder`（流式搭建）→ `CustomUIElement`（控件句柄） |
| 窗口是**一次性**的 | `Close()` 直接 `Destroy(root)`；要刷新就整窗重建（或 `ClearContainer` 后重搭） |
| 层决定皮肤 | `LAYER_META`/`LAYER_MENU` 自动走 meta（纸片）预制体，其余走 game 预制体；`Style` 可强制覆盖 |
| 控件靠 id 寻址 | 只有传了非空 `id` 才会登记进 `window.elements`，之后 `win.Get(id)` 才拿得到 |
| 默认不吃 Esc | `closeOnEscape` 默认 `false`，要 Esc 关闭必须显式 `SetCloseOnEscape(true)` |

---

## 1. 心智模型

### 1.1 四个角色

```
CustomUIManager（场景单例，DontDestroyOnLoad）
├─ anchors      : layerId → CustomUICanvasAnchor      ← 层：决定窗口挂到哪个 Canvas 子树
├─ windowsById  : string  → CustomUIWindow            ← 活动窗口注册表（按 id 去重）
├─ windowOrder  : List<CustomUIWindow>                ← 叠放顺序，Esc 从后往前找
├─ prefab 表    : game / meta / machinery 三套         ← 控件长什么样
└─ spriteDict / MetaSprites / PaperAssets             ← 图片（内置 key 或 "modId:key"）

你的代码
  ui.CreateWindow(id, title, layer, override, style)
        └─→ CustomUIBuilder（窗口级设置 + 元素构建）
              ├─ AddLabel / AddButton / …  → Spawn → Instantiate(prefab) → CustomUIElement（句柄）
              ├─ BeginRow / BeginColumn / … → 把新容器压栈，End 弹栈
              └─ Show() → window.SetActive(true) + 置顶，返回 CustomUIWindow
```

- `CustomUIWindow` / `CustomUIElement` / `CustomUIBuilder` 都是**纯 C# 类**（不是 MonoBehaviour），
  只持有 `GameObject` / 组件引用；`root` 被销毁后句柄即失效（`IsAlive == false`）。
- 真正的 Unity 组件只有五个：`CustomUIWindowFrame`、`CustomUIProgressBar`、
  `CustomUITooltipTrigger`、`CustomUICanvasAnchor`、`CustomUIDragForwarder`。

### 1.2 一次建窗的时序（`CreateWindow` 实做）

```
CustomUIManager.CreateWindow(id, title, layerId, prefabOverride, style)
 1. PruneDeadWindows()                     // 清掉已被销毁的窗口
 2. 若已存在同 id 窗口 → 先 Close()          // 同 id 重建，旧窗口自动关掉
 3. anchor = ResolveAnchor(layerId)        // 找不到 anchor → 用 overlay（并 LogWarning）
 4. new CustomUIWindow {
        id, layerId,
        useMetaPrefabs = style==Meta || (style==Auto && IsMetaLayer(layerId)),
        useMachineryStyle = style==Machinery }
 5. root = (style==Machinery 且没有 prefabOverride) ? CustomUIMachineryStyle.CreateFrame(parent)
                                                     : Instantiate(prefabOverride ?? windowPrefab, parent)
    root.name = "custom_window_" + id
 6. frame = root.GetComponent<CustomUIWindowFrame>()   // 没有则报错，内容直接放 root
 7. 若 anchor.attachStoreUI → root.AddComponent<StoreUI>()、写入 isPaperUI；
    若 anchor.isPaperUI 且无 PaperPanelFocusStamp → 补一个
 8. SetTitle(title)（会先禁用标题上的 LocalizeStringEvent）
 9. frame.closeButton.onClick += window.Close          // 标题栏 X 默认关窗
10. 注册进 windowsById / windowOrder，返回 new CustomUIBuilder(this, window)
```

要点：**创建即已存在**，`Show()` 只是 `SetActive(true)` + `SetAsLastSibling()`。

### 1.3 容器栈：为什么每个 `Begin*` 都要配 `End()`

`CustomUIBuilder` 内部维护 `Stack<RectTransform> parents`：

| 操作 | 栈变化 |
|---|---|
| 构造 `new CustomUIBuilder(manager, window)` | push `window.ContentRoot`（栈底，永不出栈） |
| 构造 `new CustomUIBuilder(manager, window, container)` | push `container ?? ContentRoot` |
| `BeginRow/BeginColumn/BeginPanel/BeginGrid/BeginScroll*/BeginTab` | 新建容器 → push |
| `End()` | `Count <= 1` 时打警告 `"[CustomUI] End() called with no open container"` 并原地返回；否则 pop |

`CurrentParent` 与 `CurrentContainer` 是**同一个值**（都是 `parents.Peek()`），只是命名不同。
所以「元素放到哪」只取决于当前栈顶。

### 1.4 生命周期

| 阶段 | 窗口 | 元素 |
|---|---|---|
| 创建 | `CreateWindow` 生成 root | `Spawn` 时 `Instantiate` 到栈顶父节点 |
| 登记 | 进 `windowsById`/`windowOrder` | `id` 非空才 `window.RegisterElement` |
| 可见 | `Show`/`Hide`/`Toggle` | `SetVisible` |
| 销毁 | `Close()` → 回调 `onClose` → `Destroy(root)` → `root = null` | 随窗口一起销毁；句柄 `IsAlive` 变 false |
| 复活 | ❌ 不支持，重新 `CreateWindow` | ❌ 不支持，重新搭 |

`IsAlive` 判的是「`root` 非 null」（Unity 的伪 null 会在这里生效），`IsVisible` 再叠加 `root.activeSelf`。

### 1.5 皮肤（Style）与层（layer）怎么选

| 场景 | layerId | Style | 效果 |
|---|---|---|---|
| 店内界面（有 `StoreUIManager`） | `LAYER_META` | `Auto` | 纸片/meta 预制体，窗口挂 `StoreUI`，参与店内焦点 |
| 主菜单 | `LAYER_MENU` | `Auto` | 同上（`IsMetaLayer` 把 `menu` 也算 meta） |
| 与游戏自带调试窗口同款 | `LAYER_REAR` | `Auto` | game 预制体（游戏调试窗口用 `"rear"`） |
| 不想受场景锚点影响 | `LAYER_OVERLAY` | `Auto` | 自建 `CustomUIOverlayCanvas`（ScreenSpaceOverlay，order 900） |
| 机器面板同款（深色机械） | 任意 | `Machinery` | 由 `CustomUIMachineryStyle` 自绘 frame 与控件 |

> [ScriptMenuWindow.NewWindow](<../src/Storehand.Game/Menu/ScriptMenuWindow.cs#L205>) 在店内使用
> `LAYER_PAPER` 和 `Style.Meta`，让主窗口和对话框参与纸质窗口焦点排序并保留原有皮肤。
> 主菜单仍使用 `LAYER_MENU` 和 `Style.Auto`。

---

## 2. 类型总览（13 个顶层类型）

| 类型 | 基类 | 角色 | 需要直接接触 |
|---|---|---|---|
| `CustomUIManager` | `MonoBehaviour` | 单例；窗口注册表、层锚点、预制体、图片、提示 | ✅ 唯一入口 |
| `CustomUIBuilder` | `object` | 流式搭建器，维护父节点栈 | ✅ 主要 API |
| `CustomUIWindow` | `object` | 窗口句柄（`root`/`frame`/`elements`） | ✅ |
| `CustomUIElement` | `object` | 控件句柄（文本/图片/按钮/开关/滑条/输入/下拉/进度） | ✅ |
| `CustomUIWindowFrame` | `MonoBehaviour` | 窗口预制体骨架：`contentRoot`/`titleText`/`closeButton`/`dragHandle` | 间接 |
| `CustomUICanvasAnchor` | `MonoBehaviour` | 把 Canvas 子树注册成一个 layer id | 场景侧 |
| `CustomUIProgressBar` | `MonoBehaviour` | 进度条：`fillImage` + `label` | 间接 |
| `CustomUITooltipTrigger` | `MonoBehaviour` | 悬停提示触发器（`tooltipText`） | 间接 |
| `CustomUIDragForwarder` | `MonoBehaviour` | 把拖拽事件转发给 `UIDragHandler` | 少用 |
| `CustomUIMachineryStyle` | `object` | 机械皮肤工厂（自绘 frame/控件，不依赖 prefab） | 少用 |
| `CustomUIDebugPanel` | `object`（全静态） | F8 调试/Mod 菜单的注册表 | 可选 |
| `CustomUIDebugWindows` | `object` | 内置 sprite 字典 / 顾客字典查看器 | 参考 |
| `CustomUIItemSpawner` | `object` | 内置物品生成器窗口 | 参考 |

嵌套类型（有用的）：

| 嵌套类型 | 说明 |
|---|---|
| `CustomUIManager.Style` | 枚举：`Auto=0` / `Game=1` / `Meta=2` / `Machinery=3` |
| `CustomUIManager.ElementKind` | 枚举：14 种控件（见 §11） |
| `CustomUIManager.SpriteEntry` | `{ key, sprite }`，sprite 字典的序列化条目 |
| `CustomUIBuilder.TabContext` | `{ tabBar, pageHost, List<(Button,GameObject)> tabs }` |
| `CustomUIDebugPanel.PanelDef` | 面板定义：`id/title/categories/searchable/developerOnly/source/search/buttons/matchLabel` |
| `CustomUIDebugPanel.Entry` | 菜单项：`category/name/action/tall/source/info` |
| `CustomUIItemSpawner.Cell`、`.CellClickHandler` | 生成器的格子与点击（右键收藏、`C` 复制 id） |
| `CustomUIDebugWindows.CustomerEntry` | `id/displayName/spriteName/faction/cooldown/factoryFailed` |

> 其余 `<>c`、`<>c__DisplayClass*`、`<Xxx>d__*` 都是编译器生成的闭包/迭代器，
> 本文不展开；需要时用 §15 的命令看原始 dump。

---

## 3. `CustomUIManager`

### 3.1 常量与关键字段

| 成员 | 类型 | 说明 |
|---|---|---|
| `LAYER_FRONT` / `LAYER_PAPER` / `LAYER_REAR` / `LAYER_META` / `LAYER_MENU` / `LAYER_OVERLAY` | `const string` | 层 id，已核实取值：`"front"` / `"paper"` / `"rear"` / `"meta"` / `"menu"` / `"overlay"` |
| `windowPrefab` | GameObject | 窗口底板（含 `CustomUIWindowFrame`） |
| `labelPrefab` / `buttonPrefab` / `imagePrefab` / `togglePrefab` / `sliderPrefab` / `inputFieldPrefab` / `dropdownPrefab` / `progressBarPrefab` / `scrollViewPrefab` / `closeButtonPrefab` / `tooltipPrefab` | GameObject | game 皮肤控件预制体 |
| `metaButtonPrefab` / `metaDropdownPrefab` / `metaScrollViewPrefab` / `metaSeparatorPrefab` / `metaSliderPrefab` / `metaTMPElementPrefab` / `metaTMPHeaderPrefab` / `metaTMPWarningPrefab` / `metaTogglePrefab` / `metaCloseButtonPrefab` / `metaTextfieldPrefab` / `metaPanelPrefab` | GameObject | meta 皮肤控件预制体（**没有** meta 版 image / progressBar） |
| `spriteGreenCheck` / `spriteRedXMark` / `spriteMagnifier` / `spriteMagnifierHL` / `spriteWarning` / `spriteSetting` / `spriteSettingHL` / `spriteSteam` / `spriteFile` | Sprite | 内置小图标 |
| `optionUIPrefab` / `networkUIPrefab` / `newGameSpecializationPrefab` / `newGamePerksPrefab` / `newGameDifficultyPrefab` / `creditsPrefab` / `loadGamePrefab` | GameObject | 游戏自有界面（新游戏/设置/读档等），与 mod 无关 |
| `testMode` | bool | 勾选后 `Start()` 会建一个自检窗口 `CreateTestWindow` |

私有但影响行为：`overlayCanvas`、`anchors`、`windowsById`、`windowOrder`、`spriteDict`、
`metaSprites`、`tooltip*`、`holdRing*`、`consumedEscapeFrame`。

### 3.2 属性

| 属性 | 类型 | 说明 |
|---|---|---|
| `Instance` | `CustomUIManager`（静态） | `Awake` 里赋值并 `DontDestroyOnLoad`；重复实例会被销毁。**可能为 null**（场景里还没加载时） |
| `MetaSprites` | `IReadOnlyDictionary<string,Sprite>` | meta 精灵表（`meta_*` / `icons_*` key） |

### 3.3 窗口 API

| 方法 | 返回 | 行为 |
|---|---|---|
| `Window(id, title, layerId)`（静态） | `CustomUIBuilder` | `CreateWindow(..., null, Style.Auto)` 的简写；`Instance == null` 时报错并返回 null |
| `CreateWindow(id, title, layerId, windowPrefabOverride, style)` | `CustomUIBuilder` | 见 §1.2；同 id 旧窗口会先被关掉 |
| `BuildInto(container, useMetaPrefabs, id)` | `CustomUIBuilder` | 往**已有** `RectTransform` 里搭 UI；容器没有 `LayoutGroup` 时补一个 `VerticalLayoutGroup`（spacing 8）；合成窗口的 `id` 取 `id ?? container.name`，`layerId = null` |
| `GetWindow(id)` | `CustomUIWindow` | 查注册表，不命中返回 null |
| `IsOpen(id)` | bool | 窗口存在且 `IsVisible` |
| `CloseWindow(id)` | void | 找不到静默返回 |
| `CloseAllWindows()` | void | 先 prune，再逐个 `Close()`（遍历的是副本） |
| `GetElement(windowId, elementId)` | `CustomUIElement` | 窗口或元素不存在都返回 null（窗口不存在不报警、元素不存在会 `LogWarning`） |
| `NotifyWindowClosed(window)` | void | 内部用：从 `windowOrder` 与 `windowsById` 摘除 |

### 3.4 层 API

| 方法 | 返回 | 行为 |
|---|---|---|
| `IsMetaLayer(layerId)`（静态） | bool | 仅 `"meta"` 与 `"menu"` 为 true（`"overlay"` 是 false） |
| `GetLayerRoot(layerId)` | `RectTransform` | `ResolveAnchor(layerId)?.Root ?? OverlayRoot()` |
| `HasLayer(layerId)`（静态） | bool | `"overlay"` 恒 true；其余看 `anchors` 里是否有非空 anchor |
| `GetAvailableLayers()`（静态） | `List<string>` | 以 `"overlay"` 开头，再列出当前场景已注册的 anchor id |
| `AddScreenScaler(go)`（静态） | `CanvasScaler` | 给任意 Canvas 补标准缩放器：1920×1080、`matchWidthOrHeight = 0` |
| `RegisterAnchor(anchor)` / `UnregisterAnchor(anchor)` | void | `CustomUICanvasAnchor.OnEnable/OnDisable` 自动调用；同层重复注册会警告并保留最新 |

私有解析规则：`layerId` 为空 / `"overlay"` → 返回 null（上层落到 overlay）；
未知层 → `LogWarning "[CustomUI] No canvas anchor for layer 'x' in the current scene, using the overlay layer"` → overlay。

### 3.5 预制体与图片

| 方法 | 返回 | 行为 |
|---|---|---|
| `GetPrefab(kind, meta)` | `GameObject` | 先按 meta 表取，取不到回落到 game 表；再取不到返回 null（见 §11） |
| `SpawnElement(kind, parent, window, name)` | `GameObject` | `window.useMachineryStyle` 时走 `CustomUIMachineryStyle.Create`（失败再回落 prefab + `Reskin`）；否则 `Instantiate(GetPrefab(kind, window?.useMetaPrefabs))` 并改名为 `name` |
| `GetSprite(key)` / `GetSprite(key, quiet)` | `Sprite` | 见下方查找顺序；找不到且 `quiet == false` 时 `LogWarning` |
| `GetModSprite(modId, spriteKey)` / `(…, quiet)` | `Sprite` | 在 `ModLoader.Mods` 里按 id 找 `LoadedMod`，依次查 `Sprites`、`PaperSprites` |

`GetSprite` 的查找顺序（IL 实做）：

1. key 里含 `:` → 拆成 `modId:spriteKey` 交给 `GetModSprite`；
2. 本管理器的 `spriteDict`；
3. `SpriteDict.Instance.spriteDictionary`；
4. key 以 `meta_` 或 `icons_` 开头 → `MetaSprites`；
5. `PaperAssets.FindInCatalog(key)`；
6. 都没有 → 警告 + null。

### 3.6 提示框与按住环

| 方法 | 行为 |
|---|---|
| `ShowTooltip(text, owner)` | 懒建一个 `custom_ui_tooltip`（有 `tooltipPrefab` 用预制体，否则 `BuildDefaultTooltip` 现搭），宽度按文本自适应并夹在 360 内，`blocksRaycasts = false`，置顶后跟随 |
| `HideTooltip(owner)` | 仅当 owner 是当前所有者才隐藏 |
| `HasEscapeTarget()` | 当前是否存在「可见 + `closeOnEscape`」的窗口 |
| `ShowHoldRing(progress)` / `HideHoldRing()` | 长按确认的进度环（`HOLD_RING_SIZE` 私有常量） |

### 3.7 内部机制（不必调用，但解释了看到的现象）

| 成员 | 行为 |
|---|---|
| `Awake` | 单例去重 + `DontDestroyOnLoad` + 建 sprite 字典 + 建 overlay canvas + 挂 `SceneManager.sceneUnloaded` |
| `Start` | 仅 `testMode` 时建自检窗口 |
| `Update` | 每帧 `UpdateTooltip()` + `HandleEscape()` |
| `HandleEscape` | `KeyBindHelper.GetBackDown()` 为真才继续；`StoreUIManager.IsTextFieldFocused()` 为真则直接跳过；从 `windowOrder` **末尾**往前找第一个「存活 + 可见 + `closeOnEscape`」的窗口并 `Close()`，同时记录 `consumedEscapeFrame` |
| `EnsureOverlayCanvas` | 建 `CustomUIOverlayCanvas`：`ScreenSpaceOverlay`、`sortingOrder = 900`、`CanvasScaler` 1920×1080 `matchWidthOrHeight = 0`、`GraphicRaycaster` |
| `OnSceneUnloaded` | 只做 `PruneDeadWindows()`（**不会**主动关窗） |

---

## 4. `CustomUIBuilder`

### 4.1 属性

| 属性 | 类型 | 说明 |
|---|---|---|
| `Last` | `CustomUIElement` | 最近一次 `Add*`/`Begin*` 产生的元素；用来补细节（`b.Last.SetPreferredSize(...)`） |
| `Handle` | `CustomUIWindow` | 底层窗口（可在回调里 `b.Handle.Close()`） |
| `CurrentParent` | `RectTransform` | 栈顶，新元素挂这里 |
| `CurrentContainer` | `RectTransform` | 与 `CurrentParent` 完全相同（同一实现） |

### 4.2 窗口级设置（都返回 `this`，可链式）

| 方法 | 行为 |
|---|---|
| `SetSize(w, h)` | `window.Rect.sizeDelta = (w, h)`（`Rect` 为 null 时忽略） |
| `SetPosition(Vector2)` | `rect.anchoredPosition = value` |
| `Center()` | `anchoredPosition = zero` |
| `OnClose(Action)` | 写 `window.onClose`（`Close()` 时调用，异常被 try/catch 包住） |
| `SetCloseOnEscape(bool)` | 写 `window.closeOnEscape`（默认 false） |
| `SetDraggable(bool)` | 有 `frame.dragHandle` 就开关它；否则 `true` 且 root 上没有 `UIDragHandler` 时补一个 |
| `UseMetaPrefabs(bool)` | 强制 meta/game 预制体组（会覆盖 `Style.Auto` 的推断） |
| `UseMachineryStyle(bool)` | 强制机械皮肤 |
| `ClearContainer(RectTransform)` | 逐个「关闭 + 断父 + Destroy」容器现有子节点；用于原地清空重搭 |
| `RebuildLayout(RectTransform)` | `LayoutRebuilder.ForceRebuildLayoutImmediate` |
| `Show()` | `window.Show()`，**返回 `CustomUIWindow`**（之后就是窗口句柄的世界） |
| `GetWindow()` | `window.Hide()` 后**返回窗口**——「搭好但先别显示」 |

### 4.3 原子控件（都返回 `this`；产物看 `Last`）

| 方法 | Spawn 的 kind | 底层动作 |
|---|---|---|
| `AddLabel(text, id)` | `Label` | `SetText` |
| `AddHeader(text, id)` | `Header` | `SetText`（game 皮肤回落 labelPrefab，meta 皮肤有专用 header） |
| `AddWarning(text, id)` | `Warning` | `SetText` |
| `AddSeparator(id, verticalPadding)` | `Separator` | 无 padding 直接生成；>0 时先套一层 `separator_pad`（上下 padding） |
| `AddButton(text, onClick, id)` | `Button` | `SetText` + `OnClick` |
| `AddCloseButton(onClick, id)` | `CloseButton` | `OnClick`（onClick 可为 null） |
| `AddIconButton(sprite, size, onClick, highlightSprite, id)` | `CloseButton` | 设置 sprite、`size×size`；有高亮图时切 `SpriteSwap` 并写 highlighted/pressed，否则 `ColorTint`；最后 `OnClick` |
| `AddImage(sprite, w, h, id)` / `AddImage(spriteKey, w, h, id)` | `Image` | 可选 `SetSprite`；`w`/`h` > 0 时 `SetPreferredSize` |
| `AddToggle(label, initial, onChanged, id)` | `Toggle` | label 为空则**隐藏文本子物体**；`SetBool(initial, notify:false)`；`OnToggle` |
| `AddSlider(min, max, initial, onChanged, wholeNumbers, id)` | `Slider` | 写 `minValue`/`maxValue`/`wholeNumbers`；`SetFloat(initial,false)`；`OnSlider` |
| `AddInput(placeholder, initial, onChanged, id, onTyping)` | `Input` | 写 placeholder；`SetString(initial,false)`；`onChanged` → `OnInput`（提交/失焦），`onTyping` → `OnInputChanged`（逐字） |
| `AddDropdown(options, initialIndex, onChanged, id)` | `Dropdown` | `SetOptions` → `SetIndex(initial,false)` → `OnDropdown` |
| `AddProgressBar(initial, id)` | `ProgressBar` | `SetProgress(initial, null)` |
| `AddSpace(pixels)` | 无 | 加 `LayoutElement`：父是 `HorizontalLayoutGroup` 时设 `preferredWidth`，否则 `preferredHeight` |
| `AddFlexibleSpace()` | 无 | 同上，设 `flexibleWidth/Height = 1`（把剩余空间吃掉） |
| `WithTooltip(text)` | 无 | 给 `Last` 挂 `SetTooltip(text)` |

`Spawn` 的命名规则：`"<kind 小写>_<id>"`，没 id 时只用 kind 小写（如 `button`、`label`）。

### 4.4 容器（`Begin*` push，`End` pop）

| 方法 | 创建 | 布局 |
|---|---|---|
| `BeginRow(spacing, alignment)` | `row` | `HorizontalLayoutGroup` + `ConfigureGroup` |
| `BeginColumn(spacing, alignment)` | `column` | `VerticalLayoutGroup` + `ConfigureGroup` |
| `BeginPanel(w, h, alignment, padding, spacing, id)` | 优先 `Panel` 预制体（`panel_<id>`），没有就自建 `panel` 容器 | `VerticalLayoutGroup`，四边 padding = `round(padding)`；`w>0` → `min/preferredWidth=w, flexibleWidth=0`，否则 `flexibleWidth=1`；`h>0` 同理 |
| `BeginGrid(columns, cellW, cellH, spacing)` | `grid` | `GridLayoutGroup`：`FixedColumnCount`、`cellSize`、`spacing` |
| `BeginScroll(height)` | `ScrollView` 预制体（`scroll`） | `LayoutElement.preferredHeight = height`、`flexibleWidth = 1`；父节点设为 `ScrollRect.content` |
| `BeginScrollFlexible(minHeight)` | 同上 | `minHeight = minHeight`、`flexibleHeight = 1`、`flexibleWidth = 1` |
| `BeginTabs(spacing)` | `tabs`（Vertical）+ `tab_bar`（Horizontal）+ `tab_pages`（Vertical） | 生成 `TabContext` 压栈 |
| `BeginTab(name)` | 在 `tab_bar` 里生成按钮 `tab_<name>`，在 `tab_pages` 里生成页面 `page_<name>` | 自动写按钮文字、绑定点击切页；选中页的按钮会被设成 `interactable = false`（其余可点） |
| `EndTabs()` | 弹出 `TabContext` → `End()` 退出页面 → 默认选中第 0 页 | 未 `BeginTabs` 时警告并返回 |
| `End()` | pop | 见 §1.3 |

`BeginScroll*` 的两个兜底：没有 `scrollViewPrefab` → 报错并退化成 `BeginColumn(4)`；
预制体里没有 `ScrollRect`/`content` → 报错并把父节点设为滚动视图自身。

### 4.5 布局规则（`ConfigureGroup`，所有 `Begin*` 共用）

```
spacing               = 传入值
childControlWidth     = true      // 由父级控制宽度
childControlHeight    = true
childForceExpandWidth  = false    // 不强行撑满
childForceExpandHeight = false
childAlignment        = 传入的 TextAnchor
```

推论：子控件的尺寸由 `LayoutElement` 决定 → 用 `SetPreferredSize` / `SetFixedWidth` / `SetFlexible`
或直接 `b.Last.SetPreferredSize(w,h)`；不设就取预制体自身尺寸。

### 4.6 `TMP_InputField` 自身就是 `ILayoutElement`：正文会反向撑高父布局

`AddInput` 生成的输入框根节点上不只有 uGUI 的 `LayoutElement`；`TMP_InputField`
本身也实现了 `ILayoutElement`。反编译 `Unity.TextMeshPro.dll` 得到的取值：

| 成员 | 取值 | 备注 |
|---|---|---|
| `layoutPriority` | `1` | 与 `LayoutElement` 的默认值**相同** |
| `preferredHeight` | `m_TextComponent.preferredHeight + 视口上下偏移 + m_LayoutGroup.padding.vertical` | 随正文字数线性增长 |
| `flexibleHeight` | `-1` | 不会自己吸收剩余空间 |
| `minHeight` | `0` | |

uGUI 的 `LayoutUtility.GetLayoutProperty` 在优先级相同时取**较大值**（反编译 IL：
`priority > maxPriority` 才替换来源，`priority == maxPriority` 时只保留更大的属性值），所以：

```csharp
editor.SetPreferredSize(640f, 360f);   // LayoutElement.preferredHeight = 360
```

**并不能固定输入框高度**。正文一多，`TMP_InputField.preferredHeight` 会超过 360，
成为父 `VerticalLayoutGroup` 看到的有效 preferred height。

更关键的是 `LayoutGroup.SetChildrenAlongAxis` 在**总 preferred 超过容器高度**时，
并不是只压缩可伸缩项，而是对每个子项统一执行：

```csharp
minMaxLerp = Mathf.Clamp01((size - totalMin) / (totalPreferred - totalMin));
childSize  = Mathf.Lerp(min, preferred, minMaxLerp) + flexible * multiplier;
```

于是标题行、按钮行、状态行都会按同一个 `minMaxLerp` 向自己的 `minHeight` 收缩。
如果这些行只调了 `SetPreferredSize` 而没设 `minHeight`，`minHeight` 实际是 0，
就会看到“标题栏和按钮栏被压扁”。

修复原则（`ScriptMenuWindow.BuildRightColumn` 已采用）：

1. 输入框根节点的 `LayoutElement.layoutPriority` 提到 **2**，压过 `TMP_InputField`（1）：
   高度只认 `preferredHeight = 360` / `flexibleHeight = 1`，正文再长也只在自己的矩形里滚动。
2. 固定高度的行给内容控件同时设 `minHeight = preferredHeight`
   （标题 26、按钮 40、状态 44）。这样该行的 `LayoutGroup` 算出的 min 与 preferred 相等，
   父布局再挤也挤不动。
3. 可伸缩的编辑器设一个 `minHeight`（例如 160）；窗口异常变小时先压它，不压按钮/状态栏。

> 通用结论：凡是把 `AddInput` 放进 `BeginColumn` / `BeginPanel` 并希望固定高度的场景，
> 都要处理这条冲突；只写 `SetPreferredSize` 不够。TMP 的 `flexibleHeight` 返回 `-1`，
> 也是为什么必须显式设 `flexibleHeight = 1` 输入框才会吸收剩余高度。

---

## 5. `CustomUIWindow`

| 成员 | 类型 | 说明 |
|---|---|---|
| `id` | string | 窗口 id（全局唯一键） |
| `layerId` | string | 建窗时用的层（`BuildInto` 合成的窗口为 null） |
| `root` | GameObject | 窗口根节点；`Close()` 后置 null |
| `frame` | `CustomUIWindowFrame` | 骨架（可能为 null，此时内容直接放 root） |
| `closeOnEscape` | bool | 默认 **false** |
| `useMetaPrefabs` / `useMachineryStyle` | bool | 皮肤开关（由 `Style` 推出，可被 builder 改写） |
| `onClose` | `Action` | `Close()` 时调用 |
| `IsAlive` | bool（属性） | `root != null` |
| `IsVisible` | bool（属性） | `root != null && root.activeSelf` |
| `Rect` | `RectTransform`（属性） | `root.transform as RectTransform` |
| `ContentRoot` | `RectTransform`（属性） | `frame?.contentRoot ?? Rect`，即默认父节点 |

| 方法 | 行为 |
|---|---|
| `RegisterElement(element)` | id 为空直接忽略；重复 id 警告 `"Window 'x' already has an element 'y', overwriting"` 并覆盖 |
| `Get(elementId)` | 查 `elements`；没有则 `LogWarning` 并返回 null |
| `Show()` | `root.SetActive(true)` + `BringToFront()` |
| `Hide()` | `root.SetActive(false)`（窗口仍在注册表里） |
| `Toggle()` | 可见则 `Hide`，否则 `Show` |
| `Close()` | `NotifyWindowClosed` → 调 `onClose`（异常被 catch 并记 `"[CustomUI] onClose of window '{0}' threw: {1}"`）→ `Destroy(root)` → `root = null` |
| `SetTitle(text)` | 禁用 `titleText` 上的 `LocalizeStringEvent` 后写文本 |
| `SetSize(w, h)` / `SetPosition(v)` / `Center()` | 改 `rect` 的 `sizeDelta` / `anchoredPosition` |
| `BringToFront()` | `transform.SetAsLastSibling()` |

---

## 6. `CustomUIElement`

### 6.1 组件槽位（`Bind` 时用 `GetComponentInChildren` 抓第一个）

| 字段 | 类型 | 备注 |
|---|---|---|
| `root` | GameObject | 元素根节点 |
| `text` | `TextMeshProUGUI` | |
| `image` | `Image` | |
| `button` | `Button` | |
| `toggle` | `Toggle` | |
| `slider` | `Slider` | |
| `input` | `TMP_InputField` | 绑定时若没有 `TMPInputFieldLocalizer` 会补一个（字体角色默认） |
| `dropdown` | `TMP_Dropdown` | |
| `progressBar` | `CustomUIProgressBar` | |
| `id` | string | 空串表示未登记 |

### 6.2 方法

**通用**

| 方法 | 说明 |
|---|---|
| `IsAlive` / `Rect` | 基于 `root` |
| `SetVisible(bool)` | `root.SetActive` |
| `SetInteractable(bool)` | 对 button/toggle/slider/input/dropdown 设 `interactable`；若按钮是 `SpriteSwap` 且没配 `disabledSprite`，额外用 `CanvasGroup` 做 `alpha 0.45` + 关 `blocksRaycasts` |
| `SetPreferredSize(w, h)` | 加/取 `LayoutElement`，仅对 > 0 的分量写 `preferred*` |
| `SetFixedWidth(w)` | `minWidth = preferredWidth = w`，`flexibleWidth = 0` |
| `SetFlexible(w, h)` | 对 >= 0 的分量写 `flexible*` |

**文本 / 图片**

| 方法 | 说明 |
|---|---|
| `SetText(string)` / `GetText()` | `TMP_Text.text` |
| `SetTextColor(Color)` | 文本颜色 |
| `SetSprite(Sprite)` / `SetSprite(string key)` | 后者经 `CustomUIManager.GetSprite` 查表，查不到静默忽略 |
| `SetImageColor(Color)` | `image.color` |
| `SetTooltip(string)` | 补 `CustomUITooltipTrigger` 并写文案；同时把 text/image 的 `raycastTarget` 设为 true |

**按钮**

| 方法 | 说明 |
|---|---|
| `OnClick(Action)` | `button.onClick.AddListener(...)`（**只加不移除**；重复调用会叠多次） |

**开关 / 滑条 / 输入 / 下拉**

| 方法 | 说明 |
|---|---|
| `GetBool()` / `SetBool(value, notify)` | `notify=false` 走 `SetIsOnWithoutNotify`，`true` 走 `isOn`（会触发 `onValueChanged`） |
| `OnToggle(Action<bool>)` | 监听 `onValueChanged` |
| `GetFloat()` / `SetFloat(value, notify)` | 同上，`SetValueWithoutNotify` |
| `OnSlider(Action<float>)` | |
| `GetString()` / `SetString(value, notify)` | `notify=false` 走 `SetTextWithoutNotify` |
| `OnInput(Action<string>)` | `onEndEdit`（回车/失焦） |
| `OnInputChanged(Action<string>)` | `onValueChanged`（逐字） |
| `GetIndex()` / `SetIndex(index, notify)` / `SetOptions(IList<string>)` / `OnDropdown(Action<int>)` | `SetOptions` 会先 `ClearOptions` |

**进度条**

| 方法 | 说明 |
|---|---|
| `SetProgress(normalized, labelText)` | 写 `progressBar.SetProgress`；`labelText` 非空时同时写 label |

### 6.3 缺失组件的处理

所有 setter 先检查目标组件；缺失时：

```
[CustomUI] Element '<id>' has no <text component|button|toggle|slider|input field|dropdown|progress bar|image component>, call ignored
```

打一条 `LogWarning` 后**静默返回**（不抛异常、不改状态）。所以「调用没效果」时先看日志。

---

## 7. 运行时小组件

| 类型 | 字段 | 方法 / 行为 |
|---|---|---|
| `CustomUIWindowFrame` | `contentRoot`、`titleText`、`closeButton`、`dragHandle` | 无自有方法；`CreateWindow` 靠它接内容根、标题与关闭按钮 |
| `CustomUIProgressBar` | `fillImage`、`label` | `SetProgress(p)`：`Clamp01`；`Image.type == Filled` 时写 `fillAmount`，否则改 `localScale.x`。`SetLabel(text)` |
| `CustomUITooltipTrigger` | `tooltipText` | `OnPointerEnter` → `manager.ShowTooltip(text, this)`；`OnPointerExit` → `HideTooltip(this)`；`OnDisable` 兜底隐藏 |
| `CustomUIDragForwarder` | `target: UIDragHandler` | 把 `OnInitializePotentialDrag/OnBeginDrag/OnDrag/OnEndDrag` 原样转发给目标（用于「内容盖住拖拽把手」的滚动列表） |
| `CustomUICanvasAnchor` | `layerId`、`customRoot`、`attachStoreUI`、`isPaperUI` | `Root => customRoot ?? transform`；`OnEnable` 注册、`OnDisable` 注销。`attachStoreUI` 让窗口根挂 `StoreUI`（并入店内 UI 焦点）；`isPaperUI` 再补 `PaperPanelFocusStamp` |

---

## 8. `CustomUIMachineryStyle`

机械/机器面板皮肤，**不依赖 prefab**，直接按 `CHROME_ATLAS` 图集和设计尺寸现搭控件。
`Style.Machinery` 时窗口 frame 与所有元素都走它。

| 成员 | 类型 | 说明 |
|---|---|---|
| `SCALE` | float | 整体缩放 |
| `CloseNormal` / `CloseHover` | Sprite（属性） | 关闭按钮两态 |
| `BodySize` / `ButtonTextSize` / `TitleSize` | float（属性） | 字号 |
| `ButtonHeight` / `CloseSize` / `ContentPad` | float（属性） | 尺寸 |
| `Font()` | `TMP_FontAsset` | 皮肤字体 |
| `CreateFrame(parent)` | GameObject | 生成窗口底板（自动补 `CustomUIWindowFrame`） |
| `Create(kind, parent)` | GameObject | 按 `ElementKind` 现搭一个控件 |
| `Reskin(go)` | void | 把已有控件重新套皮（`SpawnElement` 在机械皮肤下会调用） |

私有：`CreateText/CreateButton/CreateCloseButton/CreateImage/CreateToggle/CreateSlider/CreateSeparator/CreatePanel/CreateProgressBar`、`NewRect/Stretch/Sliced/Flat/SpriteSwap/InitText`。

---

## 9. `CustomUIDebugPanel`（F8 调试菜单 / Mod 菜单）

全静态类（所有方法都是 `static`），负责「往游戏调试菜单里加按钮 / 加整块面板」。
分类是 `const string`，值如下（`Add` 里传的就是这些字符串）：

| 常量 | 值 | 常量 | 值 |
|---|---|---|---|
| `CATEGORY_STORE` | `Store` | `CATEGORY_MODDING` | `Modding` |
| `CATEGORY_COMMAND` | `Command` | `CATEGORY_MARKETING` | `Marketing` |
| `CATEGORY_SPAWN` | `Spawn` | `CATEGORY_MARKETING_SCENE` | `Scene` |
| `CATEGORY_SPECIAL` | `Special` | `CATEGORY_MARKETING_KITS` | `Kits` |
| `CATEGORY_STORY_BUTCHER` | `Butcher` | `CATEGORY_MARKETING_ITEMS` | `Items` |
| `CATEGORY_STORY_LOU` | `Lou` | `CATEGORY_MARKETING_CUSTOMERS` | `Customers` |
| `CATEGORY_STORY_ELEANOR` | `Eleanor` | `CATEGORY_STORY_SERPICO` | `Serpico` |
| `CATEGORY_STORY_DAYS` | `Story Days` | `MAX_PANEL_CATEGORIES` | `6` |

另有窗口 id 常量：`WINDOW_ID`、`MODDING_WINDOW_ID`、`MARKETING_WINDOW_ID`、`STORY_WINDOW_ID`。

| 方法 | 返回 | 行为 |
|---|---|---|
| `Add(category, name, action, tall, source, info)` | void | 加一条菜单项。分类不在 `CATEGORIES` 里 → 警告 `"unknown category 'x' for 'y', using Special"` 并改成 `Special`；`source` 非空且该 mod 分类已注册时，分类会被改写为 mod 专属分类。`source` 是 mod id（用于「删掉某 mod 的所有条目」）；`info` 是条目上的说明气泡 |
| `Remove(source)` | int | 删掉某 mod（source）注册的所有条目，返回删除条数 |
| `AddPanel(id, title, categories, source, searchable)` | bool | 注册一整块面板（**若它原本已打开，则保持打开**）。`source` 与 `id` 必填，否则报错 `"AddPanel needs a source (the mod id) and a panel id"` 返回 false。窗口 id 会加 mod 前缀；`categories` 逐项清洗、去重，最多 6 个（超出只警告 `"more than 6 categories, … skipped"`），`Marketing` 仅在 `DevTools.IsFullEnabled` 时保留；一个可用分类都没有时报错 `"no usable category, panel not registered"` 返回 false |
| `RemovePanel(id, source)` | bool | 反注册 |
| `OpenPanel(id, source)` | bool | 按 `source + id` 找到面板并 `Open` |
| `OpenModdingPanel()` / `OpenMarketingPanel()` / `OpenStoryPanel()` / `Toggle()` / `Open()` | void | 打开内置面板 |
| `ForwardDragsToWindow(window)` / `SetBackgroundAlpha(window, a)` / `ConfigureColumnScroll(content, width, spacing)` | void | 面板内部美化工具，可复用 |

内部：`Add` 之后若面板正开着会 `RebuildIfOpen()`；`registered/registering` 用于防止重复注册时反复重建。

---

## 10. 内置调试窗口（参考，不是通用 API）

| 类型 | 作用 | 关键成员 |
|---|---|---|
| `CustomUIItemSpawner` | 物品生成器：分类/搜索/收藏/最近、图标分帧加载、右键收藏、悬停按 `C` 复制 id 到剪贴板 | `WINDOW_ID`；`Toggle()`、`Open()`；私有 `RebuildList/BuildShownIdentifiers/Matches/Spawn/FillIcons/ResolveIcon/AddRecent/ToggleFavorite/FlushSave/…`；嵌套 `Cell{identifier,root,image,label}`、`CellClickHandler` |
| `CustomUIDebugWindows` | 两个查看器：`OpenSpriteDictViewer()`（sprite 字典，按分组/搜索/缩放）与 `OpenCustomerDictViewer()`（顾客立绘 + 阵营队列） | 私有 `ApplyScale/MakeSpriteCellInteractive/BuildGroups/GetCustomerEntries/ResolveCustomerSprite/…`；嵌套 `CustomerEntry` |

两者都建在 `LAYER_REAR`（`"rear"`）上，属于游戏开发者工具，不适合当作 mod 的 UI 基础；
但它们的代码是「大量控件 + 滚动 + 分页」的现成范例。

---

## 11. `ElementKind` ↔ 预制体映射

| kind | 值 | game 皮肤 | meta 皮肤 | 说明 |
|---|---|---|---|---|
| `Label` | 0 | `labelPrefab` | `metaTMPElementPrefab` | |
| `Button` | 1 | `buttonPrefab` | `metaButtonPrefab` | |
| `CloseButton` | 2 | `closeButtonPrefab` | `metaCloseButtonPrefab` | 图标按钮也走它 |
| `Image` | 3 | `imagePrefab` | **无** → 回落 game | meta 没有图片预制体，风格会混 |
| `Toggle` | 4 | `togglePrefab` | `metaTogglePrefab` | |
| `Slider` | 5 | `sliderPrefab` | `metaSliderPrefab` | |
| `Input` | 6 | `inputFieldPrefab` | `metaTextfieldPrefab` | |
| `Dropdown` | 7 | `dropdownPrefab` | `metaDropdownPrefab` | |
| `ProgressBar` | 8 | `progressBarPrefab` | **无** → 回落 game | 同上 |
| `ScrollView` | 9 | `scrollViewPrefab` | `metaScrollViewPrefab` | |
| `Header` | 10 | `labelPrefab` | `metaTMPHeaderPrefab` | game 皮肤下就是普通 label |
| `Warning` | 11 | `labelPrefab` | `metaTMPWarningPrefab` | 同上 |
| `Separator` | 12 | **无** | `metaSeparatorPrefab` | game 皮肤下会被跳过（日志报错） |
| `Panel` | 13 | **无** | `metaPanelPrefab` | game 皮肤下由 `BeginPanel` 自建普通容器兜底 |

---

## 12. 层与锚点

| 常量 | 值（id） | 典型位置 | 备注 |
|---|---|---|---|
| `LAYER_FRONT` | `front` | 店面 HUD 前景 | 常量值已核实 |
| `LAYER_PAPER` | `paper` | 纸质文档层 | 常量值已核实；与 `CustomUICanvasAnchor.isPaperUI` 配套 |
| `LAYER_REAR` | `rear` | 游戏自带调试窗口 | 常量值已核实；调试窗口实建在此层 |
| `LAYER_META` | `meta` | 店内 meta（纸片）UI | 常量值已核实；`IsMetaLayer` 判定为 meta |
| `LAYER_MENU` | `menu` | 主菜单 | 常量值已核实；`IsMetaLayer` 判定为 meta |
| `LAYER_OVERLAY` | `overlay` | 兜底 overlay canvas | 常量值已核实；`EnsureOverlayCanvas` 建，`sortingOrder = 900` |

`CustomUICanvasAnchor` 的四个字段决定行为：

| 字段 | 作用 |
|---|---|
| `layerId` | 注册名；为空则不注册 |
| `customRoot` | 窗口挂载点（为空用自身 transform） |
| `attachStoreUI` | 为 true 时给窗口根加 `StoreUI`（并入店内 UI 的输入/焦点体系） |
| `isPaperUI` | 为 true 时写入 `StoreUI.isPaperUI` 并补 `PaperPanelFocusStamp`（纸片面板聚焦标记） |

> 具体某个场景有哪几层，用 `CustomUIManager.GetAvailableLayers()` 在运行时打印最准。

---

## 13. 菜谱

### 13.1 最小窗口

```csharp
CustomUIManager ui = CustomUIManager.Instance;
if (ui == null) { ShLog.Warn("no CustomUIManager"); return; }

CustomUIBuilder b = ui.CreateWindow("mymod.settings", "模组设置",
    CustomUIManager.LAYER_META, null, CustomUIManager.Style.Auto);

b.SetSize(640f, 420f).Center()
 .SetDraggable(true)
 .SetCloseOnEscape(true)      // 默认 false，别忘
 .OnClose(() => ShLog.Info("window closed"));

b.AddHeader("常规", "h");
b.AddLabel("这里只有两个按钮。", "hint");
b.AddSeparator("sep", 6);

b.BeginRow(8f, TextAnchor.MiddleRight);
b.AddButton("保存", Save, "save");
b.AddButton("取消", () => b.Handle.Close(), "cancel");
b.End();

CustomUIWindow win = b.Show();   // Show 返回窗口；之后都用 win
```

### 13.2 表单（开关 / 滑条 / 输入 / 下拉 / 进度）

```csharp
b.AddToggle("启用", _enabled, v => _enabled = v, "enabled");
b.AddSlider(0f, 10f, _budget, v => _budget = v, false, "budget");
b.AddInput("名称…", _name, v => _name = v, "name", v => _draft = v);
b.AddDropdown(new[] { "覆盖", "跳过", "询问" }, _mode, i => _mode = i, "mode");
b.AddProgressBar(0f, "progress");

CustomUIWindow win = b.Show();
// 之后按需更新（不用重建）
win.Get("progress").SetProgress(0.42f, "42%");
win.Get("enabled").SetBool(false, false);   // 不触发 onChanged
```

### 13.3 分页

```csharp
b.BeginTabs(6f);

b.BeginTab("脚本");
b.AddLabel("…脚本列表…", "tab1.body");
b.End();                       // 结束当前页

b.BeginTab("日志");
b.AddLabel("…日志…", "tab2.body");
b.End();

b.EndTabs();                   // 收尾，默认选中第 0 页
```

### 13.4 滚动列表

```csharp
b.BeginScrollFlexible(420f);           // 高度自适应（minHeight 420）
for (int i = 0; i < _names.Count; i++)
{
    int captured = i;                  // 闭包捕获，别直接用 i
    b.AddButton(_names[i], () => Select(captured), "row" + i);
    b.Last.SetPreferredSize(220f, 32f);
}
b.End();
```

> 固定高度用 `BeginScroll(420f)`；两者都会把父节点切到 `ScrollRect.content`，
> 所以里面的元素是「滚动内容」而不是窗口直接子级。

### 13.5 两栏布局 + 网格

```csharp
b.BeginRow(12f, TextAnchor.UpperLeft);

b.BeginPanel(272f, 540f, TextAnchor.UpperLeft, 8f, 6f, "left");
b.BeginGrid(2, 120f, 40f, 8f);
b.AddButton("新建", NewScript, "new");
b.AddButton("刷新", Refresh, "refresh");
b.End();                       // 退出 grid
b.BeginScrollFlexible(470f);
/* …列表… */
b.End();                       // 退出 scroll
b.End();                       // 退出 panel

b.BeginColumn(8f, TextAnchor.UpperLeft);   // 右栏
/* …编辑器… */
b.End();                       // 退出 column

b.End();                       // 退出 row
```

### 13.6 图片与 Mod 图片

```csharp
// 内置 key（spriteDict / SpriteDict / meta_* / icons_* / PaperAssets）
b.AddImage("icons_lock", 32f, 32f, "lockIcon");

// mod 自带 sprite：先 "modId:key"，也接受分开调用
Sprite s = ui.GetModSprite("storehand", "tab_icon");
if (s != null) b.AddImage(s, 24f, 24f, "modIcon");

b.AddIconButton(closeSprite, 28f, Close, closeHoverSprite, "x");
```

### 13.7 刷新 / 重建（窗口是一次性的）

```csharp
private CustomUIWindow _window;

void Rebuild()
{
    if (_window != null && _window.IsAlive) _window.Close();   // 幂等
    _window = Build().Show();
}
```

只想换内容、不换窗口时，可以原地清空（`b` 只要窗口还活着就还能继续往同一窗口加元素）：

```csharp
b.ClearContainer(win.ContentRoot);   // 旧元素全部 Destroy
b.AddLabel("新内容", "c1");
b.RebuildLayout(win.ContentRoot);
```

⚠️ 但 `win.elements` 里仍留着旧 id 的句柄：**同 id 重新 Add 会覆盖**（并打警告），
不同 id 的旧句柄则变成死引用。元素结构变化大时，整窗重建更省心。

### 13.8 挂进 F8 调试菜单

```csharp
// 单条按钮
CustomUIDebugPanel.Add(CustomUIDebugPanel.CATEGORY_MODDING,
    "Storehand: 打开脚本管理器", OpenMenu, false, "storehand", "管理 .pssh 脚本");

// 整块面板（已打开时保持打开；首次注册不会自己弹出来）
CustomUIDebugPanel.AddPanel("scripts", "Storehand 脚本",
    new[] { CustomUIDebugPanel.CATEGORY_MODDING }, "storehand", true);

// 卸载时按 mod id 清理
CustomUIDebugPanel.Remove("storehand");
```

---

## 14. 坑与约定

1. **`End()` 必须配对**。`Count <= 1` 时只打警告不抛异常
   （`"[CustomUI] End() called with no open container"`），多按几次 `End` 不会崩，但结构会错。
2. **窗口一次性**。`Close()` 会 `Destroy(root)`；关掉后 `win.Get(...)` / `element.SetText(...)`
   全部失效。判断用 `IsAlive` / `IsVisible`。
3. **同 id 重建会自动关旧窗**，所以「打开」可以写成无脑 `CreateWindow(...).Show()`。
4. **`closeOnEscape` 默认 false**，且 `HandleEscape` 在「文本输入框聚焦」时会整体跳过
   （`StoreUIManager.IsTextFieldFocused()`）——自有输入框想独占 Esc 时要自己处理。
5. **重复 id 会覆盖**：`RegisterElement` 打警告后覆盖；`Get` 拿到的是最后一个。
6. **没有预制体的 kind**：`Spawn` 打 `"[CustomUI] No prefab assigned for '<kind>' on CustomUIManager, element skipped"`，
   返回一个 `root == null` 的句柄；后续 setter 只再打一条 `has no <x>` 警告。
   game 皮肤下 `Separator` 必然如此（见 §11）。
7. **meta 皮肤没有 image / progressBar 预制体**，会静默回落到 game 预制体 → 同窗混搭风格。
8. **尺寸靠 `LayoutElement`**：所有容器都 `childControlWidth/Height = true`、不 force expand，
   不设 `preferred*` 就按预制体原尺寸排。
9. **`OnClick` 只加不移**。重复构建同一回调会叠加；重建窗口时旧窗口销毁所以通常无感。
10. **`onClose` 有 try/catch，`onClick` 没有**：按钮回调里抛异常会中断该次 UI 派发并在控制台留栈。
11. **文本输入与导航**：`ScriptMenuWindow` 打开窗口时把 `EventSystem.current.sendNavigationEvents = false`，
    否则 Tab/方向键会被 UGUI 导航吃掉（见 [ScriptMenuWindow.cs:152](<../src/Storehand.Game/Menu/ScriptMenuWindow.cs#L152>)）。
12. **tooltip 需要 raycastTarget**：`SetTooltip` 会自动把 text/image 的 `raycastTarget` 打开；
    如果外层套了 `CanvasGroup` 且 `blocksRaycasts = false`，提示不会触发。
13. **`ScrollView` 兜底**：预制体缺 `ScrollRect`/`content` 时只报错并退化，元素会直接排在滚动视图根上。
14. **场景卸载不会关窗**：`OnSceneUnloaded` 只 `PruneDeadWindows()`；跟场景绑定的 mod 窗口要自己关。
15. **`AddInput` 的高度不是 `SetPreferredSize` 说了算**：`TMP_InputField` 本身是
    `ILayoutElement`（priority 1、`preferredHeight` 随正文增长），详见 §4.6。
    放进固定高度的 `BeginPanel`/`BeginColumn` 时，必须把根节点 `LayoutElement`
    的 `layoutPriority` 提到 2，并给相邻固定行设 `minHeight = preferredHeight`，
    否则正文一长就会把标题/按钮栏一起压扁。
16. **Window ContentRoot 的水平内边距是 4px**：`CustomUIWindowFrame.ContentRoot` 上的
    `VerticalLayoutGroup` 左右各留 4px，所以可用行宽是 `ContentRoot.rect.width - 8`。
    按 `rect.width` 把两栏排满时，右侧会整体超出 8px 并被内容裁切，表现为右侧内边距消失；
    `ScriptMenuWindow` 用 `WindowContentPadding` 与 `MainRowWidth` 计算右栏宽度来避免这个问题。

---

## 15. 复现与定位

```powershell
cd tools/Dump
$asm = "D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll"

# 全部 CustomUI* 类型结构（本文 §2~§12 的原始材料）
.\Dump.exe $asm CustomUI > customui_raw.txt

# 单个类型
.\Dump.exe $asm CustomUIElement

# 单个方法 IL（行为结论来源）
.\Dump.exe $asm -il:CustomUIBuilder.Show
.\Dump.exe $asm -il:CustomUIManager.CreateWindow
.\Dump.exe $asm -il:CustomUIDebugPanel.Add

# 搜字符串 / 字段引用
.\Dump.exe $asm -str:custom_window_
.\Dump.exe $asm -field:contentRoot
```

- 生成的 `*.txt` 已被 `.gitignore` 忽略（见 [tools/Dump/README.md](<../tools/Dump/README.md>)）；
  需要长期保留的结论请摘进本文，而不是提交整份 dump。
- 类型清单快照：`tools/Dump/types_new.txt` 中 `CustomUI` 共 63 行（含编译器生成类型）。

---

## 附：本文未展开的成员

以下成员存在但属于实现细节 / 编译器生成，未列入正文：

- `CustomUIBuilder` 的私有 `Spawn` / `NewChild` / `ConfigureGroup` / `BeginScrollInternal` / `SelectTab`；
- 各类型的 `<>c`、`<>c__DisplayClass*`、`<Xxx>d__*`（闭包与协程状态机）；
- `CustomUIDebugPanel` / `CustomUIItemSpawner` / `CustomUIDebugWindows` 的私有构建与美化方法
  （`BuildCategoryColumn`、`AddEntryButton`、`ConfigureScroll`、`StyleButton`、`FillIcons`…）。

需要时用 §15 的 `-il:` 命令逐个查看。
