# Probably Stolen 扩展配置与字段 provider（v0.2）

> **这份文档是什么**：脚本里所有条件字段（`value`、`liquid`、`day`、`mana`…）**从哪来、怎么扩展**。
> 它与语言语法分离，面向模组作者与实现者。
>
> **配套**：`docs/SCRIPT_SPEC.md` 是语言本体（语法、语义、事件、地址）。
>
> 内置 provider 返回的 `Set` 分别保存 TYPE 名、已启用 TAG 键和可见 Feature 类别。带键路径和状态比较由条件求值器处理，见[脚本规范 §8.2.1](SCRIPT_SPEC.md#821-typetag-与-feature)。
> **状态**：草案，随语言规格同步演进。

---

## 1. 边界

- 语言文档规定"字段名怎么出现在脚本里、怎么比较"；
- 本文档规定"字段的值由谁提供、怎么注册"。

**所有字段统一走 provider**，包括本体自带的：`day` / `cash` / `value` / `tag` / `liquid` / `event.location`……内置字段只是"随 MOD 一起注册的内置 provider"，与第三方 provider 走同一条路径、同一套索引、同一套报错。

字段成员判断 `tag has X` 等从 provider 读取键集合。容器路径上的 `:has(…)` 由选择器处理。显式 `tag.X` 和 Feature 状态属性由条件求值器读取。

## 2. 模型

### 2.1 接口与上下文

```csharp
public enum FieldScope { World, Item, Container, Liquid, Event }

public readonly struct FieldContext {
    public readonly FieldScope Scope;
    public readonly GameItem   Item;       // Item / Liquid 作用域；Container 作用域下是容器物品
    public readonly GameItem   Container;  // Container 作用域
    public readonly EventArg   Event;      // Event 作用域
    public readonly int        Depth;      // 从搜索根到 Item 的深度
}

public interface IFieldProvider {
    FieldScope Scope { get; }
    IEnumerable<string> Fields { get; }
    bool Supports(in FieldContext ctx);
    bool TryGet(in FieldContext ctx, string field, out FieldValue value);
}
```

- `in` 传结构体，避免每次求值分配；
- 没有 `ModId`：命名空间由注册来源决定（§2.3）。

### 2.2 作用域与内置字段

| 作用域 | 内置字段 | 用在 | 备注 |
|---|---|---|---|
| `World` | `day`、`cash`、`open` | `when` | 每次触发求值一次 |
| `Item` | `id`、`name`、`uid`、`value`、`base_value`、`size`、`depth`、`category`、`tag`、`type`、`feature`、`stolen`、`contraband`、`contraband_level`、`owned`、`is_container`、`is_machine`、`broken`、`powered` | `where` | `tag`/`type`/`feature` 是**集合** |
| `Container` | `free`、`locked`、`kind`、`depth` | `with` | 未命中时回退 `Item`（容器本身是物品）|
| `Liquid` | `liquid`、`capacity`、各成分名 | `where` / `with` | 成分名由 `Liquid` 注册表动态生成 |
| `Event` | `event.location` 等 | `when` | 按事件类型提供 |

### 2.3 命名空间

**由注册来源决定，不由 provider 自称**：

| 来源 | 命名空间 |
|---|---|
| 代码注册 | `ModLoader.CallingModId()`（取不到再退 `ModIdOfAssembly(Assembly.GetCallingAssembly())`）|
| JSON（在别的模组目录里）| 该模组的 `ModManifest.ID` |
| JSON（在本 MOD 目录里）| 文件顶层的 `id`（必填）|

### 2.4 多 provider 与冲突

一个模组可以注册任意多个 provider。

| 情形 | 行为 |
|---|---|
| 同模组多个 provider，字段名互不重复 | 正常共存 |
| 同模组、同 `scope` 下字段重名 | **注册失败**（否则 `modid:字段` 仍有歧义）|
| 不同模组同名字段 | 允许；裸名按注册顺序 + 加载期警告，`modid:字段` 消歧 |
| 与内置字段重名 | **禁止**（第三方不能改 `value` 的语义）|

命名只有两层：**模组 ID + 字段名**。上表约束原始字段键。不同键的译名反查冲突按[本地化设计 §6.1](PROVIDER_I18N.md#61-译名反查冲突)处理，同一优先级取先定义者并告警。

### 2.5 求值规则

1. **加载期建索引**：收集所有 provider 的 `Fields`，得到 `(scope, 字段名) → provider 列表`；
2. **运行期派发**：按索引取候选，依次 `Supports` → `TryGet`，第一个成功的胜出；
3. **回退**：`Container` 作用域未命中时，用同一个物品再走 `Item` 作用域；
4. **报错**：脚本引用的字段没有任何 provider 声明 → **加载期报错并列出该作用域的候选**。

### 2.6 约束

- `Supports` 必须是纯函数，**只依赖物品的静态身份**（`identifier` / 类型 / `uid`）；依赖动态状态的条件放进 `TryGet` 返回 `false`。
- `TryGet` 无副作用，可以每次求值都调用。
- `Fields` 注册后不再变化。
- 满足前两条，实现层可安全缓存 `(scope, 字段, identifier) → provider`，常规求值降到一次字典查表。
- 内置 provider 标记「总是支持」，派发时跳过 `Supports` 调用。

### 2.7 值类型与比较

`FieldValue` 是闭集，避免 `object` 装箱与类型歧义：

| Kind | 携带 | 比较规则 |
|---|---|---|
| `Int` / `Long` | 整数 | 同为整数按 `long`；与浮点混比时按 `double` |
| `Float` | 浮点 | 按 `double` |
| `Bool` | 布尔 | 只能 `=` / `!=` |
| `String` | 字符串 | 序数比较；可用 `like` / `regexp` |
| `Set` | 字符串集合 | 用 `has`、`not has`、`has any/all/none` 判断成员。内置集合字段的具体比较语义见脚本规范 §8.2.1。 |
| `Object` | 任意对象 | `Equals`，不能比大小 |

类型不匹配或非法比较（如集合比大小）→ **加载期报错**；运行期取不到值 → 谓词 false + 限流日志，不抛异常。

## 3. JSON 扩展配置

### 3.1 加载位置

| 位置 | 命名空间来源 |
|---|---|
| 本 MOD 目录下的 `providers/*.json` | 文件里的 `id`（必填）|
| **每个已加载模组目录**下的 `storehand/providers/*.json` | 该模组的 `ModManifest.ID`（写了 `id` 必须一致）|

- 两处都按文件名字典序；注释由 `Newtonsoft.Json` 直接支持。
- 第二处是**可选依赖**的正解：没装本 MOD 时它只是一个普通文件，不产生任何依赖。
- 来源枚举：`ModLoader.Mods` 里每个 `LoadedMod.FolderPath`，需在所有模组加载完成后扫描（时机待核）。

### 3.2 Schema

一个 JSON 文件 = **一个模组的一组 provider**：`providers` 里每个对象对应代码里的一个 `IFieldProvider`，顶层 `id` 是它们的命名空间。

```json
{
  "id": "mymod",
  "providers": [
    {
      "scope": "item",
      "supports": "#MYMOD_ITEM_TAG",
      "fields": {
        "mana":      { "tag": "MYMOD_MANA_INT", "tagType": "int", "type": "int" },
        "mana_kind": { "field": "customText", "type": "string" }
      }
    },
    {
      "scope": "container",
      "supports": "#MYMOD_CONTAINER_TAG",
      "fields": { "charge": { "tag": "MYMOD_CHARGE_INT", "tagType": "int", "type": "int" } }
    }
  ]
}
```

| 字段 | 必需 | 说明 |
|---|---|---|
| `id` | 视来源 | 命名空间；本 MOD 目录必填，别的模组目录可省 |
| `providers[]` | 是 | 一个对象 = 一个 provider |
| `providers[].scope` | 是 | `world` / `item` / `container` / `liquid` / `event` |
| `providers[].supports` | 否 | 选择器，编译成 `Supports`；缺省 = 全部 |
| `providers[].fields` | 是 | 字段名 → 取值来源 |
| `fields[].tag` + `tagType` | 二选一 | 读 `TagSystem` 标签值（零反射）|
| `fields[].field` | 二选一 | 以作用域对象为根的成员链（缓存 `MemberInfo`）|
| `fields[].type` | 否 | `int` / `long` / `float` / `bool` / `string` / `set` / `object`，默认 `object` |

`type: "set"` 表示返回值按集合比较（如第三方也提供"标签集合"这类字段）。

### 3.3 校验

| 情况 | 行为 |
|---|---|
| JSON 解析失败 | 整份文件跳过并报错 |
| 本 MOD 目录缺 `id`，或 `id` 与所在模组不一致 | 整份跳过并报错 |
| `scope` / `fields` 缺失或非法 | 该 provider 报错 |
| 同一 `id` + `scope` 下同名字段 | 报错（模组内必须唯一）|
| 字段名与内置字段重名 | 报错（不允许覆盖）|
| `tag` 与 `field` 同时出现或都没有 | 该条报错 |
| `tagType` / `type` 非法 | 该条报错 |
| `tag` 标签不存在、`field` 成员不存在 | 警告 + 该字段不可用；引用它的脚本加载期报错 |
| `supports` 选择器解析失败 | 该条报错 |
| 未知字段 | 忽略并记 debug 日志（向前兼容）|

### 3.4 能力限制（官方扫描器）

- 官方文档：扫描器 v4 把 `dynamic-code`、`reflection-external`、`native`、`threads` 列为受限能力；Workshop Compatible 会编掉"运行时程序集加载"与"计算类型的热重载反射"。
- 因此本扩展**不生成任何代码**：不用 `Expression.Compile`、不用 `Reflection.Emit`；`field:` 只走缓存的 `MemberInfo`。
- `field:` 指向第三方程序集的类型可能被判为 `reflection-external`；发布版建议第三方数据走 `tag:`。

## 4. 代码注册 API

```csharp
namespace Storehand {
  public static class Api {
    public static int  Version { get; }      // 单调递增，供对方判断兼容
    public static bool IsReady { get; }

    // 可重复调用；命名空间由调用方模组自动识别
    public static bool Register(IFieldProvider provider);
    public static bool Unregister(IFieldProvider provider);
  }
}
```

- **命名空间**：注册时用 `ModLoader.CallingModId()` 判定调用方；`false` 表示不是有效模组、未就绪或字段冲突。
- **多 provider**：同一模组可注册任意多个；同 `scope` 下重名 → 注册失败。
- **回滚**：`Unregister(provider)` 移除该 provider 的全部字段，`OnDisable` 时调用。

| 方面 | 说明 |
|---|---|
| 依赖 | 硬依赖：编译期引用本程序集，并在 `manifest.xml` 的 `Prerequisites` 声明 |
| 性能 | 直接委托，无 JSON 解析、无反射；适合热路径字段 |
| 自由度 | 可以返回**计算值**或**集合**（如 `mana / max_mana`），JSON 表达不了 |
| 顺序 | **内置 → JSON → 代码**；同名字段按注册顺序，带前缀优先 |
| 失败 | 一律返回 `bool`，不向调用方抛异常 |

没装本 MOD 时对方会加载失败；想躲开引用只能反射查找（要求程序集已加载）或 `Assembly.Load`（Compatible 版会编掉），都不满足可选依赖。**所以：要可选 → 用 JSON；要性能/自由度 → 用代码并接受硬依赖。**

## 5. 待讨论

| # | 事项 | 现状 |
|---|---|---|
| A | **手工别名注册**（`alias`）| **暂不做**。当前别名索引只来自 i18n 与玩家改名；若将来需要简称/俗称，再设计数据源 |
| B | 第三方 provider 返回集合 | 接口上已允许（`FieldValue.Set`），JSON 侧只有 `type: "set"` 的声明，具体来源尚未设计 |
| C | provider 版本协商 | 现在只有 `Api.Version`；字段级版本未设计 |
| D | 扫描时机 | 跨模组目录扫描必须在所有模组加载完成后进行，具体时机待核实 |
| E | 字段单位/量纲 | `FieldValue` 不带单位；液体用容量单位、其它字段用裸数值 |

---

## 变更记录

| 版本 | 日期 | 变更 |
|---|---|---|
| v0.1 | 2026-12-11 | 从 `docs/SCRIPT_SPEC.md` §11.1–§11.3 抽出，成为独立文档 |
| v0.2 | 2026-12-11 | **全部字段统一走 provider**（含 `when` 的 `World` 作用域）；接口改为 `IFieldProvider` + `FieldContext`（带 `Container`/`Event`/`Depth`）；`FieldValue` 增加 `Set` 类型与集合比较规则；补内置字段清单、容器→物品回退、内置 provider 跳过 `Supports`；`has` 明确由解析器处理 |
