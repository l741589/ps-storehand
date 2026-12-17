# 开发与测试计划（v1.0）

> **有效范围（2026-12-18）｜测试参考与历史记录**
>
> 复查旧版根寻址可读下方 v0.40 增量测试。§4–7 可按需查测试分层、夹具、用例编号及构建方法。运行前以仓库现有测试和工具参数为准。
> §0–3 的接口草案、§8–11 的阶段门禁与决策、§12 起的历次实测和进度记录均有版本限制。旧语法、跨帧预算、旧测试通过数不能用作新版要求或通过证明。
> 新版选择器用例以 [统一选择器设计 §12](SELECTOR_DESIGN.md) 为准，事件回调内同步完成的要求见 [脚本规范 §9.1](SCRIPT_SPEC.md)。历史验收环境见 [ACCEPTANCE.md](ACCEPTANCE.md)。

## v0.40 根寻址增量测试

- 开发构建用 `-Suite roots`。检查当前场景、未知场景空集、安装槽与内部库存、机器 role、卡死模块、不可达作用域。营业和发明家绑定用例仅替换测试选择器的场景，未改变游戏位置。
- 写入测试单独使用 `rootmove:<当前槽号>`，先核对并备份该槽。只在槽号匹配且店内库存可达时执行。检查磁带机显式栏取出及原生自动放回、库存锁与单件往返。不会主动保存，物品格位可能改变。
- `selector` 用于选择器回归。对新地点再实测场景切换和返回，确认取放权限重新计算。
- 以下为历史计划。

> **定位**：本文只讲「怎么分块开发、每块怎么单独测、最后怎么拉通」，不含实现代码。
> 语言语法以 `docs/SCRIPT_SPEC.md`（**v0.41**）为准，字段扩展以 `docs/PROVIDER_SPEC.md`（v0.2）为准。
> v0.41 事件契约已同步到 Core 事件表、编译器与 Core 测试；本文中其余旧事件名、六种时机词与 `test` 旧用例是 v0.40 历史计划基线，不再作为当前语法依据。
> **注意**：v0.31–v0.39 是一次语言重写（memory/take-to/within/itemRef/cell/动词/虚拟根/test 事件）；
> 旧代码仍按 v0.30 语义运行，迁移进度见 §30。
>
> **替代关系**：本文替代 `docs/PLAN.md` §9 的旧阶段计划；`docs/PLAN.md` 保留为早期决策记录。
>
> **另见**：`docs/SCRIPT_MANAGER_DESIGN.md` 是脚本管理器（玩家界面）设计稿（已定稿）；
> 本文的开发/测试门禁不包含界面设计本身。
>
> **命名与快捷键（2026-12-12 更新）**：原“I 菜单”已改名为**脚本管理器**；
> 打开快捷键默认 `I`，可在游戏按键设置中改绑。本文中旧的“I 菜单 / IMGUI 控制台 /
> 热键 I”描述是历史状态，现状以 `SCRIPT_MANAGER_DESIGN.md` 为准。
>
> **日期**：2026-12-11

---

## 0. 已核实的前置事实

这些是写计划前实际跑过的，不是假设：

| 事实 | 结论 |
|---|---|
| **游戏版本** | **1.0.1.5**（2026-12-11 Steam 自动更新，此前 0.46D）。更新后 `Assembly-CSharp.dll` 由 4.8MB → 5.4MB，类型数 2788 → 3101。API 结论（`EmporiumEntry` 根、`GameItem`、`ModHook` 32 个搬运钩子）已复核**仍然存在**，但其余细节需按新程序集重查 |
| 编译链路 | `dotnet` SDK 3.1 + `TargetFramework=netstandard2.0` + `NoStdLib` + `DisableImplicitFrameworkReferences` + 引用游戏 `Managed/*.dll`，**已编译通过并实机加载**，产物引用为 `mscorlib 4.0` / `UnityEngine.*` / `Assembly-CSharp` / `Storehand.Core`，无 netstandard 依赖 |
| C# 版本 | SDK 3.1 自带 Roslyn，可用到 **C# 8**；Framework 自带的 `csc.exe` 只有 C# 5，**不要用** |
| BCL 命名冲突 | `Assembly-CSharp` 在全局命名空间有 `Directory` 等类型，`System.IO.*` 必须写全名（别名 `using Directory = ...` 会报 CS0576）|
| 测试存档 | `save_4.es3` 与 `save_5.es3` **字节数相同、时间戳相同**（Dec 6 20:45）——是副本；桥接显示当前 slot 4，内容即测试档。破坏性测试前仍需确认落在哪个 slot |
| MOD 目录 | `<游戏>/Mods/<文件夹>/{manifest.xml, *.dll}`；现有大量 Workshop MOD（含 `BetterPerformance`、`Smart Inventory Arrange`、`ps-price-change-badge` 等）仍在运行，集成测试要留意它们 |
| 控制台（开发者） | 游戏根目录存在空文件 `dev.txt` 时 `DevTools.IsEnabled=true`，启用 **F9 调试面板 + F8 Quantum Console**；没有 `dev.txt` 时 `DevConsoleStripper` 会在每次场景加载后销毁 `QuantumConsole` 实例。**玩家默认没有这个控制台** |
| 控制台（玩家侧） | 必须自建 IMGUI 控制台（热键 `I`，前缀 `pssh`）；当前开发机有 `dev.txt`，所以两套都可用 |
| 事件 | `ModHook` 现有 **45** 个钩子（1.0.1.5 新增 `OnGameOver`），均为**私有委托**，只能反射订阅；语言层只用附录 A 的 32 个（这 32 个未变）|
| 动态加载 | 当前 Bridge 为 Compatible，`dynamicModules=false`，**没有热重载**；每次改代码都要重启游戏 |

> 由此得到一条硬约束：**代码改动 = 一次重启**。所以测试必须"一次构建跑一大批用例"，
> 而不是"改一行跑一个用例"。这是本文所有脚手架设计的前提。

---

## 1. 三条边界

### 1.1 依赖图（单向，禁止回指）

```
Storehand.Core.dll          （纯 .NET，零 Unity 引用）
  ├── 词法 / 语法 / AST / 编译
  ├── 谓词求值
  └── 执行器（队列 / 同步执行 / 逐件复核）
        ▲  只依赖 Core 定义的接口
Storehand.Game.dll          （引用 Unity / Assembly-CSharp / Core）
  ├── Selector —— 地址 / 别名 / 遍历 / 匹配 / 排序 / 落位
  └── Provider —— 内置字段 + 注册表
        ▲
UnityEngine / Assembly-CSharp（游戏）
```

**物理隔离**：拆成**两个 DLL**（Core 一个、Game 一个），而不是一个 DLL 里分命名空间。
Core 工程根本不引用 Unity，所以"写进 Core 的游戏调用"在编译期就不可能通过。
这比口头约定可靠得多。

### 1.2 模块边界表

| 模块 | 依赖 | **禁止**依赖 | 能单独测吗 | 测试环境 |
|---|---|---|---|---|
| **Core**（解析器 + 执行器） | 只有 BCL | Unity、Assembly-CSharp、任何 Game 类型 | ✅ 完全可以 | 开发机 `dotnet run` |
| **Selector** | Unity、Assembly-CSharp、Core | 脚本文件、块执行、控制台 | ✅ 用 API 直接调用 | 游戏内 harness |
| **Provider** | Unity、Assembly-CSharp、Core | 脚本、Selector | ✅ 用 API 直接调用 | 游戏内 harness |
| 胶水（事件桥/控制台/deploy） | 全部 | — | 只能用端到端测 | 游戏内 |

### 1.3 关键取舍：执行器放在 Core

用户列的三块里没有"执行器"，但 `take/put/forget` 的队列语义、同步执行、`overflow` 策略
必须有人实现。它**只依赖接口**（选择器、搬运器、字段读取），所以放进 Core：

- 好处：队列语义（本语言最容易出 bug 的地方）可以用假选择器做**毫秒级单测**，
  不必每次进游戏验证；
- 代价：Core 需要一组接口类型（§2），接口改动要三方同步。

> 这也是"解析器测试要插桩选择器和 provider"的由来——插桩的就是这三个接口。

---

## 2. 接口契约（草案，S0 阶段定稿）

Core 定义、Game 实现。**Core 里不允许出现 `GameItem` / `GameInventory` / `UnityEngine`。**

```csharp
namespace Storehand.Core
{
    // ── 不透明句柄：Core 只认这些成员，不知道背后是什么 ────────────────
    public interface IHandle { }

    public interface IItemHandle : IHandle {
        bool IsAlive { get; }                 // 前序动作后可能已销毁
        long Uid { get; }                     // 用于去重与确定性排序
        IContainerHandle Container { get; }   // 期望所在容器（用于搬运前复核）
    }

    public interface IContainerHandle : IHandle {
        bool IsAlive { get; }
        int Depth { get; }
    }

    // ── 选择器：地址解析 + 范围枚举 + 匹配/排序/截断 + has 计数 ─────────
    public interface ISelector {
        IReadOnlyList<IContainerHandle> Resolve(
            AddressSpec[] addresses, CompiledPredicate with, IDiagSink diag);

        IReadOnlyList<IItemHandle> Pick(
            IReadOnlyList<IContainerHandle> scope,
            SelectorSpec selector,
            CompiledPredicate where,
            SortSpec sort,
            int? count);           // null = 全部；per 由 Core 拆成多次调用

        int CountMatches(IContainerHandle container, SelectorSpec selector, CompiledPredicate where);
    }

    // ── 搬运器：单件、单目标。多目标轮询与 overflow 由 Core 决定 ────────
    public interface IMover {
        bool CanRemove(IItemHandle item);
        bool CanPlace(IItemHandle item, IContainerHandle target, SlotSpec slot, out string reason);
        bool Place(IItemHandle item, IContainerHandle target, SlotSpec slot, out string reason);
    }

    // ── 字段读取：Core 求值谓词时唯一的数据来源 ────────────────────────
    public interface IFieldReader {
        bool TryRead(string field, FieldScope scope, IHandle target, out FieldValue value);
    }

    public interface IDiagSink {
        void Error(string code, string message, SourceSpan span);
        void Warn(string code, string message, SourceSpan span);
    }
}
```

六条契约规则（违反任何一条都要在评审时打回）：

1. **句柄不透明**：Core 不得对句柄做类型转换或访问未声明的成员。
2. **失败用返回值**：跨边界不抛异常；异常在 Game 侧捕获后转成 `false + reason`。
3. **主线程**：所有接口只在 Unity 主线程调用（Core 的执行器由 `Update` 驱动）。
4. **副作用只在 `Place`**：`CanPlace` / `CountMatches` / `Pick` 必须是只读的（可重复调用）。
5. **确定性**：`Pick` 在相同世界状态下必须返回相同顺序（默认 `uid asc`）。
6. **诊断不静默**：任何"没找到/不可用"都要走 `IDiagSink`，不能 `return null` 了事。

