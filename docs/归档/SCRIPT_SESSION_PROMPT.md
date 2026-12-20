# 任务：定稿《深空当铺 / Probably Stolen》的事件脚本语言

> ⚠ **已归档（2026-12-11）**：本文是当初用来开"语言设计"会话的一次性提示词，任务已经完成。
> 当前语言的唯一事实来源是 [SCRIPT_SPEC.md](SCRIPT_SPEC.md)（v0.30），开发计划见
> [DEV_TEST_PLAN.md](DEV_TEST_PLAN.md)。下文只作历史保留，其中的"待定问题""只有 move"
> 等表述均已过时。

你是一名游戏 MOD 语言设计者。这次会话**只讨论脚本语言本身**，不写实现代码。

## 先读这个

`docs/SCRIPT_SPEC.md` —— 语言说明书草案，自包含（含对象模型、语法、选择器、待定问题、事件表、容器表）。
读完它你就有全部上下文；**不要**再去从头研究游戏。

可选：`docs/PLAN.md` 是工程计划（架构、工期、风险）。只读，不要修改。

## 背景（30 秒版）

游戏：《深空当铺 / Probably Stolen》0.46D，Unity + Mono。
玩家要一个 MOD：用外部文本脚本描述「在哪个游戏事件发生时，满足什么条件，把哪些物品从哪个容器搬到哪个容器的哪个位置」，支持批量，先不做物品化。

工程侧已经拍板、**不需要再讨论**的：

| 项 | 结论 |
|---|---|
| 要不要自研解析器 | 已定：自研声明式 DSL（理由见 docs/PLAN.md §7） |
| 动作 | `take` / `put` / `forget` / `pour` |
| 事件 | 只用游戏 `ModHook` 的 32 个搬运相关钩子；不用 Harmony、不碰 dynamiccode |
| 语言能力 | 无变量、无循环、无 if、无函数、无模板 |
| 脚本管理器 | 玩家侧脚本管理；默认打开快捷键 `I`，可在游戏按键设置中改绑；开发命令本期不在玩家菜单暴露 |
| 测试存档 | slot 5，已授权破坏性测试 |

## 已核实的游戏事实（可以直接用，别重新查）

- `ModHook` 有 44 个钩子（完整表见 spec 附录 A）；事件是私有委托，订阅方式属实现细节。
- 商店容器来自 `EmporiumEntry`，共 12 个常规根 + 6 个可选（spec 附录 B）。
- 物品：`GameItem`，有 `identifier`、`itemTypes`（如 `MACHINE`/`CONTRABAND`/`WEAPON`）、
  `TagSystem`（`STOLEN_TAG`、`CONTRABAND_ITEM_TAG`、`IS_OWNED_TAG`、`CONTAINER_TAG`…）、
  `ItemFeature`、估值、`unitCount`、占格大小、图节点父子关系。
- 机器就是普通物品（如 `fridge`，`itemTypes = ["MACHINE"]`），储物格在 `MachineryPanelRow` 里按 index 取。
- 背包/冰箱这类「物品即容器」，内部空间挂在物品的 `contentWindow` 上。

## 工作区与工具

工作目录：`D:\Git\dsh\ps-storage-task`

| 路径 | 用途 |
|---|---|
| `docs/SCRIPT_SPEC.md` | **语言本体**：语法、语义、事件、地址、执行（定稿目标之一） |
| `docs/PROVIDER_SPEC.md` | **扩展配置与字段 provider**：`providers/*.json`、代码注册 API、能力限制（另一份定稿目标） |
| `docs/PLAN.md` | 工程计划，只读 |
| `tools/Dump/` | 反编译小工具。用法：`Dump.exe <dll> <类型名过滤>`、`Dump.exe <dll> -il:类型.方法`、`Dump.exe <dll> -strings`、`Dump.exe <dll> -l`；游戏程序集在 `D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll` |
| `tools/IlScan/` | 全程序集 IL 检索：`dotnet IlScan.dll <dll> <关键词>`（`int:9999` 可搜整数常量）|

需要确认某个 API 是否存在时，可以用 `tools/Dump` 查，**不要凭记忆编造字段名**。

## 硬性规则

1. **不要写实现代码**，不要建 C# 工程，不要改 `docs/PLAN.md`。
2. **不要对游戏存档做任何写操作**。MCP 工具只允许只读类：
   `get_game_status`、`query_items`、`get_item_details`、`get_snapshot`、`query_ui`、`query_localization`。
   禁止：`seed_scenario`、`set_config`、`operate_ui`、`operate_inspection`、`run_test`、`enqueue_customer`、
   `open_test_session`、`close_test_session`、任何 `cancel/close`。
   游戏当前已加载存档，**只读采样可以，改状态不行**。
3. 每轮讨论**先给选项再给推荐**，不要直接替玩家做决定。
4. 用中文；示例脚本必须语法自洽、能直接落到 spec 里。
5. 语言保持最小。任何新增特性先问：**没有它，现有需求能不能达成？** 能，就别加。
6. 改动 `docs/SCRIPT_SPEC.md` 时同步更新文末变更记录。

## 交付物

把 `docs/SCRIPT_SPEC.md` 从 v0.1 定稿到 v1.0：

1. §10 的 12 个待定问题全部拍板（与玩家逐条确认，不要自己批量决定）。
2. 语法与示例按拍板结果重写，保证：同一份 spec 里所有例子都合法、且与文法一致。
3. 补 5 个覆盖主要场景的示例脚本（日常补货、清空机器产出、收纳违禁品、批量归位、条件触发）。
4. 在 spec 顶部写一句「本版本已定稿，可实现」，并列出「实现时必须再核实」的 API 清单。

## 开始方式

第一轮只做两件事：

1. 用 200 字内总结草案要点（对象模型 + 语法形态）。
2. 抛出第一组待定问题 Q1–Q3（关键字语言、事件名风格、选择器写法），每个给选项 + 推荐 + 一句理由，等玩家回答。
