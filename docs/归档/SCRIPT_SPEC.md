# Storehand 脚本语言说明书（v0.41）

> **阅读指南**｜本文保留 v0.41 规则和迁移记录。标题标有「已过期」的内容只供对照，请勿直接复制示例。
>
> 写新脚本请先看[统一选择器文法](SELECTOR_DESIGN.md#6-语言边界与完整文法)和[迁移对照表](SELECTOR_DESIGN.md#121-从-v041-迁移)。本篇的事件契约见 §8.4–8.5，执行时序见 §9.1。
> 「部分已过期」只涉及标题或提示点出的规则。TYPE、TAG、Feature 的字段访问和成员判断见 §8.2.1。
>
> **事件契约**：v0.41 的 §8.4 和附录 A/F 已同步到 Core 事件表、编译诊断、Game 事件派发与自检夹具。v0.40 实测依据见 [OUTDOOR_EVENT_PROBE.md](OUTDOOR_EVENT_PROBE.md)。
> **日期**：2026-12-15
> **上一版**：v0.40（根寻址与外出事件实测）

---

## 1. 一句话定位

用纯文本规则描述：**在哪个游戏事件发生时、满足哪些条件，把哪些物品从哪个容器搬到哪个容器**。

它不是编程语言。没有变量、没有循环、没有 `if`、没有函数。一个**块** = 一个触发 + 一串搬运语句，中间靠一个虚拟地址 **`memory`（暂存）**衔接。

## 2. 硬约束（已拍板）

| 约束 | 说明 |
|---|---|
| 语句集合固定 | `take` / `put` / `forget` / `pour` / `within` + 物品动作 `activate` / `toggle` / `unload` / `pin` / `use … on …`；不生成、不删除、不卖货、不改价 |
| 只用公开事件 | 向脚本只绑定 v0.41 白名单的 10 个原生钩子，汇总为 5 个语义事件；`on` 直写原生钩子只限该白名单，另有 MOD 自派发的 `test`（附录 A）。存档快照等内部流程可另行订阅生命周期钩子，但不向脚本开放；不做 Harmony 补丁、不碰 `dynamiccode` |
| 无变量 / 无流程控制 | 不引入 `let`、`if`、`for`、函数、模板。条件写在 `when`（块级）与 `where`（语句级）里，不是分支 |
| 有缓冲 | 一次触发执行期间存在一个虚拟地址 `memory`（暂存），`forget` 可清空（§7.7）|
| 确定性 | 同样的世界状态 + 同一份脚本 = 同样的执行顺序与结果；同一件物品只搬一次 |
| 同步执行 | 游戏主线程在事件回调返回前处理完本次脚本（§9.1）|
| 不崩游戏 | 解析错误与运行期异常全部被捕获，只影响出错的块（§9.3）|

## 3. 对象模型

```
文件 File
└── 块 Block          触发（事件 + 时机 + 条件）+ 语句序列
    ├── 触发行        <时机词> <事件> [, <事件>]* [when <条件>]
    └── 语句*          take … / put … / forget / pour … / within … / activate … / toggle … / unload … / pin … / use … on …
```

执行时另有**一个**隐式对象：

- **`memory`（暂存）**：块执行期间的虚拟地址，`take` 默认写这里，`put` / `take … from memory` 从这里取，`forget` 清空，块结束自动清空。

### 旧版对象分类（已过期）

现行规则用同一套路径选择物品和容器，见[路径与过滤](SELECTOR_DESIGN.md#2-路径与过滤)。

1. **事件**：游戏生命周期节点（开店、关店、起床、入睡……），带**时机**（早期/标准/晚期）。
2. **地址**：`front`、`fridge`、`fridge freeze`、`#BACKPACK_TAG`——描述"哪个容器"。
3. **选择器**：`take` / `put` 后面的"什么"，是 `where` 的简写形式，支持中文名（§6.3）。
4. **条件**：`where`（物品谓词）；容器条件 `with` 与内含物条件 `has` 都是**地址修饰词**（§6.1）。

### 暂存与直接搬运

**关键心智模型**：`take` 从地址里**挑**东西。不写 `to` 时挑进 `memory`（暂存），写了 `to` 就直接搬；`put` 只做"把 `memory` 里的东西放到地址"这一步。挑和放是分开还是合一，由 `to` 决定——这既是 SFM 的习惯，也是"先试展示柜、放不下再进暗格"这种降级链的实现方式。

## 4. 语法

### 4.1 一份完整脚本（覆盖五个主要场景）（已过期）

> 示例②的冷藏栏改写为 `fridge::chill`。示例④的 `backpack` 现在只指装备的背包。完整示例见[现行场景推演](SELECTOR_DESIGN.md#9-完整场景推演)。

```
-- scripts/日常.pssh

-- ① 日常补货：睡醒后把后仓的存货补到展示柜
after sleep do
    take 5 per from back where not broken
    put to showcase
end

-- ② 清空机器产出：关店后把冰箱冷藏栏的成品收走
after close_store do
    take from fridge chill
    put to back
end

-- ③ 收纳违禁品：关店后把后台的违禁品收进暗格，贵的先收
after close_store when day >= 10 do
    take max by value contraband from back where value >= 200
    put to hidden
end

-- ④ 批量归位：从夜间地点返回店里后，把所有背包里的东西倒回后台
after return do
    take from backpack
    put to back
end

-- ⑤ 条件触发：第十天以后、现金紧张时，开店后将前台便宜货丢进垃圾桶
after open_store when day >= 10 and cash < 5000 do
    take * from front where value <= 50
    put to trashbin
end
```

上面五条覆盖了主要场景。公开事件使用 `before` / `after`；`on` 只用于精确写白名单里的原生钩子或调试事件 `test`（§8.4）。

### 4.2 最小块

```
after sleep do
    take from hidden
    put to showcase
end
```

未写的数量、筛选、排序和落位按[现行动作规则](SELECTOR_DESIGN.md#8-动作和执行状态)处理。

### 4.3 结构规则

- 一个文件可含多个块；块的执行顺序 = 文件名（字典序）→ 文件内出现顺序。
- 块用 `do` 打开、`end` 关闭。
- 换行和缩进不划分语句。路径中的空格可以表示后代关系，核心词和 `@`、`#` 修饰词必须紧贴。
- 语句**不需要终结符**。语法是自界定的：每条语句由首关键字唯一确定，子句由子句关键字界定，块由 `end` 收尾（§4.5）。所以不使用分号。
- `--` 到行尾是注释；字符串里的 `--` 不算注释。
- 字符串用双引号或单引号，两者含义相同；支持 `\"` `\\` `\n`。
- 块不命名、没有优先级；日志与报错用 `文件名:行号` 定位。

### 4.4 文法（EBNF）（已过期）

> 完整替代文法见[统一选择器 §6](SELECTOR_DESIGN.md#6-语言边界与完整文法)。

```ebnf
file       := block*
block      := trigger "do" stmt* "end"
trigger    := ("on" | "before" | "after") event ("," event)* ["when" cond]
              -- before / after：5 个公开语义事件或 test
              -- on：原生钩子白名单或 test
stmt       := takeStmt | putStmt | forgetStmt | pourStmt
            | verbStmt | withinStmt

itemRef    := [selector] ["from" ("memory" | addrList)] ["where" cond]

verbStmt   := ("activate" | "toggle" | "unload") itemRef
            | "pin" itemRef ("on" | "off")
            | "use" itemRef "on" itemRef

takeStmt   := "take" [count ["per"]] [sort] itemRef
              ["to" ("memory" | addrList) ["overflow" ("skip" | "stop")]]
putStmt    := "put"  [count ["per"]] [sort] [selector] ["where" cond]
              "to" addrList ["overflow" ("skip" | "stop")]
forgetStmt := "forget"
pourStmt   := "pour" pourOperand "into" pourOperand
pourOperand:= "faucet" | "drain" | itemRef
withinStmt := "within" addrList "do" stmt* "end"

count      := INT
sort       := ("max" | "min") "by" key
event      := IDENT
value      := INT | DECIMAL | VOLUME | PERCENT | STRING | IDENT | "true" | "false"
DECIMAL    := INT ["." INT]
VOLUME     := DECIMAL ("L" | "ml" | "ul")   -- 大小写不敏感：L=10^6、ml=10^3、ul=1
PERCENT    := DECIMAL "%"
addrList   := addr ("," addr)*
addr       := [addrCore] selMod* [pane] addrMod*
addrMod    := "with" cond
            | "has" [op INT] [selector]
            | "cell" cellSpec
cellSpec   := "auto" | "keep" | INT INT ["rot" INT] ["flip"]
addrCore   := NAME | STRING | "`" (NAME | INT) "`" | "*"
pane       := IDENT | INT
key        := path                     -- 由 provider 提供，加载期校验可排序

selector   := selItem ("," selItem)*
selItem    := [selCore] selMod*
selCore    := NAME | STRING | "`" (NAME | INT) "`" | "*"
selMod     := ("#" | "@") (NAME | STRING)
NAME       := [A-Za-z_\u4e00-\u9fff][A-Za-z0-9_\u4e00-\u9fff]*

cond       := orExpr
orExpr     := andExpr ("or" andExpr)*
andExpr    := notExpr ("and" notExpr)*
notExpr    := ["not"] ("(" cond ")" | cmpExpr | path)
cmpExpr    := path ("=" | "!=" | ">" | ">=" | "<" | "<=") value
            | path "like" STRING
            | path "regexp" STRING
            | path "in" "(" value ("," value)* ")"
path       := "event" "." IDENT | [(NS ":")] IDENT
NS         := IDENT          -- 模组 ID，用于字段名消歧
op         := "=" | "!=" | ">" | ">=" | "<" | "<="
```

> 说明：`take`/`put` 后面的子句顺序固定；`when` 只能出现在触发行；`where` 只能出现在语句上。
> 修饰词（`#` / `@`）必须**紧贴**核心词，中间不能有空白。
> `cond` 是纯比较表达式，`when` / `where` / `with` 三处共用同一套。
> `cell` / `has` 都写在地址里，不是语句子句（§6.1）。

### 4.5 换行与语句边界

语法不依赖换行。下面两种写法完全等价：

```
take 5 max by value contraband from front where value >= 200
```

```
take 5 max by value contraband
     from front
     where value >= 200
```

解析器按关键字判断边界，**不需要分号**：

| 边界 | 判定方式 |
|---|---|
| 语句开始 | 首关键字是 `take` / `put` / `forget` / `pour` / `within` / `activate` / `toggle` / `unload` / `pin` / `use` 之一 |
| 语句结束 | 遇到下一个语句首关键字，或 `end` |
| `take` 内部 | 数量段 `max`/`min by`；短语 `from` → `where` → `to` → `overflow`（每个最多一次，顺序固定）|
| `put` 内部 | 子句关键字 `where` / `to` / `overflow`，落位写作 `:cell(…)` |
| `pour` 内部 | `into` 分隔两个物品引用 |
| `within` 内部 | `do` … `end` |
| 块结束 | `end` |

因此整个块写在一行也合法：

```
after close_store do take from front put to hidden end
```

唯一的硬边界是块：`do` 必须与 `end` 成对。字符串里的关键字不参与边界判定。

## 5. 词法

### 5.1 标识符与字面量

| 词 | 规则 | 例 |
|---|---|---|
| 标识符 | 以字母或下划线开头，可含数字与中文 | `close_store`、`CONTRABAND_ITEM_TAG`、`儿童背包` |
| 字符串 | 双引号或单引号，含义相同，可转义 | `"*背包*"`、`'儿童背包'` |
| 整数 | 十进制 | `10` |
| 小数 | 点号小数 | `1.2`、`99.9` |
| 容量 | 小数 + 单位，**大小写不敏感** | `1.2L`、`120ml`、`5ul`（L=10⁶、ml=10³、ul=1 游戏单位）|
| 百分比 | 小数 + `%` | `10%`、`99.9%` |
| 布尔 | `true` / `false` | `stolen = true` |
| 注释 | `--` 到行尾 | `-- 闭店后收违禁品` |

`#`、`@`、`.` 是符号，词法上直接切断标识符，所以不需要空格：`fridge#FRIDGE_TAG` 切成 `fridge`、`#`、`FRIDGE_TAG` 三个 token。

### 5.2 中文只用于"名字"，不用于关键字

关键字**只有英文**一套（不做中英双写）。中文只出现在**名称**的位置上——也就是那些本来就来自游戏、随游戏版本和语言变化的词：

| 类别 | 中文样例 | 解析时机 | 来源 |
|---|---|---|---|
| 事件名 | `关店`、`睡觉`、`开店` | 加载期 | 共享本地化别名配置的 `event.*`（附录 F 为随附中文示例）|
| 根容器 | `前台`、`暗格`、`后仓` | 加载期 | 同一套共享本地化别名配置的 `root.*`（附录 F 为随附中文示例）|
| 栏名 | `冷藏区`、`冷冻区` | 运行期 | 游戏本地化（`mech_fridge_label_*`）|
| 物品名 | `儿童背包`、`铁锭` | 运行期 | 游戏本地化 + **玩家改名** |
| 类型名 | `食物`、`医疗品`、`日用品` | 运行期 | 游戏 Mechanic 表中的 type_* 项|

因为中文 token 不可能与英文关键字冲突，**中文名可以裸写**，不必加引号：

```
after 关店 when day >= 10 do
    take 违禁品 from 前台
    put to 暗格
end
```

事件和根别名来自 `mod/config/aliases/`。脚本按每个有效语言分别读取 `aliases.<locale>.properties` 和 `aliases.<locale>.extra.properties`，随附的旧版 `aliases.properties` 归入 zh。原始事件名与根 ID 无需翻译。

名称里含空格或标点时用双引号包起来（`"儿童 背包"`）。

**标准名与别名**：内部名（物品 id、根名、栏 role）是唯一的标准名；中文名、本地化名都只是**别名**，随时可能变、随时可能缺，标准名永远兜底。别名与标准名在**同一个优先级序列**里参与匹配，没有"中文优先"或"英文优先"的区别；裸词解析时**内部名永远排第一**（§6.3）。

**别名索引是自动建的**，不需要逐条配置：

| 来源 | 取法 | 覆盖 |
|---|---|---|
| 内部名 | 物品目录里每个 `GameItem.identifier` | 全部物品 |
| 显示名（游戏物品）| Unity Localization `Item` 表，键 `item_<id>_name` | **所有已装语言**（可跨语言读取）|
| 显示名（模组物品）| `LoadedMod.Localization[locale][key]`（内存里按语言分桶）；`ModHelper.GetLocalized` 只是取当前语言 + 英文兜底 | **所有随模组提供的语言**；物品名 key 的约定待核 |
| 玩家改名 | 活对象的 `GameItem.name` | 当前存档 |

**别名索引完全自动，不接受手工配置**。想要简称/俗称，目前只能靠 `GameItem.name`（改名）或本地化表里本来就有这个名字；**手工别名注册记为待讨论**（见 `docs/PROVIDER_SPEC.md` §5）。

**解析失败的处理**：事件名、根名在加载期解析，解析不到直接报错并列出候选；物品名、类型名、标签名解析不到时该选择器不命中任何物品。

### 5.3 关键字表（全部为英文）

| 关键字 | 作用 | 关键字 | 作用 |
|---|---|---|---|
| `on` / `before` / `after` | 触发（时机）| `take` / `put` | 搬出 / 搬入 |
| `from` / `to` | 来源 / 目标 | `where` | 条件 |
| `do` / `end` | 块边界 | `max` / `min` / `by` | 排序取前 N |
| `when` | 块条件 | `asc` / `desc` | 升序 / 降序 |
| `per` | 每个容器各一份 | `cell` | 落位 |
| `rot` | 旋转角度 | `flip` | 水平翻转 |
| `auto` / `keep` | 自动 / 原位 | | |
| `overflow` / `skip` / `stop` | 溢出策略 | `forget` | 清空 memory |
| `memory` / `暂存` | 暂存地址 | `默认` / `default` | 可达根集合 |
| `垃圾桶` / `trashbin` | 升级前后的垃圾桶 | | |
| `and` / `or` / `not` | 逻辑 | `has` | 容器内含 |
| `with`（已过期） | 改用 `[条件]` | `within` | 作用域块 |
| `activate` / `toggle` / `unload` | 物品动作 | `pin` / `use` | 物品动作 |
| `into` | `pour` 的物品分隔符 | `on` / `off` | `pin` 状态（`on` 也是触发词）|

**保留字规则**：以上全部词是保留字，不能作为容器 id / 物品 id 裸写出现；真需要时加反引号或引号（`` `at` ``）。

`very_before`、`very_after`、`init` 自 v0.41 起废弃，不再属于触发关键字；写在触发行会报废弃时机词错误（§8.4）。

### 5.4 大小写

关键字大小写不敏感（`ON` = `on`）；**事件名、标签名、物品 id、容器 id 区分大小写**，必须与游戏内一致（中文名不受影响）。

### 5.5 文件语言声明（跨语言分享）

文件开头可单独写 `-- disabled: true`，也可以与 `-- lang:` 分行使用。重新加载脚本后只响应 `test`，同一块同时监听其他事件时也只保留测试触发。脚本仍正常检查语法。列表按钮在切换或刷新时变暗，仍可选中、编辑和测试。

仅首个代码之前的注释算标头。键和值忽略大小写，值必须完整为 `true`。省略该行、写 `false` 或其他值均不会触发禁用。重复时只要有一行有效的 `true` 就禁用。

脚本第一块之前可以写一行语言声明，作用于整个文件：

```
-- 先 zh 再 en。若只使用中文，将下一行改为 -- lang: zh
-- lang: zh, en
```

**解析顺序**（语言无关的部分永远最优先）：

1. 内部身份（id / uid）
2. 声明语言，按书写顺序
3. 到此为止——**不读玩家当前语言**

所以同一份脚本在任何玩家的客户端上解析结果都一致。

| 情况 | 行为 |
|---|---|
| 声明了 `lang` | 只加载这些语言的表；玩家切换语言不影响已加载脚本 |
| 没声明 | 按**当前语言**解析（加载期一次性绑定），`pssh check` 提示"未声明语言" |
| 语言代码非法 | 加载期报错，列出 `AvailableLocales` |
| 重复声明 | 加载期报错 |
| 同一语言内译名反查命中多个目标 | 自带定义先消歧。解析时在同一优先级内保留先定义的目标，加载期警告并列出候选，即使在同一模组内也适用。原始 ID 仍可直接指定 |

语言代码用游戏自己的 locale 代码：`en`、`zh`、`ja`、`de`、`ru`、`es`、`pl`、`fr`、`ptBR`、`ko`、`it`。

> **为什么不做"加载全部语言 + 冲突按优先级"**：一是同一脚本在不同玩家那里可能解析成不同物品（两种语言里重名的不同物品），行为不可复现；二是要把所有语言的表都载入内存，而绝大多数脚本只用一种语言。

## 6. 地址与匹配

### 6.1 地址（容器选择器）（已过期）

> 容器与物品共用路径语法。`from #BACKPACK_TAG with free >= 4` 改为 `from #BACKPACK_TAG[free >= 4]`，详见[路径与过滤](SELECTOR_DESIGN.md#2-路径与过滤)。

地址 = 核心词 + 修饰词。核心词选"哪个容器"，修饰词逐层收窄，最终可以精确到**某一格**。

| 位置 | 写法 | 含义 |
|---|---|---|
| 核心词 | 裸词 | 根名 → 容器内部 id → 容器显示名 |
| 核心词 | `"…"` / `'…'` | 容器显示名（本地化名 / 玩家改名）|
| 核心词 | `` `…` `` | **内部身份**：纯数字 = 实例 uid，否则 = 容器内部 id |
| 核心词 | `*` | 所有容器（省略核心词时等价于 `*`）|
| 修饰词 | `#TAG` / `@TYPE` | **紧贴**核心词，中间不能有空格 |
| 后缀 | `chill` / `0` | 内部**栏**（§6.2）|
| 修饰词 | `with <条件>` | 容器字段条件 |
| 修饰词 | `has [op N] [选择器]` | 容器内含匹配物品（§8.3）|
| 修饰词 | `cell auto` / `keep` / `X Y` | 落位策略或指定格（§7.8）|

```
from front
from fridge chill
from #BACKPACK_TAG with free >= 4
from front has >= 3 contraband
to hidden cell 2 3
to front cell 0 0 rot 90
```

- 修饰词都可省略；**每个地址各带各的**，不作用于逗号分隔的其它地址。
- `with` / `has` / `cell` 顺序不限；`pane` 紧跟在核心词后。
- `cell auto` / `keep` 是**目标地址**才有的落位策略，写在来源地址是加载期错误。
- `cell X Y [rot N] [flip]` 精确到格，来源或目标都能用（来源即只取该格）。

**裸词优先级**：**根名 → 内部 id → 显示名 → 类型 → 标签 → 标志词**。撞名不报错，按此顺序取第一个；要强制指定就写反引号（id）或引号（显示名）。

**`with` 例子**

```
take 5 contraband from #BACKPACK_TAG with free >= 4
put to hidden with locked = false
from back with free >= 2, front   -- with 只约束 back
```

`with` 只属于**紧挨着它的那个地址**：`from a, b with X` 只约束 `b`；要让多个地址都受约束，每个地址各写一次。

**多地址**：逗号分隔，按书写顺序排列。`take` 合并全部；`put` 对每件物品依次尝试，用第一个放得下的容器。

### 6.2 栏（物品内部的储物空间）

游戏里"物品即容器"的层级是：

```
物品 → 标签页(tab) → 栏(panel, 有 role 名) → 格子(slot)
```

#### 空格指定栏（已过期）

> 现行写法用 `::`，如 `fridge::chill`。空格表示路径关系。

语言层把标签页和栏**合并成一个概念：栏**。寻址用栏的名字（`role`）或序号：

- `fridge`：所有栏（`take` 合并，`put` 依次找）
- `fridge chill`：名为 `chill` 的栏
- `fridge 0`：第 0 栏（没有名字的机器用它）

冰箱的两栏在游戏里是 `chill` / `freeze`（本地化键 `mech_fridge_label_chill` / `mech_fridge_label_freeze`）。栏名可以写内部 role（`chill`），也可以写当前语言的本地化名（`冷藏`）。机器根也用空格指定栏，例如 `磁带机 仓库`、`vending_machine inventory`。其他根带栏是加载期错误。机器根取出时不写栏会合并全部有库存的栏，按用户条件和可取出性筛选。放入时不写栏由游戏为每件物品自动选栏。显式指定栏只访问该栏，缺失或无库存的栏直接跳过。

### 6.3 选择器的核心词与修饰词

路径由节点组成。以下只介绍单个节点的核心词和修饰词，完整路径、过滤器和伪类见[统一选择器 §2](SELECTOR_DESIGN.md#2-路径与过滤)。

```
<核心词><修饰词>*  [, <核心词><修饰词>*]*
```

| 位置 | 写法 | 含义 |
|---|---|---|
| 核心词 | 裸词 | 按优先级解析（见下）|
| 核心词 | `"…"` / `'…'` | 显示名（本地化名或玩家改名）|
| 核心词 | `` `…` `` | **内部身份**：纯数字 = 实例 uid，否则 = 内部 id；绕过优先级 |
| 核心词 | `*` | 所有物品（**省略核心词时等价于 `*`**）|
| 修饰词 | `#TAG` | 该物品带此标签（**紧贴核心词**）|
| 修饰词 | `@TYPE` | 该物品属于此类型（同样紧贴）|

两个修饰符号：`#` 标签、`@` 类型。可以任意串联、顺序不限，全部按 **AND** 叠加：

```
*#CONTRABAND_ITEM_TAG@WEAPON      -- 所有 兼 违禁品标签 兼 武器类型
*@食物#CONTRABAND_ITEM_TAG        -- 所有 兼 食物类型 兼 违禁品标签
```

**裸词优先级**（自上而下，命中即停）：

1. 内部身份：uid（纯数字）或内部 id
2. 显示名（本地化名 / 玩家改名）
3. 类型（`FOOD`、`MEDICAL`、`MACHINE`…）
4. 标签（`CONTRABAND_ITEM_TAG`…）
5. 标志词（`contraband` / `违禁品`、`stolen` / `赃物`、`broken` / `损坏`、`owned` / `自有`、`machine` / `机器`）

> **内部名永远是第一优先级**：裸词解析的第一档就是内部身份（id / uid），只要存在同名内部 id，就一定命中它。
> 想明确**排除内部名**，就用不引用内部名的选择器：
>
> | 写法 | 只看 |
> |---|---|
> | `"显示名"` | 显示名（本地化 / 玩家改名）|
> | `` `id` `` | 内部名（id / uid）|
> | `#TAG` / `@TYPE` | 标签 / 类型 |
>
类型读取游戏 `Mechanic` 表中的 `type_*`。按脚本声明的语言顺序绑定，未声明时只用加载时的玩家语言。例：中文 `@麻醉品`、`@烟酒类`，英文 `@"Household Good"`。原始 ID 始终可用。

中文标签支持 `#赃物`、`#违禁品`、`#已报废`、`#已拥有`、`#容器`、`#液体容器` 和已核实的共用类型译名。英文对应 `#stolen`、`#contraband`、`#broken`、`#owned`、`#container`、`#liquid_container`。旧写法 `#损坏`、`#自有` 请改用新译名或原始 ID。

旧版 `.分类` 已移除。请改用 `@类型` 或 `#标签`。保留并集可写 `@医疗品, #医疗品`，紧贴写法 `@医疗品#赃物` 要求两者同时满足。

**uid 怎么写**：`uniqueId` 是 `Int32`，只存在于反引号里——裸数字在 `take` 里是数量，所以 uid 不能裸写。反引号内容**全数字就按 uid 解析**，否则按内部 id：

```
take `2865` from front        -- uid 2865 的那一件
take `kids_backpack` from front
from `2865`                   -- 按 uid 定位容器
```

uid 与内部 id 属于同一档"内部身份"，共用反引号、共用优先级。若某个 MOD 的物品 id 恰好是纯数字，反引号会优先当 uid；要按 id 匹配就用 `where id = "1234"`。

> ⚠ uid 是运行期分配的实例编号，重开游戏或重载存档后**不保证不变**。别把 uid 写进长期规则里，它只适合临时调试；控制台需要提供查看方式（计划 `pssh items`，待实现）。

```
take kids_backpack from front                -- 核心 = 内部 id
take #CONTRABAND_ITEM_TAG from front         -- 省略核心（= *），再加标签修饰
take *#CONTRABAND_ITEM_TAG@WEAPON from back  -- 两个修饰同时成立
take *@食物 from front                       -- * + @类型
take 儿童背包 from front                     -- 显示名
take "儿童背包"#BACKPACK_TAG from front      -- 显示名 + 标签，同时成立
```

逗号分隔多项 = **OR**。

**取反**：可以用 `:not(…)` 排除选择器，也可以在 `where` 中对条件取反：

```
take * from front where not contraband
```

**不支持 `*…*` 这类通配核心词**：需要"名字像什么"的匹配时，一律写进 `where`，用 `like`：

```
take * from front where id like "%backpack%"
```

命中 0 件不是错误；中文名解析不到时也不报错，只记日志（物品可能还没进店）。

### 6.4 虚拟根

根表示玩家在当前场景能访问的区域。家具根每次读取当前安装的家具，进入其内部库存。升级或更换家具后无需修改脚本。

| 场景 | 默认来源 |
|---|---|
| 店内打烊或开门前 | `inv`、`back`、`showcase`、`doc`、`hidden`、`trashbin`、`cassette_player`、`backpack` |
| 营业 | 店内根另加 `front`、`vending_machine`、`vending_fountain` |
| 配给站、拾荒场 | 地面、两个口袋、随行背包及其内部，不含 `inv` |
| 发明家 | 外出来源另加后台、前台、柜台 |
| 主菜单、未识别或尚未加载的场景 | 无可达根，静默跳过 |

- `counter` 按后台、前台顺序展开，只使用当前场景可达的部分。重复库存只计一次。
- **背包聚合（已过期）**。`backpack` 现在只定位装备的背包。查找所有可达背包用 `:root #BACKPACK_TAG`，见[绝对根与装备背包](SELECTOR_DESIGN.md#3-绝对根与装备背包)。
- `faucet` 与 `drain` 只在店内供 `pour` 使用。
- 显式地址、通配符、名称和实例编号均受场景约束。不可达的 `within` 跳过整个作用域。
- 查询与搬运分开。取出前检查所有权、移除锁和物品移除条件，再截断数量。放入前检查目标接收条件与插入锁，指定格也要检查。已锁定或禁止的候选跳过，其他候选继续尝试。

- `默认` **只作为来源**（`from`、动词的来源、`pour` 的源）；写进 `to` 是加载期错误；
- `垃圾桶` / `trashbin` 来源、目标都能用。

```
take * from 默认                  -- 所有当前可达根
put to 垃圾桶                     -- 升级前后都指向正确的那个
```

## 7. 语句

现行动作语法见[统一选择器 §6.2](SELECTOR_DESIGN.md#62-语句)。容器条件写作 `[条件]`，路径末尾可用 `where`。

### 7.1 `take`（部分已过期）

#### 旧版来源、排序与落位（已过期）

> 默认按分支、层级、局部行列和 UID 排序，见[选择名次与搬运顺序](SELECTOR_DESIGN.md#5-选择名次与搬运顺序)。落位现写作 `to hidden:cell(2 3)`。

```
take [数量 [per]] [max|min by <键>] [选择器]
     [from (<地址>[, <地址>]* | memory)] [where <条件>]
     [to (<地址>[, <地址>]* | memory)] [overflow skip|stop]
```

| 子句 | 必填 | 默认 | 说明 |
|---|---|---|---|
| 数量 | 否 | 全部 | 最多取多少个**单位** |
| `per` | 否 | — | 数量对**每个**来源各算一份 |
| `max by` / `min by` | 否 | `uid asc` | 排序键：**Item 作用域的可排序字段**（`Int`/`Long`/`Float`/`String`，如 `value`、`name`）；集合/布尔/对象字段加载期报错 |
| 选择器 | 否 | 全部 | 挑什么（§6.3）|
| `from` | 否 | `within` / `默认` | 来源；可写 `memory`（§7.7）|
| `where` | 否 | — | 物品条件 |
| `to` | 否 | `memory` | 目标；省略即暂存 |
| `overflow` | 否 | `skip` | 放不下时跳过 / 中止本块 |

执行顺序：**筛选 → 按 `max`/`min` 排序 → 取前 N → 逐件处理**。

#### 目标决定行为

- `to` 省略（或显式 `to memory`）：只登记进 `memory`，不发生真实搬运；
- `to <真实地址>`：逐件搬；**放不下的留在原处**，不丢弃；
- `overflow stop`：遇到第一件放不下就中止本块（已处理的保留）。

```
take 5 contraband from front to hidden
take 5 max by value contraband from front to hidden:cell(2 3)
take 3 min by size * from back
take 10 * from back                  -- 只进 memory
take 5 from memory to front          -- 把暂存里的搬到前台
```

> `memory` 与 `暂存` 同义。`from memory` 任何物品引用都能用（§7.7）；`to memory` 只用于 `take`。

> **数量单位**：`take 10` 数的是**单位**。当前游戏没有堆叠，一件 = 1 单位，所以就是 10 件。装了堆叠 Mod 导致 `unitCount > 1` 时语法语义都不变；能否从一堆里拆出 N 个单位取决于那个 Mod 的接口，**拆不了就整件搬并记日志**（见附录 E）。

### 7.2 `put`

```
put [数量 [per]] [max|min by <键>] [选择器] [where <条件>]
    to <地址>[, <地址>]* [overflow skip|stop]
```

`put` 的来源固定为 `memory`。目标路径仍受 `within` 限制，使用 `:root` 可从绝对根重新定位。

- 放不下的物品**留在 memory**，下一个 `put` 可以接着试；
- `overflow stop`：遇到第一件放不下就中止本块。

未指定排序时，`put` 保持暂存入队顺序。显式 `max by` 或 `min by` 可重新排序。

### 7.3 `forget`

```
forget
```

清空 `memory`（丢弃其中物品并记日志）。用于切断"上一批没搬完的剩余"和"下一批"之间的粘连（§7.7）。

### 7.4 `pour`（液体）

#### 旧版物品引用与 `with` 示例（已过期）

> 现行 `pour` 的两端都可使用路径。容器过滤改写为 `#BOTTLE_TAG[liquid = 0]`。

液体没有独立物品，只是「液体容器」物品上的属性。所以 `pour` 的两个操作数都是**物品引用**，不是地址：

```
pour <物品引用> into <物品引用>

物品引用 := [选择器] [from (<地址>[, <地址>]* | memory)] [where <条件>]
```

```
-- 后仓的大瓶水倒进前台的任意空瓶
after sleep do
    pour 瓶装水 from back into #BOTTLE_TAG from front with liquid = 0
end

-- 暂存里的那瓶水倒进空瓶（瓶子留在 memory）
after sleep do
    take 瓶装水 from back
    pour 瓶装水 from memory into #BOTTLE_TAG from front with liquid = 0
end
```

#### 液体转移规则

**为什么用 `into` 而不是 `to`**：`to` 在语言里已经专门引入**地址**（`put to <地址>`、`take … to <地址>`）；`pour` 的操作数是物品，用 `to` 会让人分不清"to 后面是地址还是物品"。`into` 只在 `pour` 里出现，语义就是"倒进……里"。

**没有"倒多少"这个参数**——转移量永远由目标决定：

> 从源往目标倒，**直到目标满或源空**；源没倒完就继续下一个目标。

| 子句 | 必填 | 说明 |
|---|---|---|
| 源物品引用 | 是 | 液体容器物品 |
| `into` | 是 | 分隔符 |
| 目标物品引用 | 是 | 要装液的液体容器物品 |

**转移规则**

- 源必须是液体容器（`LIQUID_CONTAINER_TAG`）或有液体的物品；目标必须是液体容器。
- 转移量 = min(源当前量, 目标剩余容量)。
- 成分**按体积比例整体迁移**，不能只搬某一种成分。
- 目标已有液体时，两边的成分按各自体积叠加。
- `pour` 不进队列，与 `forget` 无关。

**两个特判词**：`faucet`（只能作源）和 `drain`（只能作目标）不是液体容器物品，在操作数位置直接写裸词。

```
pour faucet into #BOTTLE_TAG from front     -- 接生水，灌满
pour 瓶装水 from back into drain             -- 倒掉
```

| 位置 | 词 | 语义 |
|---|---|---|
| 源 | `faucet` | **生水源**：直接灌满目标；水是 grade 1 生水（锈水/阴沟水），纯度取**调用当刻**的游戏值，**不是纯水** |
| 目标 | `drain` | **丢弃**：把源里的液体直接移除（`EmptyContainer`），没有容量概念 |

- 两者都不参与容量/成分读取，走特判；放错位置（`into faucet`、`pour drain into`）是加载期错误。
- 禁止组合：`pour faucet into drain`、源与目标是同一个容器——加载期报错。
- `faucet` 是否可用取决于网络升级 `RUSTWATER_TAP` / `GUTTERFLOW_TAP`；未解锁时该根不可用，`pour` 跳过并记日志。
- 水龙头灌的是**生水**（grade 1）：`RUSTWATER_TAP` 给锈水、`GUTTERFLOW_TAP` 给阴沟水，纯度取当日值（`StoreStation.todayRustwaterPurity` / `todayGutterflowPurity`）。
- **实现方式**：直接调 `WaterHelper.AddWater(目标, 1, -1, true, 纯度, 纯度, true)`。`addAmount = -1` 是游戏自己的"填满剩余容量"分支，所以不用写死上限、也不受版本里 `9999999`/`10000` 这类字面量影响。
- **纯度每次调用时现读**，不要缓存；两个升级都解锁时照抄游戏优先级——先 `RUSTWATER_TAP`，否则 `GUTTERFLOW_TAP`。
- `AddWater` 内部用 `RNG.GetRandomInt` / `RollNearLowerEdge`，所以成分不会逐次可复现，但分布与游戏一致。
- 不要自己写 `CURRENT_PART_*`，否则会绕开游戏的分纯度与随机分布逻辑。
- 别和**售水机**（`vending_fountain` 机器上的 Fill Bottle 按钮）混淆：那套是"每次 100ml × 电源能量、要反复点"，属于机器面板操作，不是本语言的 `faucet`。

### 7.5 物品动作：`activate` / `toggle` / `unload` / `pin` / `use`

这些动词对应右键菜单里**会改变物品状态或位置**的操作。它们直接作用于物品、**不经过 `memory`**、与 `forget` 无关。

#### 旧版物品引用（已过期）

> 现行引用按路径匹配。`* #FRIDGE_TAG` 会查找后代，匹配标签本身用 `*#FRIDGE_TAG`。

```
[选择器] [from <地址>[, <地址>]*] [where <条件>]
```

```
activate fridge from back
toggle * #FRIDGE_TAG from back
unload fridge from back
pin "儿童背包" from inv on
use water_test_strip from inv on water_bottle from back
activate 备用电池 from memory
```

#### 动作与游戏接口

| 动词 | 游戏调用 | 说明 |
|---|---|---|
| `activate` | `GameItem.ActivateSlotItem()` | 激活 |
| `toggle` | `GameItem.ToggleSlotItem()` | 切换开/关（游戏菜单里叫 Toggle，不是 Switch）|
| `unload` | `GameItem.TryUnloadAll(skipPinned: true)` | 倒出内容；**被 pin 的物品不会倒出**，与菜单一致 |
| `pin … on\|off` | `ItemPinHelper.SetPinned(item, bool)` | 固定 / 取消固定 |
| `use A on B` | `GameItem.Target(B)` | 把 A 用在 B 上（试纸、滤芯这类）|

**执行规则**

- 每件先做 `May*` / `Can*` 预检，false → 跳过该件并记日志，不中断块；
- 来源可以写 `from memory`；**默认不离开 memory**，只有动作结束后物品**消失**，才自动出队（不判断是否还在原容器——动词一般不动物品，真动了也不可靠）；
- 命中多件时逐件执行，顺序同 §7.9；
- `use A on B`：对每个 A，在 B 的候选里找第一个 `CanTarget` 为真的；没有就跳过；
- 物品动作与搬运均同步执行（§9.1）。

> `pin` 的状态**必须显式**写 `on` / `off`。不带状态等于"切换"，而切换依赖当前状态——同一份脚本在不同时刻结果不同，违反确定性。

### 7.6 `within` 作用域块（已过期）

> 来源和相对目标都受范围约束。参见[范围声明](SELECTOR_DESIGN.md#4-from-与-within-共用范围声明)。

`from` 在每个语句里都写会很啰嗦。`within` 给一组语句指定**默认来源地址**：

```
within back do
    take 5 contraband
    put to front
end
```

- 块内省略 `from` 的语句，来源就是 `within` 的地址列表（可写多个，每个地址可带 `with`）；
- 嵌套时**内层遮蔽外层**；`end` 之后恢复；
- 只影响**来源**；`take` 的目标默认仍是 `memory`，要直接搬就显式写 `to`；
- 块内仍可用 `from` 覆盖某一条语句的来源。

```
within back, front do
    take 5 #CONTRABAND_ITEM_TAG
    take * from front where value >= 500   -- 这一条显式覆盖
end
```

**默认来源**：既没有 `within`、也没写 `from` 的语句，来源按 `默认` 处理（§6.4）。这是**合法用法**，不报错、不警告——脚本可以写得很短。

### 7.7 `memory`（暂存）

`memory` 是块内的虚拟地址：`take` 不写 `to` 时物品进这里，`put` / `take … from memory` 从这里取。

| 规则 | 说明 |
|---|---|
| 生命周期 | 进入 `do` 时为空；嵌套作用域共享，离开 `end`（正常 / `stop` / 异常）时清空，未移出的件数记一行日志 |
| 写入 | `take … to memory`（省略 `to` 即默认）|
| 读出 | `take … from memory … to <地址>`，或 `put … to <地址>` |
| 放不下 | 留在 `memory` |
| `forget` | 清空 `memory` |
| 去重 | 同一件物品在 `memory` 里只出现一次 |
| 写法 | `memory` / `暂存` 同义；`from memory` 任何物品引用都能用，`to memory` 只用于 `take` |
| 其他语句 | 动词、`pour` 可从 `memory` 取物品，**默认不出队**；只有动作后物品消失才自动出队 |

**这是必须理解的一个坑**（照抄 SFM）：

```
after open_store do
    take contraband from front            -- 进 memory
    put to hidden                          -- 假设暗格只能装下 3 件，剩下的违禁品仍在 memory

    take * from front                       -- 这些新东西排到违禁品后面
    put to back                             -- 于是剩下的违禁品也会被搬进后仓
end
```

要断开就在两条 `take` 之间写 `forget`。块结束时 `memory` 会自动清空，所以**跨触发不会泄漏**，坑只在块内。

### 7.8 `cell`：地址里的落位（已过期）

> 改用 `:cell(2 3 rot 90)`，见[条件与落位](SELECTOR_DESIGN.md#条件与落位)。

落位不是语句子句，而是**地址修饰词**（§6.1）：

| 写法 | 含义 |
|---|---|
| `cell auto` | 游戏原生寻位（**默认**）|
| `cell keep` | 放回原位（同容器内挪动用）|
| `cell X Y` | 网格容器里的第 X 列、第 Y 行（0 起）|
| `cell X Y rot N` | 顺时针旋转 N 度（0 / 90 / 180 / 270）|
| `cell X Y rot N flip` | 再水平翻转 |

`put to #BACKPACK_TAG cell 3 0` 意思是"挑到的那个背包的 (3,0) 格"；目标命中多个时不是错误。`cell auto` / `keep` 只对目标地址有意义。

**为什么没有 `index`**：游戏里的容器只有两类——网格（`GameGridInventory` / `GameGridScrollableInventory`）和单格（`GameSlotInventory`，内部只有一个 `currentItem`），**没有列表式多格容器**。单格容器统一写 `cell 0 0`。

`rot` / `flip` 对应 `GridShape.orientation`（0–3 个 90° 步进）与 `GridShape.flipped`。

### 7.9 确定性

- 物品按[选择名次与搬运顺序](SELECTOR_DESIGN.md#5-选择名次与搬运顺序)处理。规则按文件名和块出现顺序执行。
- 同一事件上挂多个块时，按上述顺序依次执行。
- 块的执行不会递归触发其它块。

## 8. 条件与事件

### 8.1 世界条件（World 作用域）

| 字段 | 语义 | 类型 |
|---|---|---|
| `day >= 10` | 游戏天数 | 整数 |
| `cash < 5000` | 现金 | 整数 |
| `open` | 店铺是否营业 | 布尔 |

`when` 里的世界条件同样走 provider（`World` 作用域），每个触发求值一次。`when` **只接受标准 `cond`**（字段比较 + 逻辑运算），不支持 `has`、也不接受地址——想"有货才搬"直接写 `take`，命中 0 件是正常空跑。

### 8.2 字段与比较符（当前实现）

所有字段都由 **provider** 提供（内置 + 扩展），解析器只认"字段 + 比较符 + 值"，不再内置任何特例。

**Item 作用域**（物品及容器物品）

| 字段 | 语义 | 类型 |
|---|---|---|
| `id` | 内部标识符 | 字符串 |
| `name` | 显示名（玩家改名优先，其次本地化名）| 字符串 |
| `uid` | 实例唯一 id | 整数 |
| `value` / `base_value` | 当前估值 / 基础价值 | 整数 |
| `size` | 占格数 | 整数 |
| `depth` | 从搜索根算起的嵌套深度 | 整数 |
| `category` | 分类（本地化名 → 类型）| 字符串 |
| `tag` | 启用的标签键及其值 | 成员和属性见 §8.2.1 |
| `type` | 类型集合 | 集合 |
| `feature` | 可见特性类别及当前状态 | 成员和属性见 §8.2.1 |
| `stolen` / `contraband` / `owned` / `is_container` / `is_machine` / `broken` / `powered` | 布尔属性 | 布尔 |
| `contraband_level` | 违禁等级 0–4 | 整数 |

**Container 作用域**（容器条件）

| 字段 | 语义 | 类型 |
|---|---|---|
| `free` | 剩余空格 | 整数 |
| `locked` | 是否可放入 | 布尔 |
| `kind` | `grid` / `slot` | 字符串 |
| `depth` | 嵌套深度 | 整数 |

> 容器条件中的旧 `with` 写法已过期。字段查找顺序见[名称绑定与字段读取](SELECTOR_DESIGN.md#72-名称绑定与字段读取)。

**Liquid 作用域**

| 字段 | 语义 | 类型 |
|---|---|---|
| `liquid` | 当前液体总量 | 容量 |
| `capacity` | 容器容量 | 容量 |
| 成分名 | 该成分的体积或纯度 | 容量 / 百分比 |

成分名支持内部名（`WATER`、`HEAVY_METAL`）与中文本地化名（`水`、`重金属`）。

**成员判断**：`tag has STOLEN_TAG`、`type has any (FOOD, MEDICAL)`、`feature has 破旧`。旧的集合包含写法已移除，迁移方式见 §8.2.1。

**字段名冲突**：同名字段被多个 provider 声明时，裸名按注册顺序取第一个（加载期记一条警告）；要指定来源就写 `来源ID:字段`，例如 `mymod:mana`。**带前缀的名字永远优先**（§11.1）。

布尔字段可以省略 `= true`：`where contraband` 等价于 `where contraband = true`，取反写 `where not contraband`。

未注册的字段名 → **加载期报错并列出该作用域的候选**。

`event.xxx` 是事件字段，不来自 provider，也不按 provider 字段做注册校验；其可用范围、缺失行为见 §8.5。

#### 比较符

| 写法 | 语义 | 例 |
|---|---|---|
| `=` `!=` | 值相等或不相等 | `value = 200`、`feature = 正品` |
| `>` `>=` `<` `<=` | 只能用于数值（集合与布尔会加载期报错）| `value >= 200` |
| `like "…"` | SQL LIKE：`%` 任意串、`_` 单字符；字面量用 `\%` `\_` 转义 | `name like "%背包"` |
| `regexp "…"` | .NET 正则，整串匹配；实现必须带超时（附录 E）| `id regexp "^kids_.*$"` |
| `in (…)` | 值匹配任一候选 | `feature in (正品, 纯水)` |

#### 8.2.1 TYPE、TAG 与 Feature

以下示例均为 `where` 后的条件，同样可用于物品路径的方括号过滤。

| 字段 | 逻辑模型 | `has` 检查什么 | 如何取值 |
|---|---|---|---|
| `type` | 去重的类型名集合 | 是否具有该类型 | 无附加值 |
| `tag` | 键 → `TagState` | 该键存在且 `valueEnabled` 为真 | `tag.X` 或 `tag.X.valueInt` |
| `feature` | 按类别查询的可见特性列表 | 是否有该可见类别 | `feature`、`feature.X` 或 `feature.X.modValue` |

**成员判断**。以下五种写法适用于三者。原生添加 TYPE 时也会启用同名 TAG，但单独启用 TAG 不会添加 TYPE，二者分别查询。

| 写法 | 匹配条件 |
|---|---|
| `tag has A` | 包含 A |
| `tag not has A` | 不包含 A |
| `tag has any (A, B)` | 至少包含 A、B 中的一个 |
| `tag has all (A, B)` | 同时包含 A 和 B |
| `tag has none (A, B)` | A 和 B 都不包含 |

`type = FOOD` 改写为 `type has FOOD`，`tag != A` 改写为 `tag not has A`，`type in (A, B)` 改写为 `type has any (A, B)`。标量的 `in` 语义不变。`feature = 正品` 比较可见状态。容器内容查询仍用路径伪类 `:has(…)`。

**TAG 的有效值**。同一个 TAG 可以同时保存多种值。例如游戏会给低等级违禁品的 `CONTRABAND_LEVEL` 同时写入整数 `1` 和字符串 `CONTRABAND_LEVEL_LOW`。以下两种简写都能匹配：

```ini
tag.CONTRABAND_LEVEL = 1
tag.CONTRABAND_LEVEL = CONTRABAND_LEVEL_LOW
```

1. 若 TAG 不存在或未启用，简写比较一律为假，包括 `!=`。检查未启用或缺失用 `tag not has X`。
2. 只看六个数据字段。`valueInt`、`valueLong`、`valueFloat`、`valueDouble` 的默认值为零，`valueBool` 为 `false`，`valueString` 的 `null` 和空串统一按 `""` 处理。`identifier`、`identifierName`、`valueEnabled` 不参与。
3. **先跨全部六个字段排除默认值，再按比较类型筛选。** 只要有一个非默认值，就只保留所有非默认值。若全部为默认值，则保留全部默认值。四种数值可跨类型比较，字符串、布尔值和数值互不转换。
4. 显式路径直接读取指定字段，不排除默认值。例如 `tag.X.valueInt = 0`、`tag.X.valueBool = false`。可用 `tag.X.valueEnabled = false` 检查存在但停用的记录。缺失记录不补默认值。

| 启用的 TAG 内容（未列字段均为默认值） | 简写可匹配 | 简写不匹配 |
|---|---|---|
| 全部默认 | `0`、`false`、`""` | `true` |
| `valueString = "EMPTY"` | `"EMPTY"` | `0`、`false` |
| `valueInt = 5`，`valueBool = true` | `5`、`true` | `0`、`1`、`"5"`、`""` |

**比较运算符**。对有值的多值查询，按下表判断。显式单值路径按通常的标量比较处理。

| 运算符 | 语义 |
|---|---|
| `= x` | 至少一个类型兼容的值等于 x |
| `!= x` | 对整个等值匹配取反，不能因其中一个值不等就判真 |
| `>`、`>=`、`<`、`<=` | 至少一个有效数值满足比较。禁止对集合本身比大小 |
| `in (x, y)` | 至少一个有效值与任一候选值相等 |
| `like`、`regexp` | 任一有效字符串按 §8.2 的模式规则匹配 |

例如 TAG 同时有 `1` 和 `"LOW"` 时，`tag.X != 1` 为假。只有字符串 `"EMPTY"` 时，`tag.X < 1` 为假，不使用其他字段的默认零值。

**Feature 与 Condition**。原生 `itemFeatures` 是列表，不假设类别唯一。按 `category` 查询，不能拿 `ItemFeature.identifier` 代替类别。例如破旧的类别为 `CATEGORY_SHABBY`，特性标识为 `shabby`。Condition 作为当前状态访问，不另设顶层 `condition`。

| 写法 | 含义 |
|---|---|
| `feature has CATEGORY_SHABBY` | 检查可见类别 |
| `feature.免疫宁真伪 = 正品` | 指定类别，匹配当前可见状态 |
| `feature.CATEGORY_GENUINE_INJECTOR = genuineInjector` | 上例的内部名写法 |
| `feature.水质纯度 = 纯水` | 按水质类别匹配，金属锭纯度属于另一类别 |
| `feature = 纯水` | 省略类别，在候选特性中任一可见状态匹配即成立 |
| `feature.CATEGORY_SHABBY.modValue = -75` | 读取当前可见 Condition 的指定属性 |

- **可见性优先**。筛选和插入菜单遵循游戏的显示规则，排除禁用和当前隐藏的内容，例如空液体容器上的水质。使用 Condition 时按 `GetCurrentItemCondition()` 取值，未揭露时取伪装状态，揭露后取真实状态。标签打印机修改伪装状态并重置揭露标记。不得通过内部名、属性或菜单绕过可见性检查。
- **省略类别**。普通标签打印机遍历所有可编辑特性，没有唯一默认项。以可见且满足 `IsEditableLabelFeature()` 的特性为候选，不按列表顺序取第一项。显式指定类别时不要求打印机可编辑。例如破旧不在打印机可编辑列表中，使用 `feature.破旧 = 破旧` 或 `feature.破旧.modValue = -75`。
- **本地化**。`feature` 和第三段属性名固定不翻译。类别和状态值均支持内部名与玩家看到的名称，可以混写。按 §5.5 的标头语言规则解析，含空格或特殊字符时加引号。类别使用完整显示名，如“免疫宁真伪”和“香烟真伪”。状态名不带 `[标签]` 和价格后缀。部分原生状态标识本身已本地化（如纯水），不能假设它们跨语言稳定。
- **属性**。支持的字段为 `identifier`、`display`、`modValue`、`modValueDisplay`、`customValue`、`compareValue`。原始 `modValue` 未必等于屏幕上的百分比，例如过期注射器的 `modValue` 为 0，`modValueDisplay` 为 -50。当前不提供合成的 `modifier` 字段。
- **没有 Condition 时**，可用 `GetBaseCurrentDisplay()` 取得当前显示文本，不虚构 Condition 属性。该类文本仅在脚本语言包含玩家当前语言时参与匹配。

### 8.3 `has`：地址修饰词（已过期）

> 以下为旧地址语法。现行容器查询用 `#BACKPACK_TAG:has(绷带 >= 3)`，字段成员判断见 §8.2.1。

`has` 既不是字段，也不是 `with` 里的谓词，而是**地址的修饰词**：把地址筛成"内含匹配物品"的那些容器。

```
from front has contraband
from #BACKPACK_TAG has >= 3 违禁品
```

- 语法 `has [op N] [选择器]`；省略比较符等价于 `>= 1`。
- 只出现在**地址**里；`where` / `with` 只接受比较表达式，`when` 也不接受 `has`（§8.1）。

### 8.4 事件与时机词

脚本层公开的是五个**语义事件**，不是 `ModHook` 的 Early / Late 镜像。英文名是代码中的标准名；中文名是随附共享别名配置中的示例别名，加载后与英文名等价。每个公开事件都只接受 `before` 和 `after`，用于选取该语义区间的前后两个边界。

| 英文名 | 中文名 | `before` | `after` |
|---|---|---|---|
| `open_store` | `开店` | `OnShutterOpenedEarly`：开店流程开始，实测已是 OPEN，在晨间铺货、生成等流程之前 | `OnShutterOpenedLate`：开店晨间流程完成，OPEN |
| `close_store` | `关店` | `OnShutterClosedEarly`：关店流程开始，仍 OPEN，在移除未拥有物品及关店收尾之前 | `OnShutterClosedLate`：关店流程完成，CLOSED |
| `travel` | `出发` | `OnAfterhourArriveEarly`：仍在打烊店内，尚未执行 `OnGoingOutside` 和随行背包转移 | `OnAfterhourArriveLate`：完成这次出发，已到目的地，目的地根可用 |
| `return` | `返回` | `OnAfterhourLeaveEarly`：仍在目的地，尚未关闭地点、离场或返店转移 | `OnAfterhourLeaveLate`：已回店，并且随行背包已收回 |
| `sleep` | `睡觉` | `OnGoingSleepEarly`：日终统计后、夜间服务和隔夜物品结算之前 | `OnWakingUpLate`：完成起床及晨间报告后，MORNING、店内已打烊 |

`open_store` / `close_store` 使用游戏里的 Store / 店铺动作用语，`travel` / `return` 直接对应快速交通界面的 Travel·出发 / Return·返回按钮，`sleep` 对应 Go To Sleep·睡觉。中文名可直接裸写，例如 `after 睡觉`、`before 出发`。

**必须知道的边界**

- `before open_store` 对应的 `OnShutterOpenedEarly` 调用时，游戏已经把店铺置为 OPEN；它不是“仍处于 CLOSED 的开门前”。规则若要求 `open = false`，不能用这个时机。
- 正常从地图打开并选择目的地时，打开地图阶段已经执行 `OnLeaveStore → ClearFrontInv`。之后进入旅行回调才触发 `before travel`；该时机只保证在真正离店和随行背包转移之前，不能保证前台物品仍在。
- `sleep` 是把原 `going_sleep` 与 `waking_up` 两段收成一个横跨整夜的事件：`before` 取睡前钩子，`after` 取睡醒后的钩子。两端各自独立触发，不记录 `before` 是否执行过、也不保证成对出现。

**三种合法形态**

| 写法 | 允许的事件 | 语义 |
|---|---|---|
| `before <事件>` / `after <事件>` | 5 个公开事件（中英文名皆可）以及 `test` | 取该事件的第一个 / 第二个边界 |
| `on <原生钩子>` | 仅附录 A 的 10 个白名单原生钩子 | 精确绑定那一个原生回调，只触发一次 |
| `on test` | `test` | 调试触发一次 |

`on` **不再**接受公开事件名：`on open_store`、`on sleep` 等应报错并提示改用 `before` / `after`；`before` / `after` 也不能直接跟原生钩子名。需要绕过语义事件精确定位单个原生阶段时，才写 `on` 加白名单原生钩子名（例如 `on shutter_opened_early`、`on waking_up_late`）。白名单、旧名迁移及已移除事件见附录 A。

`very_before`、`very_after`、`init` 自 v0.41 起废弃，任何事件都不再接受；`very_before` / `very_after` 原本只服务于已删除的顾客生成管线，`init` 原本只服务于已删除的 `game_loaded`。

**测试事件 `test` / `测试`**：这是本 MOD 自己派发的事件，不是游戏钩子。点一次脚本管理器的“测试”按钮触发一次；`before test`、`after test`、`on test`（以及中文 `测试`）三种写法完全等价，**无论写哪个都只触发一次**，没有真实前后阶段，也没有事件字段。它不接受已废弃的三个时机词。

```
after test do
    take 5 contraband from front
end
```

### 8.5 事件字段

只有旅行相关的四个白名单原生钩子带字符串参数 `locationId`。v0.41 对外统一暴露为只读字段 **`event.location`**，值是游戏内部地点 ID（如 `dr_jackson`、`commissary`、`dumping_ground`），不是本地化显示名：

| 公开事件 | `before` 时的 `event.location` | `after` 时的 `event.location` |
|---|---|---|
| `travel` | 本次要前往的目的地 ID | 已到达的目的地 ID |
| `return` | 正要离开的外出地点 ID | 刚刚返回所离开的外出地点 ID |

直接用 `on afterhour_arrive_early/late` 或 `on afterhour_leave_early/late` 时也有同一字段。其余公开事件、其他白名单原生钩子及 `test` 都没有事件字段。

```
after travel when event.location = "dr_jackson" do
    ...
end

after return when event.location = "dr_jackson" do
    ...
end
```

- 字段名与事件对应关系见附录 A 的“事件字段”列。
- 事件派发把当次原生参数随事件一起传入；字段值取触发当刻的快照，不延后读取可变全局状态（v0.40 及之前丢弃参数的问题已修复，背景见 [OUTDOOR_EVENT_PROBE.md](OUTDOOR_EVENT_PROBE.md)）。
- 未提供或不支持的字段不命中条件（不会按空字符串或默认值误放行），不抛异常、不拦截加载；详见决策 A。
- 这不是用户变量：不可赋值、不可跨块传递。

## 9. 执行语义与错误

### 9.1 同步执行

- 游戏主线程收到原生事件后按 §7.9 的顺序同步执行匹配块。每块执行完毕或按停止、异常规则退出后清理暂存，全部处理结束才返回游戏。
- 单条语句一次确定候选和次序，逐件复核。不设每帧动作配额，不把剩余操作延至下一帧，也不阻塞等待协程。
- `before sleep` 在日终估值统计之后、夜间供电与设备扫描之前触发。同步完成的库存调整可供后续设备处理读取。详见[原生事件探测](EVENT_FRAME_PROBE.md)。
- 大批量操作可能延长当前帧，性能验收应记录完整回调耗时。

### 9.2 并发冲突

同一帧里别的 MOD 也可能在搬东西，因此每一件搬运前都要**重新校验**：

| 校验项 | 失败时 |
|---|---|
| 物品仍存活 | 跳过该件 |
| 仍在预期的来源容器里 | 跳过该件 |
| `MayRemove` 为真 | 跳过该件 |
| 目标仍有空间 | 按 `overflow` 处理 |

- **不预占、不加锁**：游戏未必提供跨 MOD 的锁，所以采用"校验 → 立即搬"的最小窗口，剩余竞争交给游戏原生接口裁决，并在日志里记一行。
- **本 MOD 内部**：多个块同时触发时先到先得；后执行的块在重新校验时发现物品已不在，直接跳过，不报错。
- 每件跳过的原因会计入本次执行的统计，`pssh trace` 可查。

### 9.3 报错交互（不把游戏搞崩）

| 情况 | 行为 |
|---|---|
| `take` 命中 0 个物品 | 正常结束（不算错误），日志记 1 行 |
| 地址解析不到容器 | 该语句跳过，日志报"目标不存在" |
| 目标放不下 | 按 `overflow` 处理（默认 `skip`，物品留在队列）|
| 语法错误 | 该块不加载，其余块照常；报文件 + 行 + 列 |
| 未知或已移除的事件名、废弃时机词、事件与时机词不匹配（如 `on open_store`、`before afterhour_arrive_late`）| 加载期报错并给迁移提示（防止拼写错误静默失效）|
| 根容器写了栏后缀 | 加载期报错 |
| 块执行中抛异常 | 捕获、记录、不影响其它块 |

- **加载期错误**：收集成列表，`pssh check` 可逐条看；屏幕角落只显示一条非阻断提示（"脚本有 N 处错误"），不弹模态框、不暂停游戏。
- **运行期异常**：所有回调包在 `try/catch` 里；同一个块连续抛异常就**自动禁用该块**并记日志，避免每帧刷屏。
- 任何情况下都不把异常抛给 Unity 的未捕获异常处理器。

## 10. 决策台账

### 10.1 已定

| # | 问题 | 结论 |
|---|---|---|
| A | 事件字段 | 允许 `event.location`，仅 `travel` / `return` 的四个原生钩子提供；无事件上下文、未提供或不支持的字段不命中条件，不抛异常、不拦截加载 |
| B | `value` 口径 | 当前估值；基础价值另写 `base_value` |
| C | `log` 动作 | 不做；调试走 `pssh trace` |
| D | 扩展名与目录 | `.pssh`；脚本目录放在**本 MOD 自己的目录**下，不与其它 MOD 共用；`providers/` 子目录放扩展配置 `*.json` |
| E | 事件模型与时机词 | 公开 5 个语义事件，全部只接受 `before` / `after`；英文标准名在代码中，中文等别名由共享本地化别名配置提供；`on` 仅接 10 个白名单原生钩子与 `test`；`test` 接受 `before` / `after` / `on` 且都只触发一次；废弃 `init`、`very_before`、`very_after` |
| F | 多值 | 支持 `in (…)`，圆括号包住、逗号分隔 |
| G | 中文 | 不做中文关键字；中文只用于事件/根/栏/物品/类型/标签等**名称** |

### 10.2 决策 H–N（M 已过期）

| # | 问题 | 结论 |
|---|---|---|
| H | 裸词优先级 | 内部 id → 显示名 → 类型 → 标签 → 标志词 |
| I | 选择器修饰符 | 核心词（裸词 / 引号 / 反引号 / `*`）+ 修饰词（`#` 标签、`@` 类型），**紧贴核心词**，串联为 AND；取反走 `where` |
| J | 名字别名 | 事件名与根名共用 `config/aliases/*.properties`；`event.*` / `root.*` 均按 locale 叠加，代码不内置中文别名；附录 F 是随附中文配置的对照示例 |
| K | 执行时序 | 事件回调内同步完成，逐件复核 |
| L | 正则超时 | 200ms，可配置 |
| M | 容器筛选与 `where` 歧义（已过期） | 旧方案见 §10.3，现行规则见[路径与过滤](SELECTOR_DESIGN.md#2-路径与过滤) |
| N | 液体搬运 | 新增 `pour`，不设数量、按目标剩余空间转移（§10.4）|

### 10.3 M：容器筛选与 `where` 歧义（已过期）

问题有两层：① 容器本身就是物品，理应能用同样的谓词筛选，`has` 不够；② `where` 到底修饰物品还是地址，读起来有歧义。

**方案 A（已采用）：地址 = 容器选择器，容器条件内化进地址，`where` 跟在 `from` 之后**

```
take 5 contraband from #BACKPACK_TAG with free >= 4 where value >= 200
put  3 contraband where value >= 200 to hidden with locked = false
```

- 地址与选择器共用「核心词 + 修饰词」语法，容器因此自动获得 `#标签` / `@类型` / 显示名 / `*` 全部能力；
- 容器条件全部**内化进地址**：`with` / `has` / `cell`（§6.1）；
- `where` 只修饰物品，位置在 `from` 之后、`to` 之前，与 SQL 同序；
- 歧义靠"容器条件属于地址"根治，不再需要把 `where` 前移；
- 代价：地址不再支持 `*backpack*` 通配，改用 `#BACKPACK_TAG` 或 `with name like "%背包%"`。

**方案 B（被否）：只加 `with`**

```
take 5 contraband from *backpack* with free >= 4 where value >= 200
```

改动最小，但 `where` 仍紧跟在容器条件后面，歧义没根治；地址和物品两套匹配逻辑也不一致。

**方案 C（被否）：物品条件改名 `having`**

```
take 5 contraband having value >= 200 from front where free >= 4
```

普通用户读顺了，但 SQL 用户会把 `HAVING` 误当聚合后过滤，且 `having` 不常用。

### 10.4 液体（N）

**已核实的游戏事实**

| 事实 | 证据 |
|---|---|
| 液体没有独立实体 | 只作为「液体容器」物品的属性存在 |
| 容器标记 | 标签 `LIQUID_CONTAINER_TAG` |
| 容量 | 标签 `LIQUID_CONTAINER_CAPACITY`；实测瓶装水（大）= 2,000,000 |
| 成分 | 每个成分一个 `CURRENT_PART_<液体ID>` 的 int 标签，按成分分别记体积 |
| 主类型 | `itemTypes` 含 `WATER`；类型同时也是标签（`SetGameItemType` 会 `EnableTag`）|
| 转移 API | `LiquidContainerHelper.TransferLiquid(target, source)`、`CanRemoveVolume`、`RemoveVolume`、`AddLiquid` |

实测的瓶装水（大）是**混合物**：水 1,998,992 + 化学污染 315 + 重金属 105 + 微生物 122 + 矿物 155 + 有机废物 208 + 物理污染 103 = 2,000,000（正好等于容量）。所以"成分"是向量，不是单个 id。

**已定**

| 项 | 结论 |
|---|---|
| 动词 | 新增 `pour`，不复用 `take`/`put`（液体转移不进队列）|
| 数量 | **不设数量参数**：转移量 = 目标的剩余空间，倒到目标满或源空 |
| 成分 | 全部成分都可筛选，成分名支持内部名与中文本地化名（`WATER` / `水`）|
| 筛选格式 | 容量（`1.2L` / `120ml` / `5ul`，大小写不敏感）或纯度（`10%` / `99.9%`）|
| 成分迁移 | 按体积比例整体迁移，不能单独搬某一成分 |
| 单位换算 | `L` = 10⁶、`ml` = 10³、`ul` = 1 游戏单位（由 2L = 2,000,000 反推）|
| 倒掉 | 必须显式写 `pour … into drain`（下水道），走丢弃特判 |
| 灌装 | `pour faucet into …`（水龙头）走特判：一次灌满目标，水是 grade 1 生水（锈水/阴沟水，按当日纯度）；由 `RUSTWATER_TAP` / `GUTTERFLOW_TAP` 解锁 |

**实现注意**

- `TransferLiquid` 与实测容器用的是两代标签（旧 `LIQUID_CONTAINER_CURRENT/MAX` vs 新 `CAPACITY` + `CURRENT_PART_*`），**必须实测后再决定是直接调用还是自行按成分拆分**。
- 下水道（`drain`）是否被识别为可倾倒的液体目标，同样需要实测。

## 11. 编译产物与字段来源

### 旧版编译模型（已过期）

> 下方 `Addr`、`With` 等只记录旧设计。现行结构见[实现分层与数据流](SELECTOR_DESIGN.md#10-实现分层与数据流)。

```csharp
Block {
  string      SourcePath;     // 文件名
  int         Line;           // 行号，作为 ID
  EventMask   Events;         // 绑定到的具体钩子（时机已展开）
  Predicate   Guard;          // when，可为 null
  Statement[] Statements;
}

Statement := Take | Put | Forget | Pour | Within
           | Activate | Toggle | Unload | Pin | UseOn

// 地址自带容器条件（with）
Addr {
  string      Core;           // 根名 / 内部 id / 显示名 / *
  Modifier[]  Mods;           // #tag / @type
  Pane        Pane;           // 栏名或序号
  bool        Memory;         // true = memory（暂存），其它字段为空
  Predicate   With;           // with 条件
  HasSpec     Has;            // 可选：has [op N] [selector]
  CellSpec    Cell;           // 可选：auto | keep | X Y [rot N] [flip]
}

Take {
  Addr[]   From;              // 空 = within 作用域，再退到 默认；可为 memory
  Selector What;              // 选择器（§6.3）
  Predicate Where;            // 物品条件
  int?     Count;             // null = 全部
  bool     Per;
  SortSpec Sort;              // max|min by key；默认 uid asc
  Addr[]   To;                // null = memory
  Overflow Overflow;          // skip | stop
}

Put {
  Addr[]    To;
  Selector  What;
  Predicate Where;            // memory 过滤
  int?      Count;
  bool      Per;
  SortSpec  Sort;
  Overflow  Overflow;         // skip | stop
}

Pour {
  ItemRef   From;             // 或 Faucet 特判
  ItemRef   To;               // 或 Drain 特判
}

Within {
  Addr[]      Scope;          // 默认来源
  Statement[] Body;
}

// 物品动作共用 itemRef = 选择器 + where + from
Activate { ItemRef Target; }
Toggle   { ItemRef Target; }
Unload   { ItemRef Target; }
Pin      { ItemRef Target; bool State; }   // 必须显式 on/off
UseOn    { ItemRef Source; ItemRef Target; }
```

谓词编译成 `Func<Ctx, bool>` 委托，避免每次触发重复解析字符串。

### 11.1 字段来源

谓词里的字段（`value` / `size` / `liquid` / 第三方字段）由**字段 provider** 提供：内置字段随本 MOD 注册，第三方可用 JSON 或代码 API 扩展。
完整模型、JSON schema、注册 API 与能力限制见独立文档 **《扩展配置与字段 provider》**（`docs/PROVIDER_SPEC.md`）。

脚本侧只需要知道两条：

- 字段名必须至少被一个 provider 声明，否则**加载期报错并列出候选**；
- 同一 `scope` 下字段重名：模组内禁止；跨模组用 `modid:字段` 消歧（§8.2）。

## 12. 附录

### A. 可用事件（5 个公开语义事件 / 10 个原生钩子 + 1 个自派发事件）

**公开事件：只接受 `before` / `after`；英文名是标准名，中文名示例来自共享别名配置**

| 英文名 | 中文名 | `before` → ModHook | `after` → ModHook | 事件字段 |
|---|---|---|---|---|
| `open_store` | `开店` | OnShutterOpenedEarly | OnShutterOpenedLate | — |
| `close_store` | `关店` | OnShutterClosedEarly | OnShutterClosedLate | — |
| `travel` | `出发` | OnAfterhourArriveEarly | OnAfterhourArriveLate | `event.location` |
| `return` | `返回` | OnAfterhourLeaveEarly | OnAfterhourLeaveLate | `event.location` |
| `sleep` | `睡觉` | OnGoingSleepEarly | OnWakingUpLate | — |

**只允许写在 `on` 后面的原生钩子白名单**

| 脚本中的原生钩子名 | ModHook 字段 | 对应公开事件／边界 | 事件字段 |
|---|---|---|---|
| `shutter_opened_early` | OnShutterOpenedEarly | `before open_store` | — |
| `shutter_opened_late` | OnShutterOpenedLate | `after open_store` | — |
| `shutter_closed_early` | OnShutterClosedEarly | `before close_store` | — |
| `shutter_closed_late` | OnShutterClosedLate | `after close_store` | — |
| `afterhour_arrive_early` | OnAfterhourArriveEarly | `before travel` | `event.location` |
| `afterhour_arrive_late` | OnAfterhourArriveLate | `after travel` | `event.location` |
| `afterhour_leave_early` | OnAfterhourLeaveEarly | `before return` | `event.location` |
| `afterhour_leave_late` | OnAfterhourLeaveLate | `after return` | `event.location` |
| `going_sleep_early` | OnGoingSleepEarly | `before sleep` | — |
| `waking_up_late` | OnWakingUpLate | `after sleep` | — |

`on` 加其中任意一个名称都只绑定该原生回调一次，不接受基名或通配。除这 10 个钩子以及下面的 `test` 外，其余 ModHook 钩子不向脚本绑定、不可写，写了在加载期报错；不再另设“排除清单”。MOD 内部为脚本存储等生命周期另行订阅的钩子不属于脚本事件。事件字段只按 §8.5 提供，原生参数中的对象、列表不再进入脚本。

**调试事件**

| 英文名 | 中文名 | 可用时机 | 说明 |
|---|---|---|---|
| `test` | `测试` | `before` / `after` / `on` | MOD 自派发，不是 ModHook；三种写法完全等价，每次只执行一次；无事件字段。 |

**v0.40 → v0.41 迁移**

| v0.40 事件 | v0.41 去向 |
|---|---|
| `shutter_opened` | `open_store`：`before` = Early，`after` = Late |
| `shutter_closed` | `close_store`：`before` = Early，`after` = Late |
| `afterhour_arrive` | `travel`：`before` = Early（仍在店内），`after` = Late（已到目的地） |
| `afterhour_leave` | `return`：`before` = Early（仍在目的地），`after` = Late（已回店并收回背包） |
| `going_sleep` | 并入 `sleep`：仅 Early 作为 `before sleep`；Late 不再公开 |
| `waking_up` | 并入 `sleep`：仅 Late 作为 `after sleep`；Early 不再公开 |
| `game_loaded` | **删除**，无替代；冷读档时脚本尚未加载，不会执行 |
| `new_game_started` | **删除**，无替代；不纳入公开契约 |
| `leaving_store`、`returning_store` | **删除**；是界面进出钩子，不是旅行边界。改用 `travel` / `return` |
| `nightly_services` | **删除**；是过夜结算的中间步骤，由 `before sleep` 与 `after sleep` 覆盖两端 |
| `customer_generate` | **删除**；是顾客生成选择管线的五个内部阶段，不是仓储时机 |
| `inventor_place_item` | **删除**；参数是全部自有物品快照，不是本次新增物品；实测普通发明家到访时补货先于 `after travel` 完成 |
| `afterhour_event_started`、`afterhour_event_ended` | **删除**；日程活动起止与玩家出发／返回无关，不在本次仓储事件范围 |
| `test` | 保留；新增等价的 `before test` / `after test`，废弃其余时机词 |

所有旧的公开基名不再作为公开事件；只有本附录白名单中的十个脚本原生钩子名可用于 `on`。`on shutter_opened`、`on afterhour_arrive`、`before shutter_opened_early`、`init …`、`very_before …`、`very_after …` 均应报加载期错误并给出迁移提示。

### B. 根容器

根名表见附录 F。装备背包和根定位见[统一选择器 §3](SELECTOR_DESIGN.md#3-绝对根与装备背包)。机器栏用 `::` 指定，旧式空格寻址已过期。

### C. 常用标签（已核实存在）

`STOLEN_TAG`、`STOLEN_VALUE_INT`、`CONTRABAND_ITEM_TAG`、`CONTRABAND_LEVEL`、
`IS_OWNED_TAG`、`CONTAINER_TAG`、`MACHINE`、`BROKEN_MACHINE_TAG`、`LOCKED_WORKING_TAG`、
`FRIDGE_TAG`、`BACKPACK_TAG`、`IMPORTANT_TAG`、`CHILLED_KEPT_COLD_TAG`、`FROZEN_KEPT_FROZEN_TAG`

### D. 术语

| 术语 | 含义 |
|---|---|
| 块 | 一个触发 + 一串语句 |
| 根 | 18 个固定的顶层容器 |
| 容器 | 任何有内部空间的 `GameInventory`，包括背包、箱子、机器 |
| 栏 | 物品内部的一块独立储物空间（标签页或面板），有 role 名 |
| 格 | 栏内的一个位置；网格容器是 (x, y)，单列容器是序号 |
| `memory`（暂存）| 块执行期间 `take` 写入、`put` 读出的虚拟地址 |
| 单位 | 物品的最小计数单位；无堆叠时 1 件 = 1 单位 |

### E. v0.41 实测清单（部分已过期）

> 保留当时的验证问题，不能据此判断当前功能是否已实现。

| 项 | 为什么 |
|---|---|
| `unitCount` 与拆堆 API | 无堆叠时恒为 1；堆叠 Mod 下能否拆出 N 个单位未知 |
| 冰箱栏的 `role` 字符串 | 本地化键是 `mech_fridge_label_chill/freeze`，但 `role` 字段的实际取值要运行时确认 |
| `day` / `cash` / `open` 的读取接口 | 世界谓词目前只有需求，没有 API 证据 |
| 容器剩余空间 `free` | 旧草案标注"接口待验证"，本版没有用到它，但后续可能要用 |
| `TryAcceptAll` 的合并/拆分行为 | 决定 `put` 的实际落位效果 |
| 事件订阅方式 | 事件是私有委托，订阅机制属实现细节 |
| `MayRemove` 判定 | 决定"不可移除"容器如何跳过并计数 |
| 类型与标签的关系 | `SetGameItemType` 内部会 `EnableTag`；`itemTypes` 可能为空但类型标签仍在（`kids_backpack`：`itemTypes=[]`，tags 里有 `BACKPACK_TAG`、`backpack`），判类型要两处都看 |
| `ITEM_TYPE_STRING` 标签 | 该标签的 string 值存的是**类型标签名**（如 `BACKPACK_TAG`），不是显示名 |
| 正则超时 | Mono 的 `Regex` 默认无超时，灾难性回溯会卡主线程；必须用带 `TimeSpan` 的重载 |
| `默认` 的可达判定 | 按 §6.4 匹配场景和店铺状态，无法识别时为空 |
| `垃圾桶` | 始终读取当前垃圾桶的内部库存，不按容量或物品数量判定 |
| `GridShape.orientation` 取值 | 是 `int`，按 0–3 个 90° 步进理解；`rot 0/90/180/270` 映射 0/1/2/3，需实测确认。`flip` 对应 `GridShape.flipped` |
| `uniqueId` 的稳定性 | 是运行期分配的 `Int32`，跨存档 / 重载是否保持不变未知；若会变，uid 定位只能用于调试 |
| i18n 跨语言读取（**已实测**）| 游戏用 Unity Localization：`LocalizationSettings.AvailableLocales.Locales` 是全部语言，`StringDatabase.GetLocalizedString(table, key, locale)` 可指定任意 locale。实测在 zh 会话下用 `en` 读 `Item/item_drain_name` 得到 "Water Drain"，且不改变当前选中语言。表按需加载（Addressables），未打包的语言会 fallback；反向查（显示名→key）没有现成索引，需自建 |
| 游戏物品名键约定（**已实测**）| 显示名在 `Item` 表，键为 `item_<identifier>_name`；`en` / `zh` 两语言实测均可读到（`item_kids_backpack_name` → "Kid's Backpack" / "儿童背包"）|
| 模组物品的本地化（**待核**）| `LoadedMod.Localization` 是 `Dictionary<localeCode, Dictionary<key, text>>`，随模组加载进内存，**可以读任意已提供的语言**；`ModHelper.GetLocalized(modId, key)` 只查当前语言再查 `en`，查不到返回 key 并告警。物品名在模组里用哪个 key 需要按实际模组确认 |
| 能力扫描器（**约束**）| 官方文档：v4 把 `dynamic-code`、`reflection-external`、`native`、`threads` 列为受限能力；Workshop Compatible 会编掉"运行时程序集加载"与"计算类型的热重载反射"。发布前需确认实现未踩这些项 |
| 跨模组 provider 的扫描时机（**待核**）| 需要"所有模组已加载"之后才能遍历 `ModLoader.Mods`；`OnModItemDirectoryInit` 是候选时机（脚本层不暴露该事件，内部可订阅），需确认它是否一定晚于所有模组的 `Init` |
| 混合液体的按比例迁移（**待实测**）| `TransferLiquid` 只操作 `LIQUID_CONTAINER_CURRENT/MAX` 两个旧标签，而实测瓶装水用的是 `CURRENT_PART_*` + `LIQUID_CONTAINER_CAPACITY`。需实测：① 它对 `CURRENT_PART_*` 容器是否生效；② 若无效，按比例拆分成分要自行实现 |
| 下水道不是液体容器（**已静态核实**）| `MiscItemDirectory.Drain()` 的工厂只加了 `IMPORTANT_TAG`；`Faucet()` 加 `IMPORTANT_TAG` + `IS_TOOLTIP_DISABLED_TAG`；两者都**没有** `LIQUID_CONTAINER_TAG`，`GameInventory` 也没有任何液体成员。所以 `to drain` 只能实现为丢弃（`RemoveVolume`），不能走 `TransferLiquid`。当前存档未放置这两个根，运行时仍需复核 |
| 水龙头灌装（**已静态核实**）| `WaterHelper/<>c__DisplayClass10_0::<InitLiquidContainerItem>b__9`：把容器拖到目标上时判断目标——`IsDrain` → `EmptyContainer`（即 `to drain` 的实现）；`IsFaucet` → `AddWater(容器, grade=1, 9999999, useRange=true, 当日纯度, 当日纯度, init=true)`。`9999999` 是**硬编码字面量**（`ldc.i4 9999999`，全程序集仅此两处）。复刻时改用 `addAmount = -1`（`AddWater` 自带的"填满剩余容量"分支）并现读纯度，避免依赖该字面量 |
| 售水机的 Fill Bottle（**已静态核实，不是 faucet**）| `StationMachinery/<>c__DisplayClass1_0::<CreateWaterFountain>b__1`：每次量 = `power_source_item_energy` × `mlPerEnergy`(100)，与容器 `LIQUID_CONTAINER_MAX − CURRENT` 取小；按 `amount / 100` 扣能量后 `LiquidContainerHelper.AddLiquid`。它读写旧的 `MAX/CURRENT` 标签，而瓶装水用 `CAPACITY` + `CURRENT_PART_*`，两种容器是否都适用待实测 |
| 成分的本地化名 | `Liquid.displayName` 字段存在，需确认它就是可直接匹配的本地化名 |
| 容量单位换算 | `L` = 10⁶、`ml` = 10³、`ul` = 1 是由 2L = 2,000,000 反推的，需要实测确认 |

### F. 随附中文别名对照表

以下中文名来自随附 [aliases.properties](../mod/config/aliases/aliases.properties) 的 `event.*` / `root.*` 条目，与根别名共用同一批本地化文件；它们不是代码内置表，实际可用集合以当前加载的配置为准。

**事件**（配置示例：中文别名 → 英文标准名）：

| 中文 | 英文名 |
|---|---|
| 开店 | `open_store` |
| 关店 | `close_store` |
| 出发 | `travel` |
| 返回 | `return` |
| 睡觉 | `sleep` |
| 测试 | `test` |

**根容器**（中文 → 地址）：

| 中文 | 地址 | 中文 | 地址 |
|---|---|---|---|
| 随身、仓库、物品栏 | `inv` | 后台、后仓 | `back` |
| 柜台 | `counter` | 前台 | `front` |
| 单据 | `doc` | 展示柜 | `showcase` |
| 垃圾桶 | `trashbin` | 暗格 | `hidden` |
| 自动售货机 | `vending_machine` | 自动售水机 | `vending_fountain` |
| 磁带机 | `cassette_player` | 背包 | `backpack` |
| 水龙头 | `faucet` | 下水道、排水口 | `drain` |
| 地面 | `ground` | 默认 | `default` |
| 口袋1 | `pocket1` | 口袋2 | `pocket2` |

**栏**：`冷藏` → `chill`、`冷冻` → `freeze`。栏名来自游戏本地化，不需要内置表，运行时按当前语言解析。

**标志词**（裸词解析的最后一档优先级，内置表）：

| 中文 | 标志词 |
|---|---|
| 违禁品 | `contraband` |
| 赃物 | `stolen` |
| 损坏 | `broken` |
| 自有 | `owned` |
| 机器 | `machine` |

---

## 变更记录（历史版本，含已过期规则）

| 版本 | 日期 | 变更 |
|---|---|---|
| v0.1 | 2026-12-10 | 初稿；`rule { on/when/move(...) }` 嵌套式语法，留 12 个待定问题 |
| v0.2 | 2026-12-10 | **语法重写**：SFM 风格 `on … do … end` 块；`move` 拆成 `take`/`put`/`forget`；引入待搬运队列与 `forget`；容器寻址改为裸词地址（`front` / `fridge` / `fridge chill` / `"*backpack*"`）；新增"栏"概念；`limit`/`amount`/`shelf` 删除，数量前置、`per` 表达每容器；事件名去 `_early`/`_late` 后缀，时机词 `before`/`on`/`after`/`very_before`/`very_after`/`init`；注释改 `--`；块不命名、用 `文件名:行号` 作 ID |
| v0.3 | 2026-12-10 | **中文策略反转**：取消中文关键字（语法只有英文），中文只用于事件/根/栏/物品/分类等名称，且中文可裸写；`target` 升级为**选择器**（裸词按优先级解析、引号=显示名、反引号=内部 id、`#`=标签、`@`=类型、`*`=通配、逗号=OR）；`where` 的 `~` 换成 `like` / `regexp`，新增 `in (…)`；`name` 以玩家改名为准；分类名支持；§9 改为**跨帧分批**（默认 50 件/帧）+ 逐件重新校验的并发冲突方案 + 不崩游戏的报错交互；§10 A–G 全部拍板 |
| v0.4 | 2026-12-11 | **换行退出语法**：语句自界定、无需分号，可自由折行（§4.5）；字符串支持单引号；**地址与选择器统一**为「核心词 + 修饰词」，地址因此获得 `#标签`/`@类型`/显示名/`*`，新增容器条件 `with`（`free`/`locked`/`kind`/`depth`/`has` + 全部物品谓词）；`where` 前移到 `from`/`to` 之前，消除归属歧义；裸词优先级改为 内部 id → 显示名 → 分类名 → 类型 → 标签 → 标志词；取消选择器与地址的 `*…*` 通配（改用 `where … like`）；事件表剔除 12 个非搬运钩子（剩 32 个 / 15 组）；中文名按订正更新（睡觉、博士生成物品、外出到场…；后台、柜台、自动售水机；赃物）|
| v0.5 | 2026-12-11 | 选择器与地址的修饰词改为**紧贴核心词**（`fridge#FRIDGE_TAG`、`*#CONTAINER_TAG`、`"儿童背包"#BACKPACK_TAG`），`#`/`@` 在词法上直接切断标识符；澄清 `has` 与 `with` 的关系：`has` 是"容器含物"谓词（`when` 里带地址主体、`with` 里省略主体），`with` 只负责挂条件，二者不重叠 |
| v0.6 | 2026-12-11 | 地址裸词优先级补全为与物品一致（根名前置，其余相同：内部 id → 显示名 → 分类名 → 类型 → 标签 → 标志词）；新增**分类修饰词** `.分类`（`*.食物`、`.食物`）；选择器取消 `not`，取反一律写进 `where`（`take * where not contraband from front`）|
| v0.7 | 2026-12-11 | 选择器与地址新增 **uid**：反引号内全数字按实例 `uid`（`Int32`）解析，否则按内部 id；uid 与内部 id 同属"内部身份"优先级档；裸数字仍是数量，所以 uid 必须用反引号；注明 uid 是运行期编号、稳定性待核实 |
| v0.8 | 2026-12-11 | 新增 §10.4 液体设计草案：核实液体以「容器物品 + `CURRENT_PART_*` 成分向量」存在（容量 `LIQUID_CONTAINER_CAPACITY`，转移走 `TransferLiquid`），给出 `pour` 新动词 / 复用 `take`+`put` / 只搬容器 三个方案，待选 |
| v0.9 | 2026-12-11 | 液体定稿：新增动词 `pour`（§7.4），**不设数量参数**，倒到目标满或源空；全部成分可筛选，成分名支持内部名/中文名；比较值新增容量字面量（`1.2L`/`120ml`/`5ul`，大小写不敏感）与百分比（`10%`/`99.9%`）；新增谓词 `liquid`、`capacity`、成分谓词；§10.2 的 N 项结案 |
| v0.10 | 2026-12-11 | `pour` 的 `to` 改为**必填**，倒掉液体必须显式写 `to drain`；把 `TransferLiquid` 与下水道是否可倾倒列为**待实测**项（附录 E）|
| v0.11 | 2026-12-11 | 静态核实下水道/水龙头：两者的物品工厂都没有 `LIQUID_CONTAINER_TAG`，`GameInventory` 也没有液体成员；因此 `pour … to drain` 定为**丢弃语义**（`RemoveVolume`），不能按液体转移实现 |
| v0.12 | 2026-12-11 | `from faucet` 同样走**特判**：纯水源、倒到目标满（由 `RUSTWATER_TAP` / `GUTTERFLOW_TAP` 解锁）；补充禁止组合（`from faucet to drain`、`to faucet`、`from drain`、源目标同一容器）；把"从水龙头灌装"列入待实测 |
| v0.13 | 2026-12-11 | 核实灌装上限：每次量 = 电源剩余能量 × `mlPerEnergy`(100)，与容器剩余容量取小，按实际灌入量扣能量；`from faucet` 的"倒到目标满"因此可能需多次。新增 `tools/IlScan` 全程序集 IL 检索工具 |
| v0.14 | 2026-12-11 | **修正水龙头语义**：真正的水龙头逻辑在 `WaterHelper` 的拖拽回调里——目标 `IsDrain` → `EmptyContainer`，目标 `IsFaucet` → `AddWater(…, 9999999, …)` **一次灌满**；水是 grade 1 生水（锈水/阴沟水，按当日纯度），不是纯水。v0.13 的"100ml × 电源能量"属于**售水机**的 Fill Bottle，与水龙头无关 |
| v0.15 | 2026-12-11 | 确认水龙头单次灌装上限是**硬编码字面量** `9999999`（`ldc.i4`，全程序集仅两处，无字段/配置读取）；因此该值随游戏版本或改过 DLL 的模组而变，语言层不写死，实现按当前值处理，必要时循环灌装 |
| v0.16 | 2026-12-11 | 水龙头灌装定为"直接灌满"：实现用 `WaterHelper.AddWater(…, -1, …)`（游戏自带的"填满剩余容量"分支），不再依赖硬编码上限；纯度**每次调用现读** `StoreStation.todayRustwaterPurity` / `todayGutterflowPurity`，升级优先级照抄游戏（先 `RUSTWATER_TAP` 后 `GUTTERFLOW_TAP`），以保持每日变化与原版一致 |
| v0.17 | 2026-12-11 | 新增 §11.1：条件取值方式**尚未规定**，列反射 / 注册 provider / 表达式树三选一（建议注册 provider，按 Item / Container / Liquid / Event 分表）；记录 i18n 已实测可跨语言读取（全部已安装语言，不只当前语言）|
| v0.18 | 2026-12-11 | 新增 §5.5 文件语言声明 `-- lang: en, zh`（有序；声明后**不读玩家当前语言**，未声明按当前语言）；§11.1 定为 **provider 注册表**（分作用域、加载期绑定、绑定失败即报错），并新增外部扩展配置 |
| v0.19 | 2026-12-11 | 扩展配置独立为 `*.psprov` 并给出完整文法（§11.2）：`provider` / `alias`、四个作用域、`tag:` 与 `field:` 两种来源、逐项错误处理；§6.3 明确**裸词以内部名为最高优先级**并列出排除内部名的写法；§11.1 的引用改为 `*.psprov` |
| v0.20 | 2026-12-11 | 扩展配置改用通用 **JSON**（`providers/*.json`），基于游戏自带的 `Newtonsoft.Json`，不再自研 `.psprov` 解析器；§11.2 改为 schema + 语义校验 + 未知字段忽略，§11.1 与目录约定同步 |
| v0.21 | 2026-12-11 | provider 增加**适用范围** `onlyFor`（选择器语法，不匹配的物品上谓词为 false）；`field:` 改为缓存 `MemberInfo` 读取并注明扫描器对 `dynamic-code` / `reflection-external` 的限制；§5.2 改为**自动建别名索引**（内部名 + `item_<id>_name` 跨语言显示名 + 模组 CSV + 玩家改名），配置 `aliases` 只作补充 |
| v0.22 | 2026-12-11 | 新增 §11.3 **代码注册（跨模组）**：`ModManifest.Prerequisites` + 程序集引用 + 公开静态 API，说明依赖解析与启动顺序、耦合代价、扫描器注意点，以及"JSON 松耦合 / 代码紧耦合"双轨与注册顺序；§5.2 与附录 E 修正模组本地化结论（`LoadedMod.Localization` 可按语言读全）|
| v0.23 | 2026-12-11 | 集成方式收敛为**只走可选依赖**：§11.2 增加"从每个已加载模组目录发现 `storehand/providers/*.json`"；§11.3 代码注册降级为"仅硬依赖、默认不用"，解释编译期引用与 `Prerequisites` 如何把对方变成硬依赖，并给出三种集成方式对比 |
| v0.24 | 2026-12-11 | 改为**双轨并行**：JSON 保持"零依赖"常规路径，代码注册恢复为**可选进阶路径**（硬依赖换性能与任意计算值）；补 API 契约（`Version` / `IsReady` / 返回 bool / 可回滚）、调用时机与 `getter` 廉价无副作用的约束 |
| v0.25 | 2026-12-11 | 注册范式改为**接口式**：一个 provider 负责一类物品、一次注册一组字段（`IItemFieldProvider` 的 `Scope` / `Fields` / `Supports` / `TryGet`），不再是逐字段定义；解析改为"加载期建索引 + 运行期派发 + 按 `(字段, identifier)` 缓存"，并约束 `Supports` 必须是纯函数；新增 `modid:字段` 前缀消歧；JSON 改为 provider 对象（`id` / `scope` / `supports` / `fields`），与代码接口同构 |
| v0.26 | 2026-12-11 | 处理"一个模组多个 provider"：接口去掉 `ModId`，命名空间改由**注册来源**决定（代码用 `ModLoader.CallingModId()`，JSON 用文件所在模组或文件 `id`）；明确同模组内同 `scope` 字段重名即注册失败、跨模组重名由 `modid:字段` 消歧；JSON 改为 `{ id, providers[], aliases[] }`，一个文件对应一个模组的多组 provider |
| v0.27 | 2026-12-11 | **取消手工别名**：别名索引只由 i18n（游戏 `Item` 表 + 模组 `LoadedMod.Localization`）与 `GameItem.name` 自动生成；JSON 去掉 `aliases` 与相关校验，代码 API 去掉 `RegisterAlias` / `UnregisterAlias`；provider 命名保持"模组 + 字段"两层 |
| v0.28 | 2026-12-11 | **配置内容拆分**：字段 provider 模型、`providers/*.json` schema、代码注册 API 与能力限制移入独立文档 `docs/PROVIDER_SPEC.md`；本文件 §11 只保留"字段来源"的两条脚本侧约定；手工别名注册列入新文档的待讨论 |
| v0.29 | 2026-12-11 | **条件字段统一到 provider**（含 `when`）：§8.1 改为 World 作用域字段，§8.2 按 World/Item/Container/Liquid 列字段；`tag`/`type`/`feature` 明确为**集合**，按"包含"比较且禁止比大小；`has` 明确由解析器处理、不走 provider；文法 `value` 允许裸标识符（`tag = STOLEN_TAG`）；同步 `PROVIDER_SPEC.md` v0.2（`IFieldProvider` + `FieldContext` + `Set`）|
| v0.30 | 2026-12-11 | **MOD 定名 Storehand**：命令前缀 `psst`→`pssh`；脚本扩展名 `.psst`→`.pssh`（形似 `sh`/`pwsh`）；程序集 `Storehand.dll` + `Storehand.Core.dll`；provider 目录 `psst/providers`→`storehand/providers` |
| v0.31 | 2026-12-12 | `with` 并入地址（每个地址自带条件）；新增 §7.5 物品动作（`activate`/`toggle`/`unload`/`pin`/`use … on …`）与 §7.6 `within` 作用域块（`within`/`from` 都不写时默认 `back`，合法且不警告）；`take … to …` 简写（可带 `with`/`slot`，不支持 `overflow`）；`pour` 改为物品操作数 `pour A into B`，`faucet`/`drain` 作特判词；文法、关键字表、编译产物同步 |
| v0.32 | 2026-12-12 | `slot` / `at` / `has` 内化为**地址修饰词**；`has` 从 `with`/条件里独立，`with` / `where` 只保留比较表达式；`when` 支持地址原子（解析非空即为真）；`put` 与 `take … to …` 不再有语句级 `slot`；文法、§4.5、编译产物（`Addr` 增加 `Has`/`Slot`/`At`）同步 |
| v0.33 | 2026-12-12 | `when` 不再接受地址/`has`，只保留标准 `cond`；`slot` / `at` 合并为 `cell`，支持 `cell X Y [rot N] [flip]`（`rot` 映射 `GridShape.orientation`，`flip` 映射 `flipped`）；因游戏无列表式多格容器，`index` 取消（单格容器写 `cell 0 0`）；文法、关键字表、示例、编译产物同步 |
| v0.34 | 2026-12-12 | `where` 移到 `from` 之后（与 SQL 一致）；`order by` 并入数量段为 `max` / `min` `by`；`take` 统一为「来源 → 目标」，省略 `to` 默认写入新增虚拟地址 `memory`（中文别名 `暂存`）；`take … to X` 放不下留在原处；`put` 降为 `take … from memory to X` 的简写、`forget` 为清空 `memory`；文法、关键字表、示例、编译产物同步 |
| v0.35 | 2026-12-12 | `memory` 不再专属于 `take`/`put`：`itemRef` 的来源统一允许 `from memory`，动词与 `pour` 可直接引用暂存；这些语句默认不把物品移出 `memory`，只有动作后物品消失才自动出队。文法、示例、§7.7 同步 |
| v0.36 | 2026-12-12 | 修正 §2 心智模型（`take` 不写 `to` 才进暂存）；动词从 `memory` 取物后**只按物品消失**判定出队，不再判断是否还在原容器；文法 `key` 由写死枚举改为 `path`（排序键来自 provider，加载期校验类型）|
| v0.37 | 2026-12-12 | 默认来源从 `back` 改为虚拟根 `默认`（可达根集合，按开店/关店/外出计算，§6.4）；新增虚拟根 `垃圾桶`，统一升级前后的 `trash` / `trashcan`；补充可达规则、保留字与附录 B |
| v0.38 | 2026-12-12 | 虚拟根 `垃圾桶` 增加英文名 `trashbin`；升级前的物理根 `trash` 中文名改为「小垃圾桶」，`trashcan` 为「大垃圾桶」；附录 B 与 §12.F 同步 |
| v0.39 | 2026-12-12 | 新增自派发测试事件 `test`：接受全部时机词，点击测试按钮一次触发一次，不区分早期/晚期；§8.4 与附录 A 同步 |
| v0.40 | 2026-12-14 | 按场景解析根，机器根支持空格栏，柜台聚合可达的前后台，旧垃圾桶地址统一改写为 `trashbin`。 |
| v0.41 | 2026-12-15 | **事件契约收敛**：公开事件改为 `open_store` / `close_store` / `travel` / `return` / `sleep`（随附中文别名 `开店` / `关店` / `出发` / `返回` / `睡觉`）五个语义事件，全部只接受 `before` / `after`；`on` 只接 10 个白名单原生钩子及 `test`；`test` 也接受等价的 `before` / `after`；废弃 `init`、`very_before`、`very_after`；删除 9 个旧事件组，规范 `event.location`。事件与根中文别名均来自共享本地化配置，代码不内置中文名；同步实现与测试。 |