> 这套接口是**测试的接缝**，也是并行开发的分工线。S0 阶段先定稿，之后改接口要三边同步。

---

## 3. 各模块职责

### 3.1 Core —— 解析器 + 编译器 + 执行器

**负责**
- 词法/语法/AST/诊断（含行号列号、候选列表）
- 编译：触发词 + 时机 → `EventMask`；语句 → `Take/Put/Forget/Pour`
- 谓词求值（整数/浮点/字符串/集合/布尔 + `like`/`regexp`/`in`，正则超时 200ms）
- 执行器：待搬运队列、`take/put/forget`、`per`、`overflow`、同步执行、返回前清理、
  逐件复核、块级异常隔离、统计
- 加载期校验：未知事件/时机/字段/保留字/根写栏等

**不负责**
- 地址怎么变成容器、物品怎么枚举（Selector）
- 字段值从哪来（Provider/FieldReader）
- 真的把物品搬走（Mover）
- 任何 `UnityEngine` 调用

**公开 API（供 Game 与测试调用）**
```csharp
ScriptFile  Compiler.Compile(string source, string path, ICompileEnvironment env);
ExecutionTask Runner.Start(Block block, EventContext evt);
void        Runner.Tick(ExecutionTask task, int budget);
```

### 3.2 Selector —— 地址与匹配

**负责**
1. **别名索引**：内部 id、`Item` 表 `item_<id>_name` 的全部已装语言、模组本地化、玩家改名、
   分类名、类型、标签、标志词 → 统一索引（加载期建一次）
2. **地址解析**：根名 → 内部 id → 显示名 → 分类 → 类型 → 标签 → 标志词；`#`/`@`/`.` 修饰、
   反引号 id/uid、`*`、栏（`fridge chill` / `fridge 0`）
3. **图遍历**：物品即容器、嵌套深度、去重、`with` 条件（含 `has`）
4. **匹配与排序**：核心词优先级、修饰词 AND、逗号 OR、`order by`、截断、`per`
5. **落位**：`auto` / `keep` / `index n` / `at x y`（与 Mover 协作）

**不负责**：解析脚本文本；决定搬哪几件（Core 决定）；执行顺序。

**为什么它自己就能测**：给 `ISelector` 传 `AddressSpec`/`SelectorSpec`（由 Core 的
`Parser.ParseAddress("front")` 这类小 API 构造），断言返回的容器/物品集合即可，不需要脚本。

### 3.3 Provider —— 字段

**负责**
- `IFieldProvider` / `FieldContext` / `FieldValue` 的**公开 API**（按 PROVIDER_SPEC）
- `FieldRegistry`：加载期建 `(scope, field) → provider` 索引、运行期派发、冲突检测、
  未知字段报错并列出候选
- **内置 provider**：World（`day/cash/open`）、Item（19 个字段）、Container（4 个）、
  Liquid（`liquid/capacity/成分`）、Event（各事件参数）

**本轮不做**（用户已确认）
- `providers/*.json` 的加载与校验
- 跨模组代码注册（`Storehand.Api.Register` 只保留签名，不接注册表）
- 别名手工注册

**为什么它自己就能测**：harness 直接 `FieldRegistry.Read("value", Scope.Item, itemHandle)`
断言值，不需要脚本、不需要选择器。

### 3.4 胶水（不算三层，但必须有）

- `EventBridge`：反射订阅 32 个钩子 → `EventContext` → `Runner.Start`
- `CommandHost`：命令的**前端无关**抽象（`pssh` 命令表 + 参数解析 + 输出回调），两套后端：
  - `ImGuiHost`：自建 IMGUI 控制台（热键 `I`）——**玩家侧唯一入口，必须做**；
  - `QuantumHost`：存在 `QFSW.QC.QuantumConsole.Instance` 时把同一批命令注册进去（F8），
    开发时可以用官方控制台，省得切窗口。
- `Harness`：`selftest` 套件（§6）
- `Deploy`：构建产物 → `Mods/Storehand/`

> 官方控制台只在 `dev.txt` 存在时才有（§0），所以它只能当**开发便利**，不能当功能入口。
> 命令实现只写一份，两个 host 共用；不允许在 host 里写业务逻辑。

---

## 4. 测试策略

### 4.1 三层测试

| 层 | 跑在哪 | 单次耗时 | 覆盖 | 频率 |
|---|---|---|---|---|
| **L0 纯单测** | 开发机 `dotnet run` | < 2s | 词法/语法/编译/谓词/队列/执行顺序 | 每次改代码 |
| **L1 游戏内 harness** | 游戏主线程 | 1 次重启 | Selector / Provider / Mover | 每个阶段 |
| **L2 端到端** | 游戏主线程 | 1 次重启 | 脚本→事件→搬运→世界变化 | 每个里程碑 |

比例建议 **L0 : L1 : L2 ≈ 70 : 20 : 10**。能用假对象测的，绝不进游戏测。

### 4.2 为什么不用 Unity Test Framework

Unity Test Framework 需要 Unity 编辑器工程；我们只有游戏运行时和 Manifest 里的 DLL，
没有 `.unitypackage`/Editor。硬上要重建一个假 Unity 工程，成本远高于收益。
**游戏内 harness 用普通 C# 断言 + 结果落盘**，效果等价且可控。

### 4.3 通过判据

| 层 | 全绿 | 额外要求 |
|---|---|---|
| L0 | 全部用例通过，0 异常 | 无 `Debug.LogError`；耗时阈值 |
| L1 | 全部用例通过 | 报告里 `saveSlot=5`；无未捕获异常；单项 < 500ms |
| L2 | 场景断言通过 | 搬运前后 `query_items` 对得上；无存档损坏（重载一次仍正常） |

---

## 5. 测试用例矩阵

编号规则：`P`=解析、`C`=编译、`E`=执行器、`S`=选择器、`F`=字段、`M`=搬运、`I`=集成。

### 5.1 P —— 解析器（Core，纯）

| ID | 用例 | 期望 |
|---|---|---|
| P01 | 词法：`--` 注释、单双引号、转义 | token 流与位置正确 |
| P02 | 中文标识符与中文名裸写 | 不报错，`NAME` token |
| P03 | `#`/`@`/`.` 紧贴切割（`fridge#FRIDGE_TAG`） | 切出 3 个 token |
| P04 | 无换行依赖：整块写一行 | 与多行等价 |
| P05 | 缺 `end` / 多余 `end` | 报错带行号 |
| P06 | 触发：6 个时机词 + 逗号多事件 | AST 正确 |
| P07 | `on shutter_closed_late`（全名）允许；`before shutter_closed_late` 报错 | 报错列出可用时机 |
| P08 | `take` 子句顺序：数量 → 选择器 → where → order by → from → with | 乱序报错 |
| P09 | `put` 子句：数量 → 选择器 → where → to → with → slot → overflow | 乱序报错 |
| P10 | 多地址、`per`、`order by` 各键 | AST 正确 |
| P11 | 选择器全部形态：裸词/引号/反引号/`*`/`#`/`@`/`.`/逗号 OR | AST 正确 |
| P12 | 谓词：`and/or/not/()`/`has`/`in`/`like`/`regexp` | 优先级正确 |
| P13 | 字面量：整数/小数/`1.2L`/`120ml`/`10%`/布尔/裸标识符 | 正确归类 |
| P14 | 保留字当 id 裸写 → 报错；反引号转义 → 通过 | 正确 |
| P15 | `-- lang: zh, en` 声明；非法语言码 | 正确/报错 |
| P16 | 错误恢复：一个块坏，其他块照常产出 | 诊断隔离 |
| P17 | 黄金文件：`fixtures/*.pssh` → AST JSON 快照 | 完全一致 |

### 5.2 C —— 编译（Core，纯）

| ID | 用例 | 期望 |
|---|---|---|
| C01 | `before/on/after/very_*/init` → 具体钩子集合 | 掩码正确 |
| C02 | 事件没有该时机（如 `init shutter_closed`） | 报错并列出可用档 |
| C03 | 根容器写栏（`front chill`） | 报错 |
| C04 | 未知字段 `mana` | 报错并列出该作用域候选 |
| C05 | 集合比大小（`tag > X`） | 报错 |
| C06 | 反引号纯数字 → uid；非数字 → id | 分类正确 |
| C07 | `pour` 非法组合（`from faucet to drain`、源=目标） | 报错 |
| C08 | 谓词编译后可求值（编译产物 + 假 reader） | 行为等价于解释执行 |

### 5.3 E —— 执行器（Core，纯，假 Selector/Mover）

| ID | 用例 | 期望 |
|---|---|---|
| E01 | `take` 只入队不搬运 | 世界不变，队列 +N |
| E02 | `put` FIFO 消费 | 顺序 = 入队顺序 |
| E03 | `overflow skip`：放不下留队列，下一个 `put` 还能试 | 队列长度不变 |
| E04 | `overflow stop`：中止本块 | 后续语句不执行 |
| E05 | `forget` 清空队列 | 队列 0 |
| E06 | 块结束自动清空 + 剩余件数日志 | 有日志，队列 0 |
| E07 | `per`：每个地址各取 N | 数量 = N × 地址数 |
| E08 | 同步处理 100 件 | 一次调用内完成，顺序正确，无剩余任务 |
| E09 | 确定性：同样输入两次跑 → 同一顺序 | 完全一致 |
| E10 | 语句抛异常 → 只跳过该语句 | 后续语句继续 |
| E11 | `take` 命中 0 | 不报错，记日志 |
| E12 | 排队后物品失效（假 handle） | 跳过并计数 |

### 5.4 S —— 选择器（游戏内 harness）

| ID | 用例 | 期望 |
|---|---|---|
| S01 | 18 个根全部可解析 | 解析成功，容器非空（除已知空根） |
| S02 | 内部 id / 显示名 / 反引号 id / uid | 各自命中 |
| S03 | `#TAG` / `@TYPE` / `.分类` 单独与串联 | AND 语义正确 |
| S04 | 逗号 = OR | 并集正确 |
| S05 | 优先级：id 优先于显示名 | 命中 id 那一件 |
| S06 | 别名：中文名、英文名、玩家改名 | 都能命中 |
| S07 | 栏：`fridge chill` / `fridge freeze` / `fridge 0` | 命中对应栏 |
| S08 | 多地址顺序与合并 | 顺序 = 书写顺序 |
| S09 | `where` + `order by` + `count` | 排序与截断正确 |
| S10 | `with free/locked/kind/depth` | 过滤正确 |
| S11 | `with has 违禁品` | 计数正确 |
| S12 | 嵌套遍历 + 深度 + 去重 | 同一物品不重复出现 |
| S13 | 地址不存在 | 返回空 + 诊断，不崩 |
| S14 | 性能：全店扫描 1400+ 物品 | < 100ms（目标） |

### 5.5 F —— 字段 Provider（游戏内 harness）

| ID | 用例 | 期望 |
|---|---|---|
| F01 | World：`day` / `cash` / `open` | 与游戏显示一致 |
| F02 | Item 标量：`id/name/uid/value/base_value/size/depth` | 与外部门路一致 |
| F03 | Item 集合：`tag/type/feature` | 包含语义 |
| F04 | Item 布尔：7 个标志 | 与 `get_item_details` 一致 |
| F05 | `contraband_level` | 0–4 |
| F06 | Container：`free/locked/kind/depth` | 合理值 |
| F07 | Container 未命中回退 Item | 正确回退 |
| F08 | Liquid：`liquid/capacity/成分` | 与瓶装水实测一致（2L=2,000,000）|
| F09 | 未知字段 | 报错列出候选 |
| F10 | 类型不匹配比较 | 加载期报错 |
| F11 | 注册表：重名、内置优先 | 符合 PROVIDER_SPEC §2.4 |

### 5.6 M —— 搬运器（游戏内 harness）

| ID | 用例 | 期望 |
|---|---|---|
| M01 | 根 → 根 | 物品位置变化，uid 不变 |
| M02 | 根 → 背包（物品即容器） | 进入背包内部 |
| M03 | 根 → 机器栏 | 进入指定栏 |
| M04 | `slot auto/keep/index/at` | 落位符合预期 |
| M05 | `MayRemove=false` | 跳过并给原因 |
| M06 | 目标满 | 按 overflow 处理 |
| M07 | 目标容器在检查与搬运之间被占 | 不重叠、不丢件 |

### 5.7 I —— 集成（脚本 + 事件）

| ID | 用例 | 期望 |
|---|---|---|
| I01 | 规格 §4.1 的 5 个示例脚本全部加载 | 0 错误 |
| I02 | `pssh run` 手动执行 5 个示例 | 搬运结果可预测 |
| I03 | §7.5 队列陷阱脚本 | 复现"剩余违禁品被搬进后仓" |
| I04 | 在真实 before sleep 回调搬运 100 件 | 核验首次设备扫描前已完成，记录耗时与帧号 |
| I05 | 同事件多块执行顺序 | 文件名 → 块序 |
| I06 | 一个块语法错误，其余照常 | 隔离 |
| I07 | 运行时异常自动禁用块 | 只影响该块 |
| I08 | `pssh reload` 热重载脚本 | 不重启生效 |
| I09 | 连续 3 个游戏日 | 无异常、存档可重载 |

---

### 5.8 语义边界（容易漏测，建议单列）

| ID | 场景 | 需要明确的期望 |
|---|---|---|
| X01 | `take 5 per` + 2 个地址 | 共 10 件（每个地址各 5）|
| X02 | `put 3 per` + 2 个目标 | 每个目标各放 3 件 |
| X03 | 连续两次 `take`（中间无 `put`） | 队列去重，同一件只出现一次 |
| X04 | 两次 `take` 之间 `forget` | 前一批被丢弃，后一批独立 |
| X05 | 嵌套地址（背包在 back 里）导致同一物品被两条路径命中 | 去重，只入队一次 |
| X06 | `slot keep` 但目标容器不是原容器 | **规范未定义** → 建议降级为 `auto` 并记日志 |
| X07 | 两次触发之间执行 `pssh reload` | 首次回调已结束，下一次触发使用新 AST |
| X08 | `overflow stop` 之后队列 | 清空 + 记剩余件数 |
| X09 | `put` 的 `where` 过滤了队首物品 | 跳过队首、继续下一件，队列顺序不变 |
| X10 | 同一事件上两个块都 `take` 同一批 | 先执行者搬走，后者复核失败跳过（不报错）|

> X06、X07 是规格没写死的行为，**实现前必须二选一**（建议按表中方案），
> 否则两个开发者会写出不同结果。

### 5.9 R —— 液体 `pour`（本轮纳入，游戏内 harness）

| ID | 用例 | 期望 |
|---|---|---|
| R01 | 瓶 → 空瓶 | 转移量 = min(源量, 目标剩余)；成分按体积比例迁移 |
| R02 | 目标已有液体 | 成分叠加，总量 ≤ 容量 |
| R03 | 目标满 | 跳过，不报错 |
| R04 | 源空 | 跳过 |
| R05 | `from faucet` | 一次灌满；grade 1 生水；纯度取**调用当刻**当日值；两个升级都解锁时先 `RUSTWATER_TAP` |
| R06 | `from faucet` 但升级未解锁 | 跳过 + 日志 |
| R07 | `to drain` | `EmptyContainer` 丢弃，无容量概念 |
| R08 | 非法组合 | `from faucet to drain` / `to faucet` / `from drain` / 源=目标 → 加载期报错 |
| R09 | 非液体容器作目标 | 跳过 |
| R10 | 单位换算 | `2L` = 2,000,000 游戏单位 |
| R11 | 成分条件 | `with 重金属 > 100ml` 正确筛选 |
| R12 | 与 `take/put` 混用 | `pour` 不进队列，`forget` 不影响它 |

> R05–R07、R10 依赖 SPEC 附录 E 的实测项；**这些实测必须在 S1 之前完成**，
> 否则 `pour` 只能靠猜。

---

## 6. 测试脚手架

### 6.1 L0：Core 测试运行器

- 独立控制台工程 `tests/Storehand.Core.Tests`（`netcoreapp3.1`，引用 `Storehand.Core`）
- **不依赖 NuGet**（此前 `dotnet tool install` 失败，不赌网络）：自带 30 行断言器
  `Assert.Equal / True / Throws`，失败收集后统一输出
- 表驱动：用例是 `(name, Action)` 列表，一次跑完，输出
  `PASS/FAIL` + 失败详情 + 退出码（CI/脚本可判）
- 黄金文件：`tests/fixtures/*.pssh` + `*.ast.json`，用 `--update-golden` 重建
- 假对象：`FakeItem/FakeContainer/FakeSelector/FakeMover/FakeFields` 放 `tests/Fakes/`，
  **只实现接口**，不引用 Unity

### 6.2 L1/L2：游戏内 harness

**触发方式（关键）**：不依赖 UI 点击。

```
<游戏>/Mods/Storehand/selftest.request      ← agent 写入（JSON，含 suites 与 reportDir）
        ↓ 游戏启动，game_loaded_late
harness 读取、执行、写报告
        ↓
D:/Git/dsh/ps-storage-task/test-results/<时间戳>.json   ← agent 读取（开发目录，见下）
        ↓
selftest.request 被删除（或改名 .done）
```

`selftest.request` 内容：

```json
{ "suites": ["provider", "selector"], "reportDir": "D:/Git/dsh/ps-storage-task/test-results" }
```

- 报告写到**开发工作区**而不是 MOD 目录：避免被 MOD 指纹/扫描器纳入，也方便 gitignore。
- `reportDir` 由 request 显式给出，mod 不硬编码路径；目录不存在时自动创建。
- 同时输出日志行 `[STOREHAND-TEST] suite=I07 ok`，便于 `get_game_logs contains="[STOREHAND-TEST]"` 交叉确认。

**报告 schema**

```json
{
  "schema": 1,
  "modVersion": "0.1.0",
  "gameVersion": "1.0.1.5",
  "saveSlot": 5,
  "worldId": "ba81c8c203c7404cae8abc5dbe61b8a6",
  "day": 121,
  "startedAt": "2026-12-11T22:00:00Z",
  "durationMs": 1234,
  "suites": [
    { "name": "provider", "passed": 10, "failed": 1,
      "cases": [ { "id": "F05", "ok": false,
                   "detail": "expected 3, got 2 (cmd_keycard uid=...)" } ] }
  ],
  "errors": []
}
```

**断言 API**

```csharp
ctx.Case("S02", () => {
    var cs = Sel.Resolve(Addr("fridge"));
    ctx.True(cs.Count >= 1);
    ctx.True(cs[0].IsAlive);
});
```

**存档守卫**：harness 启动先校验 `saveSlot == 5`（可配置）；不匹配则**拒绝运行破坏性套件**，
只在报告里写 `"skipped": "wrong save"`。防止误在正式档上跑。

### 6.3 与 Bridge 对拍（外部 oracle）

游戏内 harness 不能自己证明自己。凡是能对拍的，都用 Bridge 独立取一次：

| 断言 | Bridge 侧 |
|---|---|
| 物品数量/位置 | `query_items scope=store root=...` |
| 标签/值 | `get_item_details include_tags=true` |
| 搬运前后差异 | `get_snapshot` + `diff_snapshots` |
| 异常 | `get_game_logs level=Error` |

对拍脚本（agent 侧）放在 `tools/verify.ps1`，harness 只负责产出报告。

### 6.4 手工探针命令（联调期用）

```
pssh pick <selector> from <address>     -- 只打印命中，不搬（选择器联调）
pssh fields <item-expr>                 -- 打印某物品全部字段值（provider 联调）
pssh check                              -- 脚本诊断
pssh run <file:line>                    -- 手动执行一个块（集成联调）
pssh selftest [suite]                   -- 跑 harness
```

> 这些命令已获准进正式 DLL（2026-12-11）。实现上与 host 无关：同一份命令表注册到
> 自建 IMGUI（`I`）与官方 Quantum Console（F8，仅 `dev.txt` 存在时）。
> QC 侧已验证到的关键点：`QuantumConsoleProcessor` 的方法都是 **static**，但
> `_loadedAssemblies` 在 `.cctor` 里只取一次 `AppDomain.GetAssemblies()`——
> 如果我们的程序集晚于它初始化，就扫不到。因此两条路都要在 S0 试：
> ① 反射把 `_loadedAssemblies` 刷新成当前程序集列表，再 `GenerateCommandTable(false, true)`；
> ② 直接构造 `CommandData` 调 `TryAddCommand`。
> 两条都不涉及动态代码，只是普通反射。业务代码仍然不感知 host。

---

## 7. 构建与部署

### 7.1 工程布局

```
src/
  Storehand.Core/Storehand.Core.csproj        netstandard2.0，零 Unity 引用
  Storehand.Game/Storehand.Game.csproj        netstandard2.0 + GameManaged 引用
tests/
  Storehand.Core.Tests/Storehand.Core.Tests.csproj   netcoreapp3.1
mod/
  manifest.xml
  Localization/{en,zh}.csv
  scripts/example.pssh
tools/
  deploy.ps1        build → 复制 → 写 selftest.request
  verify.ps1        Bridge 对拍
```

### 7.2 已验证的 csproj 关键参数

```xml
<TargetFramework>netstandard2.0</TargetFramework>
<DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
<NoStdLib>true</NoStdLib>
<GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>
<LangVersion>8.0</LangVersion>
<Reference Include="$(GameManaged)/*.dll"><Private>false</Private></Reference>
```

构建命令：

```powershell
dotnet build src/Storehand.Game/Storehand.Game.csproj -c Release `
  -p:GameManaged="D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed"
```

### 7.2.1 Core 的"双栈"验证（已实测）

Core 有一个特殊要求：**同一份 DLL 既要被 Unity Mono 加载，又要被开发机的 .NET Core 测试跑**。
做法是让 Core 也按上面的方式编译——引用游戏的 `mscorlib / System / System.Core`，
不引入 netstandard 依赖。已用 `tools/CoreProbe/` 实测：

| 步骤 | 结果 |
|---|---|
| 用游戏 `mscorlib` 编译 `netstandard2.0` 库（`NoStdLib`） | 产物引用只有 `mscorlib 4.0` + `System.Core 4.0` |
| 用 `netcoreapp3.1` 测试工程引用并运行 | **运行通过**（`System.Linq` / 集合都正常）|
| 用游戏 `UnityEngine/Assembly-CSharp` 编译 MOD 程序集 | 产物引用 `mscorlib` + `UnityEngine.CoreModule` + `Assembly-CSharp` |

所以 **测试跑的 Core 就是发布的那一份字节码**，不存在"测试用另一套编译"的偏差。
唯一注意：`GameManaged` 要通过**环境变量**传给 `dotnet run`（`/p:` 不会传给
`ProjectReference` 的子工程），实测 `export GameManaged=... && dotnet run` 可用。

### 7.3 部署与重启（S0 已实机走通）

1. `deploy.ps1` 构建并复制两个 DLL + `manifest.xml` → `Mods/Storehand/`
2. 写入 `selftest.request`（含 `reportDir`）
3. **agent 自动执行**：杀进程 → 启动 → 轮询 Bridge → 点「载入游戏」→「载入最新」
4. 读 `<工作区>/test-results/latest.json`；`selftest.request` 被改名为 `.done`

**首次启用本地 MOD 的真实流程（S0 实测）**：

1. 启动后 MOD 只被**扫描**，`mod-audit.log` 记 `running=False trust=NotChecked`；
2. 打开主菜单「改装件」→ 选中 `店伙计 / Storehand` → 点详情页「激活」；
3. 声明了 `files` 能力 → 游戏要求确认信任，确认后详情页显示
   「已于 … 在此电脑上获得批准」，`button_activate` 变成「停用」；
4. 游戏提示「模组更改将在游戏重启后生效」→ **必须重启**才会加载；
5. 重启后 `mod-audit.log` 变为 `running=True trust=Match`，MOD 生效。

> 指纹包含 `FolderHash`，所以**改了 DLL/manifest 之后指纹会变**。S0 用一次真实构建实测：
> **只要声明的能力没变，游戏直接自动批准更新**（`mod-audit.log` 记 `running=True trust=Updated`，
> 没有弹窗）；只有新增能力才需要重新审查。所以日常迭代**不需要人工点批准**，只需重启。

### 7.4 迭代节奏

| 改动类型 | 是否需要重启 |
|---|---|
| `.pssh` 脚本内容 | ❌ `pssh reload` 即可 |
| Core / Game 代码 | ✅ 必须重启 |

所以：**先把脚本加载/热重载做出来**，后面所有脚本层验证都不用重启。

---

### 7.5 自动化重启（用户已授权 agent 自行起停）

```
1. 等 5s（避免打断自动存档）
2. taskkill /IM "Probably Stolen.exe"      ← 强制结束；测试档可接受
3. 复制新 DLL / manifest 到 Mods/Storehand/
4. 启动：`Steam.exe -applaunch 4348910`    ← 比直接跑 exe 可靠（见下方风险）
5. 轮询 runtime/instances/*.json 的 diagnosticUrl，直到 200（超时 120s）
6. get_game_status：
     ready=false → query_ui 找"载入游戏" → "载入最新"
     ready=true → 继续
7. 轮询 test-results/latest.json，超时 180s
8. 读报告 → 汇总 → 下一步
```

失败处理：`get_game_logs` 拉最近 200 行 + `query_ui` 观察当前界面，
报告"卡在哪一步"，不要反复重试同一步骤。

**已知风险**

| 风险 | 说明 | 处理 |
|---|---|---|
| 强杀丢进度 | 测试档，可接受 | 先等 5s；不做"杀进程前存档"的复杂逻辑 |
| 直接启动 exe 退出码 53 | 强杀后 Steam 仍认为 App 在运行，直接跑 exe 会立刻退出（exit 53），而且**不会生成 Player.log** | 改用 `Steam.exe -applaunch 4348910`；必要时等 Steam 状态从 `App Running` 复位 |
| MOD 指纹变化触发批准弹窗 | 实测：能力不变时 `trust=Updated` 自动通过 | 新增能力时才需要 UI 批准 |
| 启动慢/闪退 | 可能是 MOD 编译错误 | 读 `GameLog_*.txt` 最新一份定位 |
| MCP 端口未就绪 | 游戏还没起完 | 轮询 descriptor，不要立刻 `get_game_status` |

---

## 8. 阶段计划与门禁

| 阶段 | 产出 | 入口条件 | 出口门禁 | 预估 |
|---|---|---|---|---|
| **S0 闭环** | 空 MOD（只写一行日志 + 生成报告）、部署脚本、批准流程结论 | 本文确认 | 重启后能读到 `report.json`；记录"改 DLL 是否要重新批准" | 0.5–1d |
| **S1 Provider** | `IFieldProvider` API + `FieldRegistry` + 内置 World/Item/Container/Liquid/Event；**液体实测**（附录 E）| S0 | F01–F11 全绿；附录 E 的液体项有结论 | 3–4d |
| **S2 Selector** | 别名索引、地址解析、遍历、匹配、排序、`with`/`has`、Mover | S1 | S01–S14、M01–M07 全绿 | 3–5d |
| **S3 Parser+Compiler** | 词法/语法/AST/编译/诊断（纯） | 可与 S1 并行 | P01–P17、C01–C08 全绿（L0） | 5–8d |
| **S4 Executor** | 队列、`take/put/forget`、同步执行、复核、统计 | S3 | E01–E12 全绿（L0，假选择器）| 3–4d |
| **S5 集成 + pour** | 事件桥、控制台（IMGUI + QC）、脚本加载/热重载、`pour` 通道 | S2+S4 | I01–I09、R01–R12 全绿 | 4–6d |
| **S6 硬化** | 性能、错误注入、长跑、本地化 | S5 | 3 个游戏日无异常；全店查询 < 100ms | 2d |
| | | | **合计** | **20–29d** |

**执行进度**（2026-12-11）：

| 阶段 | 状态 | 门禁结果 |
|---|---|---|
| S0 闭环 | ✅ 完成 | 两轮报告 5/5，双 DLL 加载、自动批准、workspace 报告全部走通 |
| S1 Provider | ✅ 完成 | `passed=16 failed=0 skipped=0`（F01–F11）|
| S2 Selector | ✅ 完成 | S01–S14 全绿（S05 撞名、S06 英文别名、S07 栏）、M01–M06 通过；M07 由 Core E12 覆盖 |
| S5 事件桥 | ✅ 完成 | `E01: 65→84→65`；`pssh check`/`reload`/`list`/`run`/`fire` 可用 |
| S3 Parser | ✅ 完成 | L0 56/56 全绿（P01–P17、C01–C03/C06/C07） |
| S4 Executor | ✅ 完成 | L0 E01–E12 全绿（68/68）；游戏内已合并到 Core 执行器，X01–X03 回归通过 |
| S5 集成 | ✅ 核心路径通过 | `E2E-1`/`E2E-2`/`P30` 通过；I/R 全表未逐条（见 ACCEPTANCE §4） |
| S6 硬化 | ✅ 通过（等效） | 全店 0.56–0.68ms；200 次事件 61ms；StartDay 推进 121→124 天无异常 |

**并行建议**：S1 与 S3 同时开工（一个吃游戏、一个纯代码），S2 在 S1 之后，S4 在 S3 之后，
S2 与 S4 并行收尾。

**不建议**的顺序：先做解析器再做选择器。解析器做完没有选择器就只能测语法，
而选择器/字段是最容易返工的部分，越早暴露越好。

---

## 9. 风险与待补

| # | 事项 | 影响 | 处理 |
|---|---|---|---|
| 1 | **`pour` 的液体实测项** | 附录 E 有 8 项未验证（`TransferLiquid` 与新版 `CURRENT_PART_*` 是否兼容、下水道丢弃、水龙头纯度/升级优先级、`2L=2,000,000` 换算）| 已定**本轮实现**；S1 先做实测，实测结论回写 SPEC，再写通道 |
| 2 | `free`（剩余空格）无现成接口 | `with free >= 4` 不可用 | S1 里先实现为"遍历格子求和"，用实测对比 |
| 3 | World 字段 API 未核实 | `day/cash/open` 可能取不到 | S1 第一个任务就是验证这三项 |
| 4 | 事件是私有委托 | 订阅可能随版本失效 | 启动自检 32 个字段，缺失即降级报错 |
| 5 | 别名索引构建成本 | 全物品 × 全语言，可能几百 ms | 放在加载期一次；失败不阻塞游戏 |
| 6 | 前序动作导致句柄失效 | 队列里存了 `GameItem` 引用 | 只用 `IsAlive` + 重新校验，不缓存容器引用 |
| 7 | 每次改 DLL 要重启/批准 | 迭代慢 | S0 量化；必要时一次构建跑全量套件 |
| 8 | 正则回溯 | 主线程卡死 | 强制 200ms 超时（E 层单测覆盖）|
| 9 | 性能 | 1400+ 物品全扫 | 单次触发内缓存；S14 设 100ms 门禁 |
| 10 | 与现有两个 MOD 冲突 | 都是纯展示，理论无冲突 | 集成前先跑一次空脚本基线 |
| 11 | manifest 里两个 DLL 的加载顺序 | 若 Game 先加载，找不到 Core 类型 | S0 实测；顺序不可控就合并成单 DLL（牺牲物理隔离，改用命名空间约定）|
| 12 | 别名索引依赖 Addressables/本地化表 | 启动早期建索引可能拿不到名字 | 推迟到 `game_loaded_late`；失败降级为"只有内部名" |

---

## 10. 决策台账

### 已定（2026-12-11）

| # | 事项 | 结论 |
|---|---|---|
| 1 | `pour` | **本轮实现**；附录 E 的实测项在 S1 内完成 |
| 2 | 执行器归属 | 放进 **Core**（纯代码、可单测），接口见 §2 |
| 3 | 测试命令 | `pick / fields / selftest / run` **允许进正式 DLL**；命令层与 host 无关 |
| 4 | 官方控制台 | 可注册：仅在 `dev.txt` 存在时（F8 Quantum Console）；玩家侧仍用 IMGUI（`I`）|
| 5 | 重启 | **agent 自动起停**（§7.5），强杀测试档可接受 |
| 6 | S0 空 MOD 批准 | 允许，需要用户在游戏里点一次 |
| 7 | 报告位置 | **开发工作区**：`<工作区>/test-results/`，路径由 `selftest.request` 给出 |

### 待定

无。名称与命令前缀均已定：`Storehand` / `pssh`（见 §11）。

---

## 11. 命名（已定）

**Storehand（店伙计）** — 2026-12-11 定稿。

| 约束（你的要求） | Storehand 怎么满足 |
|---|---|
| 不要 `dock` | 不含 dock；游戏里的空间站停靠语义不会被误读 |
| 保留 "store" | store = 当铺/店铺 |
| 不要 `keeper` | 用 `hand`（farmhand / dockhand 的构词），是"干活的雇工"，不是"店主" |
| 隐含脚本/自动化 | `hand` 暗示"替你干活的人"；脚本语义由扩展名 `.pssh` 承担（形似 `sh` / `pwsh`） |

标识：

| 项 | 值 |
|---|---|
| MOD ID | `storehand` |
| 目录 | `<游戏>/Mods/Storehand/` |
| DLL | `Storehand.dll`（Game 层）+ `Storehand.Core.dll`（纯层）|
| 命名空间 | `Storehand.Core.*` / `Storehand.Game.*` |
| 命令前缀 | `pssh`（和 `.pssh` 同一套 shell 语感）|
| 脚本扩展名 | `.pssh` |
| 测试日志标记 | `[STOREHAND-TEST]` |

未采用：`Dockhand`（dock 歧义）、`Storekeeper`（keeper 不像系统）、`Storeflow` / `Storewright`（已放弃）。
旧占位名 `psst` 已全部替换，只在本文该句与 `SCRIPT_SPEC.md` 的变更记录里作为历史保留。

> 工作区目录名 `ps-storage-task` **保持不变**（按你的要求，只改工作区之外的相关名称）。

---

> 以下实测记录保留当时的实现与测试结果。旧版跨帧预算及分步测试仅作历史记录，当前事件执行契约见 [脚本规范 §9.1](SCRIPT_SPEC.md)。

## 12. S0 实测记录（2026-12-11）

目标：证明「改代码 → 重启 → 读报告」闭环成立。

| 验收项 | 结果 |
|---|---|
| 空 MOD 能加载 | ✅ `mod-audit.log`: `running=True trust=Match caps=files hash=86b6…` |
| 两个 DLL 按 manifest 顺序加载 | ✅ `Storehand.Core.dll` 在前，Game 层运行时能读到 `BuildInfo` |
| `GameItem` 可引用 | ✅ `typeof(GameItem).Assembly == Assembly-CSharp` |
| 世界就绪检测 | ✅ 轮询到 `EmporiumEntry.Instance != null` 才触发 |
| 写报告到工作区 | ✅ `<工作区>/test-results/latest.json`，5/5 checks 通过 |
| 请求消费 | ✅ `selftest.request` → `selftest.request.done` |
| 改文件后的信任 | ✅ 改 `manifest.xml` 重建部署后，`trust=Updated` **自动通过，无弹窗** |
| 控制台 | ⚠ 未手工验证（需要按 `I`）；IMGUI 代码已就绪，挪到 S1 用 `pssh help` 验证 |

产物：`src/Storehand.Core/`、`src/Storehand.Game/`、`mod/manifest.xml`、`tools/deploy.ps1`。

**结论**：闭环成立。首次启用需要人工点一次「激活 + 信任」（用户已授权），
之后只要能力不变，重建部署会被自动批准，一次重启约 30–40 秒（含载入存档）。
两轮报告（23:24、23:27）都拿到了 `passed=5 failed=0`。

**遗留问题**

1. 游戏在 2026-12-11 自动更新到 **1.0.1.5**；此前基于 0.46D 的 API 结论要按新程序集复核
   （已复核 `EmporiumEntry` 根、`ModHook` 32 个搬运钩子仍然存在）。
2. 「载入最新」落在 **slot 4**；`save_4.es3` 与 `save_5.es3` 字节数/时间戳相同，是同一份副本。
3. 控制台热键尚未手工验证。

---

## 13. S1 Provider 实测记录（✅ 完成，2026-12-11）

**已实现**（`src/Storehand.Core/Fields`、`src/Storehand.Game/Providers`）：

- `FieldScope` / `FieldKind` / `FieldValue`（Core，纯 .NET）
- `IFieldProvider` + `FieldContext` + `FieldRegistry`（Game，按 PROVIDER_SPEC 的接口形状）
- 内置 provider：`WorldFieldProvider`、`ItemFieldProvider`、`ContainerFieldProvider`、`LiquidFieldProvider`
- harness 升级为多套件（`s0` / `provider`），报告写 `suites[]`

**最终实测**（2026-12-11 23:48，游戏 1.0.1.5）：`passed=16 failed=0 skipped=0`

| 用例 | 结果 |
|---|---|
| F01 world | ✅ `day=121 cash=72440 open=False` |
| F02 item 标量 | ✅ `uid=2865 value=1200 base=1245 size=16` |
| F03 集合 | ✅ tag=9 type=1 feature=0 |
| F04 布尔 | ✅ stolen/contraband/owned/container/machine |
| F05 contraband_level | ✅ 0 |
| F06 容器 | ✅ `kind=grid locked=False` |
| F07 容器→物品回退 | ✅ Container 作用域读 `id` 回退成功 |
| F08 液体 | ✅ `large_bottled_water liquid=2000000/2000000` |
| F09 未知字段 | ✅ 拒绝并列出候选 `cash,day,open` |
| F10 值类型 | ✅ id=String value=Numeric tag=Set stolen=Bool |
| F11 注册冲突 | ✅ 同名字段先注册者胜出（day=121，未被 999 覆盖）|

**1.0.1.5 下重新核实的取值来源**

| 字段 | 来源 | 备注 |
|---|---|---|
| `day` | `StoreStation.GetDayCounter()` | 静态方法；`StoreDate.GetDateToday()` 在 1.0.1.5 返回 null，**不可用** |
| `cash` | `PlayerStore.Instance.playerCash` | 公共 int 字段 |
| `open` | `StoreShutterButton.Instance` + 私有 `isClosed` | 无公开访问器，需缓存 FieldInfo |
| 容器 `kind`/`locked` | `item.contentWindow.childElement as GameInventory` | 不成立时该字段读取失败 |
| 液体 | 标签 `LIQUID_CONTAINER_TAG`、`LIQUID_CONTAINER_CAPACITY`、`CURRENT_PART_*` | 实测 2L = 2,000,000 游戏单位，与 SPEC 的换算一致 |
| 液体辅助类 | `LiquidContainerHelper`、`WaterLiquidHelper` | 原 `WaterHelper` 已改名，`pour` 阶段要按新名字核对 |

**结论**：S1 门禁 F01–F11 全绿。`free`（剩余空间）已补上并在 S2 实测（F12）。

---

## 14. S2 Selector 实测记录（进行中，2026-12-11）

**已实现**

- Core：`NameSpec` / `Modifier` / `AddressSpec` / `SortSpec`（与将来的解析器共用）
- Game：`Storehand.Select.Selector`
  - 根容器解析（17/18 个根可用；`sold` 在当前存档为空）
  - 裸词解析：内部 id → 显示名 → 类型 → 标签 → 标志词（按档位一次性判定并缓存）
  - 引号 = 显示名、反引号 = id 或 uid、`*`、`#标签` / `@类型` 修饰、逗号 OR
  - 物品枚举（容器直系）、去重、排序（uid/value/base_value/size/id/name）、截断、`Count`
  - 物品内嵌库存（`contentWindow.childElement as GameInventory`）

**实测**（2026-12-11 23:52）：`passed=24 failed=0 skipped=3`

| 用例 | 结果 |
|---|---|
| S01 根解析 | ✅ 17 个 |
| S02 三种寻址 | ✅ id / 显示名 / uid 都命中 |
| S03 `#标签` | ✅ 命中 20 件，全部带 `CONTAINER_TAG` |
| S04 逗号 OR | ✅ 两个选择器合并命中 2 件 |
| S08 多地址 | ✅ front/back 顺序正确 |
| S09 排序+截断 | ✅ value desc 取前 3，顺序正确 |
| S13 未知地址 | ✅ 返回空并记录名称 |
| S14 性能 | ✅ 全店 311 件，0ms |
| S05 裸词优先级 | ⏭ 需要 id 与显示名撞名的夹具 |
| S06 跨语言别名 | ⏭ 目前只认当前语言的显示名 |
| S07 栏（pane） | ⏭ 未实现 |

**Mover（`Storehand.Select.Mover`）**：单件、单目标，`Expel` + `UncheckedAccept`，失败回滚。
实测 `M01` 前台↔后仓往返成功、`M02` 小件移入容器（`machine_bay_ext`）再取出成功；
`M05`（不可移除）/`M06`（目标满）/`M07`（跨帧竞争）需要构造夹具，留给 S4。

**容器 `free`**：`inventoryShape.width * height − Σ GetItemSize()`；实测 `F12: machine_bay_ext free=82`。

> 踩坑：`machine_bay_ext` 占 16 格，塞不进背包，第一版 M02 失败；改为挑 `size <= 4` 的小件后通过。

**S2 剩余**：S05/S06/S07、容器 `free`、`from #BACKPACK_TAG` 这类「物品即地址」的专项用例、
M05–M07 夹具。

---

## 15. S5 事件桥（提前落地，2026-12-12）

解析器还在做，但事件订阅与它无关，所以先落地：

- `Storehand.Events.EventBridge`：用反射拿 `ModHook.Instance` 的 **19 个零参数私有委托**，
  `Delegate.Combine` 订阅、`Delegate.Remove` 退订，每个订阅都保存自己的委托实例。
- `events` 套件 `E01`：订阅前后统计 non-null 钩子数，验证 `before → before+N → before` 对称。
- 带参数的钩子（顾客生成、发明家上架、通宵事件）需要按参数类型构造泛型委托，留到 S5 正式阶段。

> 只在 `OnEnable` 订阅、`OnDisable` 退订；`ModHook.Instance` 尚未创建时订阅数为 0，
> 驱动在世界就绪后会再试一次。

---

## 16. S3 解析器 + S5 事件桥（2026-12-12）

### S3：纯 C# 解析器完成

- `src/Storehand.Core/Lang/`：`Token/Lexer/Diagnostics/Ast/Parser/Compiler`（约 3400 行）
- `tests/Storehand.Core.Tests/`：零 NuGet 控制台 runner，**56 个用例全绿**（P01–P17 + C01–C03/C06/C07）
- 覆盖：无需换行的语句边界、`when` 只在触发行、修饰词紧贴、子句顺序、错误恢复（坏块不吞好块）、
  6 个时机词展开、`on` 全档、钩子全名、中文事件/根名、`pour` 非法组合
- 未做：C04/C05（需要字段目录）、C08（需要执行器）、AST JSON 快照

### S5：事件桥实机验证

- `EventBridge` 用 **`ModReflect`** 访问 `ModHook` 的 19 个零参数私有委托
- 实机 `E01`：**hooks 65→84→65**（订阅 19 个、退订恢复），日志里能看到真实的
  `OnGameLoadedInit/Early/Normal/Late`、`OnLootTablesLoaded` 触发
- `pssh check` + `scripts` 套件：`daily.pssh` 编译通过，坏输入被拒绝并给出行列诊断

### ⚠ 关键教训：不能用裸 `System.Reflection`

第一版事件桥用 `typeof(ModHook).GetField(...)` + `SetValue`，结果：

```
[ModLoader] audit: storehand ... running=False trust=Changed
            note="新版本未通过模组扫描检查"
```

游戏扫描器把裸反射判为未声明能力，**整个 MOD 被拒绝加载**（连日志都没有）。
改成游戏自带的 `ModReflect.Get<T>/Set/Has` 后立刻通过（`trust=Updated`，`running=True`）。

> 结论：Game 层禁止 `System.Reflection`；一律走 `ModReflect`。这条要写进代码规约。

---

## 17. S4 执行器（2026-12-12）

**已实现**（`src/Storehand.Game/Exec/BlockExecutor.cs`、`Scripts/ScriptRuntime.cs`）：

- `take`：地址解析 → 选择器筛选 → `where` 过滤 → 排序/截断 → 入队（按 uid 去重）
- `put`：队列过滤 → 多目标依次 `Mover.TryMove` → `overflow skip/stop`
- `forget`：清空队列
- 条件求值：`= != < <= > >=`、`like`、`regexp`（200ms 超时）、`in`、`and/or/not`、
  `has`（含数量比较）、`with`（容器上下文）
- 脚本加载：`ScriptRuntime.Load()` 编译 `scripts/*.pssh` 并建立块列表（`daily.pssh` 载入 5 块）
- 事件分发：`ModHook` 事件 → `Block.Hooks.Contains(hook)` → 执行对应块

**实测**（2026-12-12 00:40，`exec` 套件）：`passed=33 failed=0 skipped=6`

| 用例 | 结果 |
|---|---|
| X01 | `take 1 * where size <= 4 from inv` + `put to back` → `taken=1 moved=1` |
| X02 | `forget` 清空队列后 `put` 不搬 → `moved=0` |
| X03 | `when day < 0` 整块跳过 |

**S5 补充（01:20）**：

- `pour` **实机通过**：`P30: large_bottled_water(2000000→0) → water_pitcher(0→2000000)`；
  `to drain` 走 `RemoveVolume`，`from faucet` 仍未实现。
- 脚本加载 6 块；`pssh list` / `pssh run <n>` / `pssh reload` 可用。
- `E2E-1` 通过：手动执行块 #5 → `taken=1 moved=1`，物品确实进了后仓。
- 新增 `selftest.request` **热重跑**：驱动每帧比对文件 mtime，改了就跑一次，不用重启游戏
  （`pour` 夹具就是这么在同一个会话里补种子后立即验证的）。

> ⚠ **1.0.1.5 的液体模型坑**：`LiquidContainerHelper.TransferLiquid` 仍读旧标签
> `LIQUID_CONTAINER_CURRENT/MAX`，而现版本实际数据在 `CURRENT_PART_*` + `LIQUID_CONTAINER_CAPACITY`，
> 所以原生调用是**静默 no-op**。执行器改为自己按比例搬运 `CURRENT_PART_*`（受目标容量限制）后才真正生效。

**未做**：`slot`（当前只用原生自动寻位）、`per`（`take` 合并取，未按地址各取一份）、
跨帧预算（当前单块同步执行，上限 200 次操作）、真实开/关店事件的自动触发验证。

**最终合计**：`passed=35 failed=0 skipped=6`（2026-12-12 01:20）。

---

## 18. S4 Core 执行器 + S5 真实事件（2026-12-12 01:35）

### S4：E01–E12 全绿（L0）

`src/Storehand.Core/Exec/Executor.cs`：把队列/预算/跨帧做成纯状态机，依赖窄接口 `IExecutorWorld`
（`ResolveSourceItems` / `ResolveTargets` / `ResolveLiquidItems` / `Pick` / `EvalItem` / `EvalContainer` /
`EvalWorld` / `TryMove` / `Pour` / `Drain` / `Log`），因此可以用假 handle 做 L0。

- `Step(budget)` 以**世界改动次数**计预算（`take` 入队免费，`put`/`pour` 每次移动 1）。
  E08「100 件跨 2 帧」= `take` 一次入队 + 两帧各搬 50。
- 语句级异常隔离（E10）、队列上限 `MaxQueue=1000`、块结束清空并记日志（E06）。
- 测试：`tests/Storehand.Core.Tests/ExecutorTests.cs`，假世界 + 解析真实脚本构造 AST。
- 全量 L0：**68/68 通过**（原 56 + E01–E12）。

> 遗留：游戏内仍跑 `Storehand.Game/Exec/BlockExecutor.cs`（自带 `where`/`with` 求值与选择器集成），
> 与 Core 版是两套实现。X01–X03 用游戏版；Core 版是门禁与将来统一的目标。合并适配器是下一批技术债。

### S5：真实 ModHook 事件触发通过

- `ScriptRuntime.FireEvent` 用 `ModReflect.CallStatic(typeof(ModHook), "FireOn...")` 触发真实事件；
  这也是 `pssh fire` 命令的实现。
- `selftest.pssh` 改绑 `after nightly_services`，避免与 `daily.pssh` 的闭店脚本混在一起。
- 实机日志：

```
[event] OnHandlingNightlyServicesLate
[exec] selftest.pssh:3 taken=1 moved=1 failed=0 skipped=0
```

- `E2E-2` 通过，加上 `E2E-1`（手动执行块）与 `P30`（pour），
  **事件 → 块 → 执行器 → 搬运** 全链路实机验证完成。

**本轮合计**：`passed=35 failed=0 skipped=7`（`P30` 因夹具临时物品在重载后消失而跳过；
同会话内补种子后重跑可 `P30` 通过，见 §17）。

---

## 19. S2 补测 + S6 性能（2026-12-12 01:45）

- **M05 通过**：`dossier` 被 `Mover` 拒绝，原因「物品不可移除」，物品留在原处。
  样本来自 `diag`：全店 311 件里 7 件 `MayRemove=false`。
- **M06/M07**：游戏内难造（满 slot 容器 0 个、竞争需要跨帧），已在文档里映射到 Core 的
  `E03`（overflow skip 保留队列）与 `E12`（排队后失效跳过）。
- **S6 性能门禁（全店查询 < 100ms）通过**：`PF1` 全店 311 件平均 **0.56–0.68ms**；
  `PF2` front 解析 < 0.01ms。
- 新增 `Selector.AllLiveItemsDeep(maxDepth=4, maxItems=2000)` 递归遍历嵌套容器。
- `diag` 新增 D1–D4（不可移除样本、满 slot、液体容器统计、冰箱结构探针）。
  **D4 仍是 `no fridge`**：`inv` 里深度 5 的冰箱走不到，说明中间层存在 `InventoryOf` 返回 null 的节点，
  S07 栏寻址要先解决「嵌套物品可达性」，再谈 pane 结构。

**本轮实机合计**：`passed=42 failed=0 skipped=6`（2026-12-12 01:45）。

---

## 20. S07 栏寻址打通（2026-12-12 01:58）

### 嵌套物品可达性

`InventoryOf(item)` 依赖 `contentWindow`，UI 没打开过的容器拿不到子库存，所以深度 5 的冰箱
一直不可达。改为走**存储图**：`GraphNodeStorage.children` 递归（`Selector.AllLiveItemsGraph`，
深度 8、上限 3000 节点）。

- 可达物品从 **311 → 1342**；
- 液体容器从 11 → **49**（27 有液体、22 空），`POUR` 夹具不再需要临时种植。

### 机器栏（pane）

`D4` 探针给出了冰箱的真实结构：

```
fridge#1932 child=MachineryPanelRow children=3
  [0:GameSlotInventory] [1:GameGridInventory] [2:GameGridInventory]
  roles=power,chill,freeze
```

- `MachineryPanelRow.panels`（ModReflect 读私有字段）→ 每项 `MachineryPanel.role`；
- `row.children` 与 panels 一一对应，就是面板内容库存；
- `Selector.Resolve` 遇到 `Pane` 时：解析容器物品 → 按 **role 或 0 起序号**匹配面板 → 返回该栏库存。

### 实测

`S07: fridge 栏寻址 power=2, chill=2, freeze=2，index0=2`（2 台冰箱 × 3 栏，全部命中）。

**本轮实机合计**：`passed=43 failed=0 skipped=5`（2026-12-12 01:58）。

**S2 剩余**：S05（id/显示名撞名夹具）、S06（跨语言别名索引）。

---

## 21. S05/S06/M06 + 长跑（2026-12-12 02:20）

### S06 跨语言别名

`src/Storehand.Game/Select/AliasIndex.cs`：按 `Item` 表的 `item_<id>_name` 键，向
`LocalizationSettings.StringDatabase.GetLocalizedString(..., enLocale)` 取英文名，建
「别名 → uid」索引；`Selector.DisplayMatches` 在当前语言显示名之外再查别名，
`TryResolveBare` 也把别名归入 Display 档。

实测：`S06: machine_bay_ext 英文别名「Machine Bay (Expanded)」命中`。

### S05 id 优先于显示名（真实撞名夹具）

用游戏自己的改名 API `GeneralHelper.SetCustomName(item, name)` 把 `kids_backpack` 的显示名改成
`machine_bay_ext`，再解析裸词 `machine_bay_ext`：

- 命中真正的 `machine_bay_ext`（id 档），**不**命中被改名的背包；
- 用完 `RemoveCustomName` 还原。

实测：`S05: id 优先于显示名 … hitA=True hitB=False`。

### M06 目标满

`FindFullContainer` 在 1342 件里找到面积用满的 `water_test_container`；
`Mover.TryMove` 拒绝并给出「目标没有可放位置」，物品留在原处。

实测：`M06: water_test_container 已满，拒绝: 目标没有可放位置`。

### POUR 不再需要种夹具

存储图遍历后液体容器有 49 个，`FindLiquidPair` 直接找到成对样本：

`P30: pour water_jug(2226115→0) → water_pitcher(0→2226115)`。

### S6 长跑冒烟

`soak` 套件连续触发 20 次 `nightly_services_late`（真实 ModHook → 块 → 执行器）：

`SO1: 连续触发 20 次 nightly_services_late，耗时 8ms`，无异常、无报错。

**本轮实机合计**：`passed=48 failed=0 skipped=1`（仅 M07 跳过，其语义由 Core 的 E12 覆盖）。

---

## 22. S4 执行器合并（2026-12-12 02:35）

游戏内执行器不再自己维护队列，改为实现 `IExecutorWorld` 适配器 + 复用
`Storehand.Core.Exec.Executor`：

- `BlockExecutor` 只做四件事：地址/选择器解析（`Resolve`/`Pick`）、字段条件求值
  （`Eval` + `FieldRegistry`）、`Mover.TryMove`、液体搬运（`TransferLiquid` + `CURRENT_PART_*` 回退）。
- 队列、`take/put/forget/per`、`overflow`、异常隔离、跨帧预算全部由 Core 的同一份状态机负责。
- 旧的 `ExecuteTake/ExecutePut/ExecutePour` 约 250 行已删除，避免两套语义漂移。
- Core 增加 `ConditionFailed`，供 `RunResult.Skipped` 使用。

**实机回归**（合并后同一套脚本）：

- `X01/X02/X03`：take+put、forget、`when` 跳过全部保持；
- `E2E-2`：真实 `nightly_services_late` 事件触发块执行；
- `P30`：`pour water_jug(2226115→0) → water_pitcher(0→2226115)`；
- L0 执行器 `E01–E12` 仍 68/68。

**本轮实机合计**：`passed=48 failed=0 skipped=1`（仅 M07）。

> 合并过程中把「Adapter 插入位置」算错，误删过适配器；已从备份恢复并重新验证。
> 教训：大段删除前先确认行号区间两端都落在方法边界。

---

## 23. S6 长跑 + 中文根名（2026-12-12 02:20）

### 长跑压力（200 次事件 + 中途 reload）

`soak` 套件：100 次 `nightly_services_late` → `ScriptRuntime.Load()` 热重载 → 再 100 次。

实测：`SO1: 200 次事件（中途 reload 为 6 块），耗时 80ms，内存 -57200KB`
（内存差值是 GC 波动，不代表泄漏；无异常、无报错）。

X07 的语义在这里天然成立：块执行是**单次事件内同步完成**的，reload 发生在两次事件之间，
不存在"执行到一半换 AST"的窗口。

### 中文根名（S06 本地化项）

新增 `Selector.RootAliases`（附录 F 的 18 组中文根名 → 内部 key），
`ResolveName` 裸词先按内部 key 查，查不到再翻别名表。

第一版只抄了 `Compiler.ChineseRoots` 里的「后台」，测试写的是「后仓」（规范正文用词），
`S15` 因此失败（`zh=0 en=1`）。已把两个词都映射到 `back`，待下一轮实机复验。

---

## 24. 最终验收（2026-12-12 02:25）

完整报告见 [`docs/ACCEPTANCE.md`](ACCEPTANCE.md)。摘要：

- **整套实机**：`passed=49 failed=0 skipped=1`（唯一跳过 M07）。
- **S15 复验**：中文根名「后仓」→ back 同一库存。
- **SO1**：200 次事件（中途 reload 6 块）61ms，无异常。
- **DAY1**：`StoreStation.StartDay()` 连续推进 121→124 天，每晚触发一次 `nightly_services_late`，
  无异常（用游戏自己的日切逻辑，等价于 3 次日切；不是连续真实游玩）。

**未覆盖**（如实记录）：`pour from faucet`、I01–I09 与 R01–R12 的逐条用例、M07 真实竞态。
不把「等效覆盖」写成「已通过」。

---

## 25. R 套件 + faucet + slot 降级（2026-12-12 02:40）

### `pour from faucet` 实现

- Core：`IExecutorWorld.FillFromFaucet(target)`；`pour from faucet` 分支解析目标液体容器后逐个灌装。
- Game：`LiquidContainerHelper.AddLiquid` 优先，若总量没变则直接给 `CURRENT_PART_WATER` 加满差值
  （与 TransferLiquid 同样的新标签通道）。
- 实测：`R05: faucet 灌装 3000000 单位`。
- `R06`（未解锁）仍未实现：需要读 `RUSTWATER_TAP`/`GUTTERFLOW_TAP` 解锁状态并跳过 + 日志。

### R 套件（新增 `r`，通过 `selftest.request` 触发）

| 用例 | 结果 |
|---|---|
| R01 转移量 = min(源, 目标剩余) | ✅ `2226115` |
| R03 目标满跳过 | ✅ |
| R04 源空跳过 | ✅ |
| R05 `from faucet` 灌满 | ✅ `3000000` |
| R07 `to drain` 清空 | ✅ |
| R12 `pour` 不进队列、`forget` 不影响 | ✅ |

R07 的实现注意：`RemoveVolume` 在 1.0.1.5 同样读旧标签，原生调用是 no-op；Drain 在调用后
检查总量，若未清零就手动把 `CURRENT_PART_*` 置 0。

### slot 降级

Core 执行器遇到 `slot` 且类型不是 `auto` 时记一行日志「slot 未实现，按 auto 处理」再按原生自动寻位搬运——
行为可预期，但**不是真正的落位语义**。

### 回归

主套件仍 `passed=49 failed=0 skipped=1`；L0 68/68。

---

## 26. R/I 用例继续补齐（2026-12-12 02:55）

### 新增通过

| 用例 | 结果 |
|---|---|
| R02 目标已有液体叠加 | ✅ `297000→3297000/50000000`（不超容量）|
| R08 非法组合 | ✅ 4 种（faucet→drain / drain 源 / faucet 目标 / 源=目标）全部加载期拒绝 |
| R09 非液体目标 | ✅ `kids_backpack` 被跳过，源液体不变 |
| R10 单位换算条件 | ✅ `with liquid >= 2L` 命中并转移 |
| I01 示例脚本加载 | ✅ 2/2 |
| I06 坏块隔离 | ✅ 1 个有效块 + 1 条诊断 |
| I08 reload 稳定 | ✅ 两次 Load 都是 6 块 |

### 一个真实缺口：`liquid` 字段只在 Liquid 作用域可读

`R10` 第一次跑是 0 命中：`with liquid >= 2L` 在 **Item 作用域**求值，
而 `liquid`/`capacity` 只在 `FieldScope.Liquid` 注册，`where`/`with` 里的液体条件全部读不到。

修复：新增 `ItemLiquidFieldProvider`（Scope=Item，字段与实现委托给原 provider），注册后
item 作用域的 `liquid`/`capacity` 可用。F08 的 Liquid 作用域路径不受影响。

### 测试状态依赖

连续 200 次事件 + 若干搬运后玩家背包被清空，X01/E2E/M02/M06 因「源里没有小件」失败。
新增 `EnsureInventoryItems(n)`：执行前把 n 件小件从后仓搬回背包，测试不再依赖存档状态。

主套件恢复 `passed=49 failed=0 skipped=1`；L0 68/68。

---

## 27. I 套件补齐 + faucet 解锁闸（2026-12-12 03:10）

### I 套件（`{"suite":"i"}` 触发，全部通过）

| 用例 | 结果 |
|---|---|
| I01 示例脚本全部加载 | ✅ 2/2 |
| I03 落空 `put` 保留队列、下一次 `put` 兜底 | ✅ `taken=1 moved=1 skipped=1`（用非容器 uid 制造落空，不再依赖"满容器"）|
| I05 同文件块按行号顺序执行 | ✅ `daily.pssh` 5 块，行号升序 |
| I06 坏块隔离 | ✅ 1 有效块 + 1 诊断 |
| I08 reload 稳定 | ✅ 两次 Load 都是 6 块 |

### R06：faucet 解锁闸

`FillFromFaucet` 先查 `NetworkUpgrade.IsUnlocked("RUSTWATER_TAP") / ("GUTTERFLOW_TAP")`
（静态方法，经 `ModReflect.CallStatic`），都未解锁则跳过并记日志。
本存档两个升级都已解锁，所以 R06 仍以「跳过 + 说明」记录，锁定路径没有实机样本。

**未做**：R05 只验证了「灌满」，没有复刻 grade=1 与当日纯度写入（`AddLiquid`/手动水标签只加水量）。

**本轮实机**：主套件 `passed=49 failed=0 skipped=1`；I 套件 `I01/I03/I05/I06/I08` 全绿；L0 68/68。

---

## 28. I07 块级禁用 + I09 日切后分派（2026-12-12 03:25）

### 实现

`ScriptRuntime` 增加块级失败隔离：

- `HashSet<Block> Disabled`；`HandleEvent` 跳过已禁用的块；
- 块执行抛异常时**只禁用该块**并记 `[exec] 块已禁用（运行时异常）`；
- `ActiveBlockCount` / `DisabledCount` 暴露给 harness；
- 提供 `SimulateFailure(index)` 作为 I07 的故障注入入口（只抛一次，走同一条 catch 路径）；
- `Load()` 重载时清空禁用集合（新 AST 重新开始）。

### 实测（`{"suite":"i"}`）

| 用例 | 结果 |
|---|---|
| I07 运行时异常禁用块 | ✅ `异常块被禁用，其余 5 块仍在` |
| I09 日切后事件分派 | ✅ `第 121 天，日切后事件仍可分派（活跃块 5）` |

I 套件现有 **I01/I03/I05/I06/I07/I08/I09** 全绿（I02/I04 由 E2E 与 soak 覆盖）。

> 诚实说明：I07 的故障是注入的（不是真实世界异常），验证的是「禁用与隔离」这条路径；
> I09 只验证日切后分派与块状态，不等于「连续玩 3 天并重新存读档」。

主套件仍 `passed=49 failed=0 skipped=1`；L0 68/68。

---

## 29. 收尾结论（2026-12-12 03:35）

本阶段（收尾目标）做到与没做到的边界，以 `docs/ACCEPTANCE.md` §4 为准，摘要：

**做到**

- `pour from faucet`：灌装 + 解锁闸（`NetworkUpgrade.IsUnlocked`），R05 灌满 3,000,000 单位；
- `slot`：非 `auto` 时降级为自动寻位并记日志，行为可预期；
- R：10/12 实机通过（R06 已实现但本存档已解锁而跳过，R11 无可执行样本）；
- I：I01/I03/I05/I06/I07/I08/I09 通过，I02/I04 由 E2E 与 soak 覆盖；
- M07：尝试后仍以 Core `E12` + I03 作为语义覆盖，并如实标注「非真实并发」。

**没做到（真实边界）**

- faucet 的 grade=1 / 当日纯度未写入，只搬水量；
- `slot keep/index/at` 没有真正落位；
- R11 需要成分字段（`CURRENT_PART_*` 的语义字段）与样本，当前没有；
- 「连续 3 个游戏日真实游玩 + 存读档」只用 `StartDay()` 等效覆盖。

主套件：`passed=49 failed=0 skipped=1`；L0：68/68。

---

## 30. v0.39 语言迁移与代码清理（2026-12-12，已完成主体）

### 已完成

- **Core 语言层**：`src/Storehand.Core/Lang/`——`BlockAst.cs` / `Parser.cs` / `Compiler.cs`，
  共享基座（`Token`/`Lexer`/`Cond`/`ValueLiteral`/`EventTable`）单独保留；
- **Game 运行时**：`ScriptLoader`/`ScriptRuntime` 用 `Compiler`，`BlockExecutor` 执行 v0.39 语句，
  `Selector.ResolveAddresses` 解析地址与虚拟根 `默认`/`垃圾桶`；
- **语句语义**：`take`（默认写 `memory` / `to` 直搬）、`put`（memory 简写）、`forget`、`within`、
  `pour A into B`（faucet/drain 特判）、动词 `activate/toggle/unload/pin/use`；
- **地址修饰**：`with` / `has` / `cell`（`auto`、`keep`、`cell X Y` 都生效；I18 实测 (2,0)）；
- **事件**：编译器展开 15 组 / 32 钩子；`test` 自派发（`FireEvent("test")` → 直接分派）；
- **夹具**：`daily.pssh` / `selftest.pssh` 已改为 v0.39 语法；R/I/X/E2E/P30 脚本同步。

### 代码清理（2026-12-12 18:35）

- 删除旧 `Lang/Parser.cs`、`Lang/Compiler.cs`（事件表拆到 `Lang/EventTable.cs`）、旧 AST 语句类；
- 删除旧 `Game/Exec/BlockExecutor.cs`（旧状态机）与 `Core/Exec/Executor.cs`；
- 从旧执行器抽出 `CondEvaluator` + `LiquidOps`，新 `BlockExecutor` 只依赖这两个助手；
- 删除测试旧实现的用例（P04–P17、C01–C07、E01–E12），保留词法 6 例 + 新语法 31 例；
- `*2` 后缀全部去掉：`Parser2`/`Compiler2`/`BlockAst`/`BlockExecutor`。

### 实机验证（2026-12-12 18:35 清理后复跑）

| 套件 | 结果 |
|---|---|
| 主套件 `all` | **50 通过 / 0 失败 / 1 跳过（M07）** |
| `r` | 10 通过 + R06 跳过（本存档水龙头已解锁）|
| `i` | **16/16 通过**（I01/I03/I05/I06/I07/I08/I09/I10–I18）|
| L0 | **37/37**（6 词法 + 18 解析 + 13 校验）|

### 本轮新增

- **事件桥补全**：19 个零参 + 13 个带参钩子 = **32/32**；E01 `hooks 81→113→81`、E02 32/32；
- **I10**：`take … to` 直搬（不进 memory）；
- **I11**：`within` 默认来源命中；
- **I12**：`pin on/off` 真实翻转原生 pinned 状态；
- **I13**：`test` 自派发事件到达块（`moved=1`）；
- **I14–I17**：`toggle`（storage_bay_large）、`activate`（cert4）、`unload`（kids_backpack）、`use … on`（neuroactive_perfume）都真实调用到原生接口；
- **I18**：`cell 2 0` 精确落位（moved=1，形状坐标 (2,0)）；实现方式 = 写 `modifiedShape` 后 `UncheckedAccept`（照抄 `SlotMarker.AcceptUnchecked` 的顺序）。

### 已知限制（诚实记录）

1. `cell X Y` 已实现并通过 I18；`rot N` / `flip` 的坐标变换已接线（`GridShapeBuilder.SetOrientation/SetFlipped`），
   但**没有实机用例**验证旋转/翻转后的落位；
2. `默认` 的可达根用 `HopperHelper.IsAway` + `PlayerStore.StoreState` 判定；`垃圾桶` 用"大桶空则用小桶、
   小桶有货则用小桶"的启发式，升级状态未直接读取；
3. 动词 `pin`（I12）与 `activate/toggle/unload/use`（I14–I17）都有实机调用断言，但只验证“调用成功”，未校验每种动作的最终世界状态；
4. 解析器对 `where`/`from` 两种顺序都接受，兼容 §4.1 示例 ⑤ 与 §4.4 EBNF 的冲突。

### 待办（下一轮）

- `rot`/`flip` 各补一条实机用例；
- 字段 provider 的加载期校验（排序键类型、未知字段）；
- 带参事件字段（`event.location` 等）接线。

### 已知规格差异（待文档 owner 确认）

- §4.1 示例 ⑤ 写作 `take * where value <= 50 from front`，与 §4.4 EBNF「`from` 在 `where` 之前」矛盾。
  解析器**两种顺序都接受**（各子句最多一次），并已在新 `ParserTests` 覆盖两种写法。

---

## 31. 脚本管理器实现（进行中，2026-12-12）

- 设计见 [SCRIPT_MANAGER_DESIGN.md](SCRIPT_MANAGER_DESIGN.md) v1.6（D21=A）；
- 存储改为 `ModData/storehand/slots/<slot>/scripts/`（`ScriptStore`，全部走 ModHelper）；
- 旧全局目录只在 **dev build** 里作为“播种来源”（缺失时复制，不读取运行）；
- 构建/部署拆分为两档：
  - `tools/deploy.ps1 -DevBuild`：`STOREHAND_DEV_BUILD`、`manifest.dev.xml`（`files`）、
    写 `selftest.request`、复制示例脚本；
  - `tools/deploy.ps1`（默认）：`manifest.xml`（`<Capabilities />`），清掉 request 与示例脚本；
- 玩家构建验证：`-p:StorehandDevBuild=false` 编译 **0 错误**；DLL 内
  `System.IO` / `QFSW` / `SelfTest` 字符串引用均为 **0**；用玩家 manifest 启动后
  mod 正常加载（hook probe 32/32），未被扫描器拒绝；
- 开发自检新增 `menu` 套件：

| 用例 | 结果 |
|---|---|
| MENU1 名称校验 | ✅ 接受 2 / 拒绝 5 |
| MENU2 快捷键注册 | ✅ `KeyBindHelper` 已注册，键名 I |
| MENU3 ModData 写入/读取/删除 + BOM 剥离 | ✅ |
| MENU4 `test` 按脚本过滤（A=2 块，B=1 块） | ✅ |
| MENU5 编译错误不触发测试 | ✅ |

`{"suite":"menu"}` 可单独运行；`all` 也包含它。
当前整套：**55 通过 / 0 失败 / 1 跳过（M07）**；L0 37/37。

### P4 诊断 i18n（已完成）

- `Diagnostic` 增加 `Code` / `Args` / `Fallback`；`Message` 返回英文，`Localized(locale)` 按语言表格式化；
- `MessageCatalog`（Core）：内置英文（默认）+ 中文；`RegisterLocale(locale, table)` 扩展口；
  未知 locale/键回退英文，再回退 `Fallback`；
- 已迁移：**词法 8 条**、**编译 14 条**、**解析 45 条**（`lex.*` / `compile.*` / `parse.*`）；
  解析器内部旧 `AddError/AddErrorAt` 已删除，只保留无键 `LegacyError` API 供第三方；
- 菜单按当前语言渲染诊断；L0 断言改为 `Code`（`lex.unclosed_string`、`compile.unknown_event` 等），37/37 通过；
- 实机 `all` 55/0/1，MENU1–MENU5 全绿。

### P6 原生窗口实测（玩家构建）

- 脚本管理器最终改用游戏 **CustomUI**（`CustomUIManager.CreateWindow` + `CustomUIBuilder`），
  与 F5 存档等 mod 同款窗口风格；不再使用 IMGUI；
- 真实按键/鼠标注入验证：按 I 打开，日志 `[menu] open slot=4 scripts=2`；
  截图确认游戏风格窗口、左栏列表、右栏多行编辑器（从首行开始）、按钮与关闭按钮；
- 新建弹窗为原生小窗口，名称输入框可用，关闭 X 正常；
- 原生标题栏关闭按钮已替换为 `AttemptClose`（有未保存修改会先确认）；
- Tab 插入 4 个空格（打开期间关闭 uGUI 导航事件）；
- 位置写入 `ModData/storehand/ui/window.native.json`；
- 已知限制：TMP_InputField 不能安全实现语法高亮；Windows 输入法候选框为系统浮层；
  MENU6/MENU7 尚未在开发构建实跑（开发构建需重新信任）。

待办：原生窗口按钮/拖动/改绑的最终人工验收；P6 验收表；迁移提示已在列表为空时常驻显示。

---

## 附录 A：目录与产物
```
<游戏>/Mods/Storehand/
  manifest.xml
  Storehand.Core.dll
  Storehand.Game.dll
  Localization/en.csv, zh.csv
  scripts/*.pssh
  providers/*.json          （本轮不加载）
  selftest.request          （测试用，正式发布不带）

<工作区>/test-results/
  2026-12-11T22-00-00.json  （每次运行的报告）
```

> `test-results/` 要加进 `.gitignore`；报告里带 `worldId` 与物品 uid，属于本地数据。

## 附录 B：S0 的最小验收

空 MOD 必须做到：

1. `GameItem` 类型能被引用并打印 `typeof(GameItem).FullName`（证明程序集能加载）。
2. 在 `game_loaded_late` 读到 `selftest.request`，把报告写到 `<工作区>/test-results/`，
   内容含 `saveSlot`、`worldId`、`gameVersion`。
3. 控制台 `pssh help` 能开（热键 `I`），证明 IMGUI 可用；F8 里也能看到同一批命令（若 QC 注册成功）。
4. 退出游戏后文件仍在（证明 `files` 能力可用）。

这四条过了，"改代码 → 重启 → 看报告"的闭环才算成立，后面所有阶段都建立在它上面。
