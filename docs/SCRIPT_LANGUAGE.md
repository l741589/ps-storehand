# Storehand 脚本语言参考（统一选择器版）

> **状态**：现行规则，2026-12-26 增加聚合表达式和条件分支。
> 聚合与分支在 Probably Stolen 1.0.2.2 实测。旧语法只保留在
> [`归档/`](归档/README.md)，不要从归档文档复制脚本示例。
>
> 本文合并并取代归档中的 `SCRIPT_SPEC.md`、`SELECTOR_DESIGN.md` 两篇相互引用的文档。
> 游戏侧事实另见 [GAME_FACTS.md](GAME_FACTS.md)，字段与本地化见 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。
> 源码入口：`src/Storehand.Core/Lang/{Lexer,Parser,Compiler,EventTable}.cs`、
> `src/Storehand.Game/Exec/{PathQuery,BlockExecutor,CondEvaluator}.cs`、`src/Storehand.Game/Select/Selector.cs`。

## 1. 定位与最小脚本

> 查询路径、集合展开和类型规则详见[聚合表达式与 if 分支](AGGREGATE_AND_IF_DESIGN.md)。

用纯文本 `.pssh` 描述「在哪个游戏事件、满足什么条件时，把哪些物品从哪个空间搬到哪个空间」。
一个块包含触发行和语句，支持嵌套条件分支。没有变量、循环和用户定义函数。块之间不递归触发。

```sql
-- 后台任意医疗箱中的绷带，送到前台任意应急包里的急救箱
after close_store do
    take 后台 医疗箱 绷带 to 前台 应急包 急救箱
end
```

`memory` 是块执行期间的暂存引用集合：`take` 不写目标时登记到这里，`put` 从它取出，`forget` 清空，块正常/停止/异常退出都会清空并记录遗留数量。它不能下钻、不能作为 `within` 的起点。

## 2. 词法与文件

- 注释从 `--` 到行尾；字符串内不算注释。换行和缩进不划分语句，一条语句可由首关键字和下一条语句/`do`/`end` 自界定，不写分号。整个块写一行也合法。
- 标识符以英文字母、中文或下划线开头，后续可含数字。关键字为英文；事件、根、物品名等名称可用中文。
- 字符串用单引号或双引号，含义相同；支持转义。反引号包裹内部身份：纯数字是实例 UID，否则是内部 id。例：`"2865"` 匹配显示名，`` `2865` `` 指向 UID。
- 小数、百分数（`10%`）和容量（大小写不敏感的 `L` / `ml` / `ul`，游戏单位 L=10⁶、ml=10³、ul=1）可用作比较值。
- 名称与关键字冲突时加引号，例如 `take "to" to 前台`。

### 2.1 文件标头

脚本标头可写 `en`、`zh`、`ja`、`de`、`ru`、`es`、`pl`、`fr`、`ptBR`、`ko`、`it`。巴西葡萄牙语在游戏中可显示为 `pt-BR`，标头写 `ptBR`。资源清单另含 `tr`，当前词法器尚不接受该标头。

例如英文界面下使用 `-- lang: zh, en` 时，中文和英文译名都可作为输入，名称排序使用中文，菜单与诊断仍使用界面语言。稳定 ID 优先于译名，正式译名优先于别名。详见[绑定和回退规则](FIELDS_AND_I18N.md)。

只认第一个块之前、首个代码前的注释标头。`-- lang:` 与 `-- disabled:` 分行书写。

| 标头 | 行为 |
|---|---|
| `-- lang: zh, en` | 按声明顺序绑定字段/值/根/事件译名；未声明时只用加载时玩家语言并产生警告。声明后不随后续切换语言改变。 |
| `-- disabled: true` | 禁用该脚本：重新绑定后只有触发行实际产出 `test` 钩子的块保留测试钩子，其余块没有钩子、永不运行；同一块混写 `test` 与其他事件时也只保留测试触发。仍检查语法；菜单中仍可选中、编辑、测试，按钮可恢复启用。 |

禁用键和值忽略大小写，值必须完整为 `true`；省略、`false` 或其他值均不启用。重复声明有一行有效 `true` 即禁用。资源与翻译细则见 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。

### 2.2 块顺序与触发语法

文件名按序数排序，再按文件内出现顺序执行。每个块的触发行：

```ebnf
block   = ("before" | "after" | "on") event {"," event} ["when" cond] "do" {stmt} "end" ;
event   = "key" string | identifier ;
```

`when` 在进入块前求值，可用世界字段、事件字段和显式空间聚合。只有查询内部才有当前候选。`when` 期间没有暂存，嵌套查询也不能使用 `from memory`。

## 3. 根、路径与过滤

物品和容器共用同一条路径。用空格跨层，用 `>` 保留一层边界；路径两端都能省略不关心的中间容器。`take 医疗箱` 选中箱子本身，`take 医疗箱 绷带` 选中箱内绷带，`to 医疗箱` 使用箱内空间。

### 3.1 选择器与修饰词

| 写法 | 语义 |
|---|---|
| `A B`、`A >> B` | A 的任意深度后代 B，不含 A 自身 |
| `A > B` | A 的直接子级 B |
| `A, B` | 独立路径并集；路径关系先于逗号结合；逗号后分支重新判断起点 |
| `*` | 任意物品；除 `put` 暂存筛选外，通配时必须显式书写 |
| 裸词 / `"显示名"` / `` `id或uid` `` | 见名称匹配；引号只按显示名，反引号只按身份 |
| `#TAG`、`@TYPE` | 启用的标签、类型；前导 `*` 可省，`#TAG@TYPE` 紧贴要求同时满足 |
| `A[条件]` | 只过滤紧贴的节点 A；`A [条件]` 过滤 A 的后代 |
| `A::chill`、`A::0` | 进入指定栏名或从 0 开始的栏序号；空格不表示栏 |
| `A:has(B)`、`A:has(> B)` | A 内递归包含 B / 直接包含 B；可带末尾数量比较如 `A:has(绷带 >= 3)` |
| `A:not(B)` | 排除符合 B 的当前候选；`*:not(:has(#TAG))` 排除内含该标签的物品 |
| `A:empty`、`A:full` | 空容器、满容器（有空格不保证指定形状放得下，实际由游戏校验） |
| `A:at(1 2)` | A 占据父空间该格（检查所有占格，多格物品空洞不算） |
| `A:cell(1 2)` | A 内部的指定格子 |

### 面板与唯一库存

根、物品或面板的自身库存按实例去重。穿过内部组件，遇到库存就停止，不进入其中的背包等物品。恰有一个库存时可读 `free`、`locked`、`kind`，无库存或多个库存时读取失败，直接比较（含 !=）为假，外层 not 仍按布尔逻辑取反。锁定、空满不改变库存数量。物品属性仍读所属物品。多库存仍可作为搜索或搬运范围，:empty / :full 要求全部库存满足。

- `机器::storage::0` 逐层选择面板。面板名称按角色或可用译名匹配，序号从 0 开始，按结构顺序。`::*` 匹配当前层的全部存储面板。
- 分页按游戏当前显示的页名精确匹配，支持默认名称和玩家改名。严格路径如 `` `410806`::storage::第1页 ``。含空格的页名用引号，如 `::storage::"幼鼠 区"`。裸数字仍是序号，`::storage::"1"` 则按页名“1”匹配。无名称的分页或子存储用序号。
- `:::` 从当前节点的下一层起逐层搜索面板或分页，不进入库存里的其他物品。每个起点独立选取最浅命中层的所有同名节点，按结构顺序返回，再应用过滤条件。即使过滤后为空也不会继续向下找。例如 `` `410806`:::第1页 `` 可跨过存储面板，也可以写 `机器::storage:::幼鼠区` 或 `机器:has(:::幼鼠区)`。只接受文本名称，`:::0` 和 `:::*` 编译报错，`:::"0"` 匹配页名“0”。
- `冰箱:has(::chill[locked])` 选择冷藏栏已锁的冰箱，保留整台冰箱的范围。`冰箱:not(:has(::chill[locked]))` 也匹配没有冷藏栏的物品。`冰箱::chill[locked]` 则只保留指定栏。
- 在 :has 中以 :: 开头表示从当前对象的直接面板开始，`:has(::storage::0)` 可逐层下钻，`:has(::chill:has(牛奶))` 可检查栏内物品。`:has(::*[locked] >= 2)` 按匹配面板数计数，同一库存的不同面板分别计数。面板查询与物品列表分开写。面板不能作为搬运物品。
- `机器::*[free > 0]` 逐面板判断并只保留满足条件的范围。`机器:has(::*[free > 0])` 判断是否存在这样的面板，保留机器原有范围。直接条件 `[not locked]` 在字段不可用时也可能成立，要求库存存在时可写 `[free >= 0 and not locked]`。

修饰词必须紧贴同一对象并同时生效：`医疗箱#TAG` 检查箱子，`医疗箱 #TAG` 搜索箱内。格式化工具有义务保留空白。后缀自左向右缩小范围：`冰箱::chill:empty` 检查冷藏栏，`冰箱:empty::chill` 先检查整台冰箱。

`::` 后可写栏位角色或从 0 开始的序号。冰箱的 `::chill` 和 `::freeze` 也接受脚本声明语言的冷藏、冷冻译名。售货机的闪电图标栏没有文字，使用 `::power` 或按位置写 `::0`。其他动态栏位只有在文件语言列表包含玩家当前语言时才能按原生 `panel.label` 匹配，否则用角色或序号。

### 3.2 名称匹配与绝对根

普通裸词沿用：内部 id → 实际显示名 → 类型 → 标签 → 标志词（违禁品、赃物、损坏、自有、机器）。玩家改名后的显示名优先用实际名称；要不受改名影响用反引号身份。

路径首节点为无前置关系的裸名称且命中根名时，从该根开始并忽略外层范围。根为空/不可达时返回空集合，不回退到同名物品。用引号明确匹配同名显示名。后续节点按物品解析，路径中途不重置根。`> 背包` 已声明相对关系，是在当前范围找同名物品，不是根。除公开根外，`RootNames.Names` 里的隐藏内部安装槽名（如 `doc_slot`、`backpack_slot`、`trashbin_slot`）也可按原始名解析——旧设计说“隐藏槽不可作为脚本入口”与当前实现/测试不符；它们没有公开译名，诊断会脱敏，不建议普通脚本依赖。

| 写法 | 范围 |
|---|---|
| `:root 绷带` | 当前所有可达库存中的绷带 |
| `:root > 绷带` | 各可达库存直接包含的绷带；`:root` 不增加虚拟层级 |
| `背包` / `backpack` | 仅背包槽内装备的那一件自有背包；槽空或不可达返回空 |
| `背包 > *` | 装备背包的直接内容 |
| `:root #BACKPACK_TAG` | 所有可达且带标签的背包，按 UID 去重 |
| `后台 #BACKPACK_TAG` | 后台任意深度的匹配背包 |

公开根、隐藏安装槽、虚拟根 `counter` / `default` 及各场景可达范围见 [GAME_FACTS.md](GAME_FACTS.md)。场景外的根不可访问；不能绕过所有权、可操作性与场景可达性。`backpack::栏名` 当前能通过编译，但实现忽略该后缀（`Root("backpack")` 不带 pane）；`:root::栏名` 同样不缩窄栏，需要选栏请对具体物品写 `::`。

### 3.3 `from` 与 `within` 共用范围

```ebnf
scopes = scopeBranch {"," scopeBranch} ;
scopeBranch = path [">" | ">>"] ;
```

每个分支独立记录搜索起点和默认关系。分支末尾无符号默认递归；末尾 `>` 只作用于本分支表层，`>>` 显式恢复递归；尾部关系只能出现在范围声明。`from` 只约束当前引用的来源，目标仍回到语句所在范围求值；显式写 `to :root …` 才用全局绝对目标。每个引用至多一个 `from`、一个 `where`；规范文法把它们写作 `from` 在前，但当前解析器接受 `where … from …` 的相反顺序（不要依赖这种宽松写法）。

```sql
take 后台 > 绷带                         -- 后台表层
take 绷带 from 后台 >                     -- 同上
within 后台 > do                          -- 作用域内默认只取表层
    take 绷带
end
within 后台 >, 前台 do                    -- 两支独立关系，块只执行一次
    take 绷带 to >> 医疗箱                 -- 目标相对当前块；> 覆盖两支默认关系
end
take 绷带 from 后台 >, 前台 医疗箱 to 背包   -- 一支表层，一支递归
```

相对路径开头显式 `>`/`>>` 覆盖每个分支的默认关系；路径内部始终按自己的关系执行。`within` 同时约束相对来源与相对目标，可嵌套，退出恢复外层；所有匹配范围合并，不支持 `within per`。`from` 路径先在外层 `within` 中求值，再作为该引用临时来源。

`memory` 只做已登记对象的平面筛选/排序/限量：`take … from memory`、`put`、`forget`；不能 `from memory …` 下钻，不能 `within memory`。`put` 的来源固定是暂存。

## 4. 完整语句文法

方括号为可选，花括号为重复，双引号内为字面符号。注释不是文法的一部分。

```ebnf
stmt      = take | put | "forget" | within | pour | verb | ifStmt ;
ifStmt    = "if" cond "then" {stmt} {"elseif" cond "then" {stmt}} ["else" {stmt}] "end" ;
take      = "take" source ["to" ("memory" | target) [overflow]] ;
put       = "put" memorySelection "to" target [overflow] ;
within    = "within" scope [filter] "do" {stmt} "end" ;
pour      = "pour" ("faucet" | source) "into" ("drain" | source) ;
verb      = ("activate" | "toggle" | "unload") source
          | "pin" source ("on" | "off")
          | "use" source "on" source ;
source    = selection [fromClause [filter] | filter [fromClause]] ;
fromClause = "from" ("memory" | scope) ;
target    = selection [filter] ;
scope     = options scopes ;
selection = options paths ;
memorySelection = options [flatList] [filter] ;
options   = [INT] [("max" | "min") "by" sortField] ;
sortField = [NAME ":"] NAME ;
filter    = "where" cond ;
overflow  = "overflow" ("skip" | "stop" | "repeat" [positiveInteger]) ;
```

`to` 后直接写目标路径，不能再追加第二个 `from`。目标空路径是加载错误；合法路径运行时零命中按空目标处理。物品操作数必须有选择器，数量、排序、`from` 和 `where` 均不能代替选择器。仅 `put` 可省略暂存筛选。

### 4.1 选择器与条件文法

```ebnf
paths      = path {"," path} ;
path       = (":root" | [rel] node) {link node} ;
link       = rel | GAP ;
rel        = ">" | ">>" ;
flatList   = node {"," node} ;
node       = core {suffix} | suffix {suffix} ;
core       = NAME | STRING | IDENTITY | "*" ;
suffix     = ("#" | "@") (NAME | STRING)
           | "[" cond "]" | "::" (NAME | STRING | INT | "*") | ":::" (NAME | STRING)
           | ":empty" | ":full" | ":not(" paths ")"
           | ":has(" paths [op INT] ")"
           | ":at(" INT INT ")" | ":cell(" placement ")" ;
placement  = "auto" | "keep" | INT INT ["rot" INT] ["flip"] ;
op         = "=" | "!=" | "<" | "<=" | ">" | ">=" ;

cond       = andExpr {"or" andExpr} ;
andExpr    = unary {("and" | ",") unary} ;
unary      = "not" unary | "(" cond ")" | predicate ;
predicate  = subject [op (value | subject) | ("like" | "regexp") STRING | "in" list]
           | ["."] field (["not"] "has" key | "has" ("any" | "all" | "none") "(" key {"," key} ")") ;
subject    = ["."] field | aggregateCall ;
aggregateCall = NAME "(" sequence ")" ;
list       = "(" value {"," value} ")" ;
field      = "event" "." NAME | [NAME ":"] NAME ["." key ["." NAME]] ;
value      = ["-"] (INT | DECIMAL) | VOLUME | PERCENT | STRING | NAME | "true" | "false" ;
```

`GAP` 只在两个可独立成节点的词之间形成关系。`node` 内后缀必须紧贴，缺核心补 `*`。没有中间节点的 `A > > B` 报错。`>` 在条件中是大小比较，在路径中是直接子级；`:has` 最外层的结尾数字表示数量。数量必须写比较符，如 `:has(* > 3)`；`:has(> "3")` 是显示名为 3 的直接子级。

条件优先级：比较/成员谓词 → `not` → `and` 或逗号 → `or`。选择器路径间的逗号是并集，条件与列表值里的逗号是 AND/分项。`where` 只过滤引用最终结果；中间节点条件放 `[]`；`to`/`within` 可另有自己的 `where`，各自独立。`from` 不另设独立于引用的第二个 `where`。

### 4.2 伪类细节

- `:has(...)` 以候选暴露的内部空间为起点，每候选独立计算，不修改外层范围/暂存/排序；匹配按 UID 去重。缺省至少一件。数量放在路径列表末尾，对全部匹配 UID 合计；嵌套 `:has(> 医疗箱:has(绷带))` 只要求医疗箱在表层、绷带可更深。
- `:at(x y)` 网格坐标从 0 开始，检查物品实际占据的全部格；单格库存只有 `0 0`。多格物品按 UID 去重。
- `:cell` 写在**地址**尾部时按占格解释：作为来源终点读取该格占用物品，作为目标终点指定落位。地址中继续下钻时先定位该格占用者，再进入占用者内部：空格→空；单格普通物品→`take * from 箱:cell(1 2)` 得该物品、继续 `> *` 为空；格内是装有小袋的医疗箱→`> *` 得小袋，继续路径得袋内物品。分支不会回到外层另选其他格。**物品选择列表末尾的 `:cell` 不同**：`take 箱:cell(1 2)` 当前实现只把格坐标作为遍历后缀，仍选中所写的箱本身；取格内物品请写 `take * from 箱:cell(1 2)`。
- 容器条件按对象实际能力判定，普通物品没有所需内部空间就不匹配（包括计数为零）。`take #BACKPACK_TAG:has(绷带)` 可选中有绷带的背包。

### 4.3 条件分支和聚合

```sql
after close_store when exists(绷带 from 后台) do
    if count(绷带 from 前台) = 0 then
        take 3 绷带 from 后台
    elseif count(绷带 from 前台) < 3 then
        take 1 绷带 from 后台
    else
        forget
    end
    if exists(* from memory) then put to 前台 end
end
```

每个 `if` 共用一个 `end`。只执行首个成立的分支，未命中时可省略 `else`。分支共享所在块的暂存和 `within` 范围。查询只读，每次读取当前状态。

普通比较允许两侧使用字段和聚合结果。右侧裸标识符优先绑定为当前作用域中的字段，找不到定义才沿用字面量语义。写 `name = "value"` 固定为文本，写 `value > .base_value` 强制要求字段。命名空间可选，`.item:value` 和 `item:value` 等价。缺值不会触发回退。成员键、列表值和模式仍按原规则处理。

| 序列示例 | 含义 |
|---|---|
| `sum(*[value > 0].value from 后台)` | 对筛选后的物品逐件求值并加总 |
| `max(>> *.value) > .value` | 当前容器某件内容物的价值超过容器本身 |
| `count(> 绷带)` | 只数直接子级 |
| `count(feature)` | 等价于 `count(feature[])`，枚举可见特性类别 |
| `exists(type[it = "FOOD"])` | 判断是否有匹配的类型成员 |
| `sum(recipe:ingredients[in_uses].count)` | 只加总按使用次数计量的配方需求 |

聚合参数中只用节点 `[条件]` 过滤，不接受 `where`、限量、排序或分组。集合展开 `[]` 每次展开一层，多个集合按顺序拼接。只在结果为单个集合时可省略末尾的 `[]`。物品并集按 UID 去重，分支投影后的数值保留重复项。完整的 `sequence` 文法见[路径规则](AGGREGATE_AND_IF_DESIGN.md#2-增量文法)。

`exists`、`count`、`sum` 对空集分别返回 false、0、0。`avg`、`min`、`max` 对空集返回缺失。求和与平均要求数值能力，极值支持所有可排序字段，平局取首个有效值。场景根不可达按空集处理，普通物品没有内部空间时相对查询返回缺失。

## 5. 条件与字段

动物基因、模组与枪械属性可以用点号访问成员。直接比较和排序取默认成员，例如 `gun:accuracy` 等价于读取 `gun:accuracy.value`，排序写 `max by gun:accuracy`。`animal:fertility has partner_a` 判断配偶基因 A 是否可读，缺少该成员时可用 `not has`。成员支持译名，例如 `module:效率.临时加成 > 0`。

旧脚本需把 `animal:fertility_partner_allele_a` 改为 `animal:fertility.partner_a`、`module:efficiency_pct` 改为 `module:efficiency`、`gun:base_accuracy` 改为 `gun:accuracy.base`。详见[复合类型](FIELDS_AND_I18N.md#json-复合类型)。


内置字段全集、类型和翻译范围见 [FIELDS_AND_I18N.md](FIELDS_AND_I18N.md)。这里只列脚本写法。

| 作用域 | 内置字段 | 使用位置 |
|---|---|---|
| World | `day`、`cash`、`open` | `when`、`if`、选择器过滤、`where` 及排序均可访问 |
| Item | `id`、`name`、`uid`、`value`、`base_value`、`size`、`depth`、`tag`、`type`、`feature`、`stolen`、`contraband`、`owned`、`is_container`、`is_machine`、`broken`、`powered`、`contraband_level` | `where` / `[]`；面板可读所属物品属性 |
| Item 液体属性 | 液体容器的 `liquid`、`capacity` | `where` / `[]` |
| Inventory | `free`、`locked`、`kind` | `[]` 或 `where` 中按能力解析；`kind` 值为 `grid`/`slot` |
| Event | `event.location` | `when`、`if`；仅旅行/返回相关的四个原生钩子有值 |

`category` 已移除，分类请用 `type`。`liquid`、`capacity` 仍只适用于液体容器。

**按成分过滤与排序**　液体容器和带 `CHEM_ITEM_TAG` 的物品均可写 `WATER >= 500mL and WATER >= 95%`。裸数字与 `uL` 表示微升，另支持 `mL` 和 `L`。中文可写 `水`，用 `part:水` 或 `part:WATER` 消除同名冲突。`max by 水`、`min by 水` 先按含量，再按占比排序。

字段名或译名有多个候选时，使用 `providerId:原始字段名` 消歧。成分可显式读取 `part:水.amount`、`part:水.total`、`part:水.percentage`。最后一项是百分号前的数值，分母非正时读取失败。排序仍使用成分根字段。

占比分母是当前全部成分的总量。总量为零时，`水 = 0` 成立，所有直接百分比比较（含 `!=`）均不成立。无成分系统的物品连 `水 = 0` 也不匹配。详见[成分字段](PART_FIELD_DESIGN.md)。

以上是通用标量规则。双方均为字符串时按区分大小写的序数比较；数字或布尔参与时按数值比较，布尔值对应 0 和 1；字符串须为完整十进制数字才能参与数值比较，否则仅 `!=` 成立。读取失败时所有直接比较均为假。`in` 对各候选执行等值比较。`like` 和 `regexp` 仅匹配字符串或字符串集合，`like` 中的 `\%` 和 `\_` 表示字面字符。详见 [字段与本地化 §5](FIELDS_AND_I18N.md)。

**基因字段的等级与百分比**

`animal:fertility`、`growth_rate`、`hunger_rate`、`immunity`、`litter_size`、`max_health`、`longevity` 的默认 `.value` 以及 `.a`、`.b`、`.partner_a`、`.partner_b` 使用独立的 `gene_number` 比较规则：

```sql
where animal:fertility >= 120%
where animal:fertility.a >= "A"
where animal:hunger_rate >= "a"
```

- 数字：仍比较所选成员的原始值；排序和裸字段真假判断也仍按原始值。
- 等级字符串：只接受单个 ASCII 字母 `A/B/C/S`，忽略大小写。先按当前物种的基因基础值、有利方向及 Item Details 1.0.1 的统一阈值把原始值分档，再按 `C < B < A < S` 比较。`> "A"` 只匹配 S 档，`>= "A"` 匹配 A、S 档；`= "A"` 匹配整个 A 档。饥饿速度原始值越低档位越好，但好等级仍是 S。
- 百分比：`p%` 表示阈值 `基础值 × p / 100`，再按原始值比较。例如繁殖力基础值 50，`animal:fertility >= 120%` 等价于原始值 `>= 60`；`animal:hunger_rate <= 90%` 等价于原始值 `<= 58.5`。方向不影响百分比阈值，阈值不取整。
- 基因字段上的其他字符串一律不匹配，包括 `!=` 和大小比较；`"56"` 这样的数字字符串不回退成数字。`in` 逐候选等值判断，非法候选不匹配。原子比较为假后，外层 `not` 仍按普通布尔逻辑取反。
- 字符串分档和基础值百分比只用于基因字段；`animal:health >= 80%`、`WATER >= 95%` 仍表示占当前总量的百分比。

直接写 `.value` 与 Item Details 显示的两份等位基因评级不是同一个输入；需要对照界面评级时用 `.a`、`.b`。基础值和方向在运行时从当前物种的 `AnimalSpecies.geneticBaseValues` 与 `HusbandryHelper.StatHigherIsBetter` 读取，不依赖 Item Details 是否安装。完整语义、配置和边界见[基因比较与配置设计](GENE_COMPARISON_DESIGN.md)。

### 5.1 `type`、`tag`、`feature` 成员

三者是集合语义，支持以下五种检查（`tag` 示例）：

```sql
where tag has STOLEN_TAG
where tag not has STOLEN_TAG
where tag has any (A, B)
where tag has all (A, B)
where tag has none (A, B)
```

`type`、`tag` 可作为聚合数据源，直接判断成员仍使用上述 `has` 系列语法；`type = FOOD`、`tag = A`、旧的 `type in (...)`、`tag in (...)` 以及 `type.X` 属性路径都会被加载期拒绝。只有 `feature` 保留 `feature = 状态` 的简写比较。`type` 是去重的类型名集合；`tag` 是启用标签键集合；`feature` 是当前可见特性类别集合。原生添加 TYPE 通常也会启用同名 TAG，但二者分别查询。容器内含查询仍写 `:has(...)`，不要与字段成员 `has` 混淆。

- `tag.X` 可按游戏存的整数、长整数、浮点、双精度、布尔、字符串比较；`tag.X.valueInt`、`tag.X.valueEnabled` 等显式属性直接读该记录字段。**标签记录不存在时所有显式/简写属性比较都为假（包括 `!=`），不补默认值**；记录存在但未启用时简写比较为假，显式属性（如 `valueEnabled=false`）仍可读。简写 `tag.X` 只扫描六个数据字段 `valueInt/valueLong/valueFloat/valueDouble/valueBool/valueString`，不含 `identifier`/`identifierName`/`valueEnabled`。标签同时有多个值时，简写比较是「任一有效值匹配」，`!=` 对整体等值取反，不对单个值取反；每个有效值按第 5 节规则比较。
- `feature has 类别` 及 `feature.类别 = 状态`、`feature.类别.属性` 按可见特性查询；也可省略类别写 `feature = 状态`、`feature in (…)`、`feature like/regexp …`。**省略类别时只检查可见且符合 `IsEditableLabelFeature` 的可编辑特性**（普通标签打印机的候选，如价格标签类），不保证覆盖破旧等不可编辑类别；要查任意可见类别请显式写 `feature.类别…`。类别/状态可写内部 ID 或文件声明语言下的译名；可见特性的原生显示文本和状态原始标识也可直接匹配，不受文件语言限制。可用属性为 `identifier`、`display`、`modValue`、`modValueDisplay`、`customValue`、`compareValue`。禁用/隐藏状态不参与，Condition 按揭露前后取当前状态。`feature`、属性名固定不翻译，类别和状态值按文件语言绑定；名称含空格时加引号。

```sql
take 5 max by value contraband from back:has(contraband) where value >= 200
take * from back where tag.CONTRABAND_LEVEL = 1
take * from back where feature has 破旧
take * from back where feature.破旧.modValue = -75
```

可用 `ProviderId:字段` 限定原始键或译名，例如 `world:天数`、`item:value`、`inventory:空余格数`、`part:水`。跨命名空间的裸名按注册顺序选择当前物品首个适用的提供器。比如 `age >= 2` 对老鼠读取动物年龄，对鱼读取鱼龄。选定后读取失败不切换提供器。排序遵循相同顺序，要求所有候选可排序且同型或都可转为数值。类型不兼容时请指定命名空间。排序也可写 `max by item:物品价值`。旧的 `storehand:字段` 不再支持。

### 物品专属条件

| 条件 | 含义 |
|---|---|
| `fish:fertilized = false` | 未受精的鱼卵，排除其他物品 |
| `animal:statuses has none (死亡, 患病)` | 适用且没有这两种状态 |
| `module:effects has 优质` | 任一效果槽有该效果 |
| `power:energy >= 50%` | 储能占比至少一半，分母非正时只可比较原量 |
| `recipe:ingredients.metal_ingot.count >= 2` | 金属锭需求总量至少为 2，省略 count 结果相同 |
| `recipe:ingredients.metal_ingot.in_uses = false` | 有该材料且按件计量 |
| `plant:traits.高产 >= 2` | 特性等级至少为 2，默认成员为 rank |

中文示例需要 zh 语言目录。完整字段和适用范围见[逐字段表](ITEM_FIELD_I18N.md)。排序支持根字段，例如 `max by age`，尚不支持点路径。

## 6. 事件

脚本公开 5 个语义事件（英文名为代码标准名，中文名来自随附别名配置），每个只接受 `before` / `after`：

| 标准名 | 中文示例 | `before` 原生边界 | `after` 原生边界 |
|---|---|---|---|
| `open_store` | 开店 | `OnShutterOpenedEarly`：开店流程开始，此时已置 OPEN | `OnShutterOpenedLate`：晨间流程完成，OPEN |
| `close_store` | 关店 | `OnShutterClosedEarly`：关店开始，仍 OPEN，在移除未拥有物品前 | `OnShutterClosedLate`：已进入 CLOSED；部分关店清理分支启动的 `WaitAndDo` 协程可能尚未结束 |
| `travel` | 出发 | `OnAfterhourArriveEarly`：仍在打烊店内，尚未离店/转移背包 | `OnAfterhourArriveLate`：已到目的地，目的地根可用 |
| `return` | 返回 | `OnAfterhourLeaveEarly`：仍在目的地，尚未离场/返店转移 | `OnAfterhourLeaveLate`：已回店，随行背包已收回 |
| `sleep` | 睡觉 | `OnGoingSleepEarly`：日终统计后、夜间服务和隔夜结算前 | `OnWakingUpLate`：起床及晨间报告完成，MORNING、已打烊 |

注意：`before open_store` 时游戏已经是 OPEN，不能用来要求 `open = false`；正常从地图出发时打开地图阶段就已执行离店清前台，`before travel` 只保证在真正离店和背包转移前，不保证前台物品仍在。`sleep` 两端独立触发、不保证成对出现。

调试事件 `test`（中文 `测试`）由 MOD 自派发，不是游戏钩子。`before test`、`after test`、`on test` 完全等价，每次只触发一次、只发给当前脚本，没有前后阶段和事件字段。脚本管理器的“测试”按钮触发它。

**键盘事件**（2026-12-24）：`on key` 在主键按下时执行一次，`after key` 在主键松开时执行一次，可单独绑定。长按不重复执行。禁止 `before key`。

```sql
on key "Ctrl+F6", key "Num1", test do
    take 后台 绷带 to 前台
end

after key "Ctrl+F6" when open = false do
    take 前台 绷带 to 后台
end
```

- 用引号包裹键名。主键写在最后，支持 A–Z、0–9、Num0–Num9、F1–F12、Space、Tab、Home、End。Ctrl、Shift、Alt 各最多一次，顺序不限，不区分左右、大小写，忽略各段首尾空格。
- 按主键时精确匹配修饰键。Ctrl+F6 不触发 F6。先松 Ctrl 再松 F6 仍触发 Ctrl+F6 的松开事件。先按 F6 再补 Ctrl 不会匹配 Ctrl+F6。每次执行时重新判断 `when`，按键没有地点字段。
- 同一块内重复绑定同一组合只执行一次。多个块绑定同一组合按正常脚本顺序执行。禁用时仅保留测试事件。管理器快捷键优先，脚本不会拦截游戏原本的按键行为。
- 失焦、打开脚本管理器或暂停菜单、输入框聚焦、游戏捕获改键、读档或重载脚本会取消待触发的松开事件。

除按键外，`on` 接下列 10 个白名单原生钩子（精确单个回调，只触发一次）或 `test`，`before`/`after` 接 5 个公开语义事件及 `test`。`on open_store` 等是错误。

```text
on shutter_opened_early     on shutter_opened_late
on shutter_closed_early     on shutter_closed_late
on afterhour_arrive_early   on afterhour_arrive_late
on afterhour_leave_early    on afterhour_leave_late
on going_sleep_early        on waking_up_late
```

`event.location` 只对四个旅行/返回钩子有值，为触发当刻的参数快照，值是内部地点 id：`dr_jackson`、`commissary`、`dumping_ground`，不是本地化显示名。`travel before/after` 是目的地；`return before/after` 是刚离开的外出地点。其他事件/钩子及 `test` 没有该字段；不支持的字段不命中、不误按空串放行，也不阻止其他块编译。

```sql
after travel when event.location = "dr_jackson" do
    take * from ground where not owned
end
```

已废弃并报迁移错误的旧公开事件/时机词：`init`、`very_before`、`very_after`；旧事件 `going_sleep`、`waking_up`、`shutter_opened`、`shutter_closed`、`afterhour_arrive`、`afterhour_leave` 等已从可接受事件移除（部分给替换提示）。不要从归档 v0.40 文档复制。

## 7. 选择名次、限量与搬运

### 7.1 排序与限量

数量和排序写在整组路径前。数量为 0 时选空，最大为 2147483647。各操作数独立计算，逗号分支合并后统一截取，不在单条分支、路径中间、`:has()` 或 `:not()` 内指定。特殊端点 `memory`、`faucet`、`drain` 不接受前缀。

```text
take 3 max by value A, B from 2 min by value 柜子 to 1 max by inventory:free 机器::storage::*
use 1 min by value A on 1 max by age B
pour faucet into 2 min by 水 瓶子
within 1 max by value 柜子 do
    pin 2 max by value * on
end
```

`from`、`within` 和搬运目标先对路径末端节点排序、限量，再使用选中节点的库存。选一个柜子可包含多页，选一个分页只使用该页。相同节点的不同落位或搜索关系保留为不同选择。`take A from 2 B where value > 100` 过滤 A，过滤 B 写 `from 2 B[value > 100]`。`within` 的范围在进入时计算一次。

数量限制候选数，失败不递补。`use` 允许多个来源作用于同一目标。`pour` 限制容器数，液体转移量仍由源余量和目标容量决定。


**语句分支 → 层级 → 父容器内 y → x → UID**，均升序；先处理写在前面的分支，每支内由外到内广度优先，同层跨父容器按各自局部行列先上后下、同行左到右，最后 UID 消歧。多格物品用锚点。栏、格子边界、虚拟根不加层级。

1. 搜索过滤得到候选，同一 UID 多次命中保留默认排序最靠前的匹配。
2. `max by 字段` 按字段降序、`min by 字段` 升序，物品字段不累加内容物。`inventory:free` 使用物品唯一的库存空间，无唯一空间时排在有值的候选之后。`world:day` 等世界字段对所有候选相同。主键相等时，场景搜索候选保持完整默认键升序，`max` 不反转平局；**读取暂存（`from memory` / `put`）并显式排序时，平局保持入队顺序**。
3. 排序后截取数量，不限量也按同一顺序处理。搬出、登记暂存及多物品动作共用。**读取暂存**且未指定排序时保持入队顺序。
4. 每件从第一个目标依次尝试；只有已直接位于该目标且满足显式落位才可直接完成。已在较后目标不妨碍尝试较前目标。禁止放入自身或后代。父容器先搬走时未入选内容物自然跟随；入选的子物品轮到时仍须独立取出落位。
5. 单目标放不下试下一目标。全部尝试仍失败/目标集合为空，按当前源物品 `overflow` 处理：`skip`（默认）继续下一件，`stop` 结束整个块。已满足或失败的仍占名次，不递补。已完成操作不回滚。

`overflow repeat [N]` 重复当前语句。每轮重新选择来源和目标、排序并应用数量限制，轮内按 `skip` 处理失败。整轮既无实际搬运也无暂存增减时立即继续下一句。已在目标位置的物品若从暂存移除，也算有进展。首名放不下时，限量 1 的语句会停下，不递补。仅在原本允许 `overflow` 的位置可用，包括显式 `to memory`。

上限 N 为正整数（1–2147483647），默认 1000，首轮计入。最后一轮仍有进展时记录警告并继续下一句，已完成操作保留。各轮同步执行，大上限可能造成卡顿。

```text
take 1 `rat` from back to inv overflow repeat
put 5 to back overflow repeat 9999
```

数量 N 对全部候选统一排名限量。`per` 为保留字，暂不支持。使用该关键字会导致整份脚本加载失败。请删除它以使用全局限额，同名物品用反引号引用。

### 7.2 动作契约

| 语句 | 行为 |
|---|---|
| `take …` / `take … to memory` | 按过滤、排序、限量登记暂存，物品留原地；重复 UID 只登记一次 |
| `take … to 目标` | 对固定名单逐件尝试放置，成功移动、失败留实际父空间 |
| `put … to 目标` | 从暂存读取并放置；成功出队，失败留待下次；可按 `where`/排序/限量筛选当前暂存 |
| `forget` | 清空暂存，不动库存 |
| `activate`/`toggle`/`pin` | 逐件预检后激活/切换/按 `on`/`off` 固定；不可执行项跳过并记录 |
| `unload` | 调用游戏卸载逻辑，保留已固定物品 |
| `use A on B` | 每个 A 按序找首个可用 B，找不到跳过该 A |
| `pour A into B` | 源剩余量与目标空余量较小者迁移，目标满试下一个，源空换源；成分按体积比例整体迁移，目标已有液体则叠加。`faucet` 只作来源，`drain` 只作目标；非搬运/倒液消费暂存时保留记录，物品被消耗才删除 |

当前 `faucet` 实现较简化：仅当 `RUSTWATER_TAP` 或 `GUTTERFLOW_TAP` 已解锁才供水；按目标容量空余调用 `AddLiquid`，回退路径只增加普通 `CURRENT_PART_WATER`。**不建模锈水/下水等级、每日纯度或水源成分差异**；未解锁时静默不操作。`drain` 走 `RemoveVolume+ZeroParts`，不是 `EmptyContainer`。同一物品倒入自身的校验只覆盖部分字面写法，其余情况运行期 `source == target` 跳过。

### 7.3 目标与落位

目标未写排序时按默认键升序，来源显式排序不改变目标次序。目标可以是多个独立路径/分支（按顺序尝试）。

- 缺省或 `:cell(auto)`：游戏原生寻位。
- `:cell(keep)`：尽量保持源位置/策略；`:cell(X Y [rot N] [flip])`：明确落位，`rot` 限顺时针 0/90/180/270，`flip` 水平翻转；不符合明确要求不能回退任意空格。
- `auto`/`keep` 仅目标可用，来源写是加载错误；指定旋转非法值也是加载错误。

执行时名单和目标身份固定，但每件重新读取实例、直接父空间、权限和空间；失效/不再可操作则跳过；放置失败必须保持物品可恢复。若父容器已移动而子物品无法独立落位，子物品留在父容器内。`overflow stop` 不回滚此前完成操作且结束整块。不按每帧配额截断名单。

**同步执行**：所有脚本在游戏主线程的原生回调内按序执行完毕才返回，不把剩余动作排到后续帧。原生回调只等待同步返回（静态 IL 与实机测试均支持；原探针记录见归档 `EVENT_FRAME_PROBE.md`）。

## 8. 诊断与迁移

### 从旧版迁移

| 旧写法或意图 | 现行规则 |
|---|---|
| `take 2 per 绷带 from 后台, 前台` | 若要总计最多两件，改为 `take 2 绷带 from 后台, 前台`。若要两处各取两件，分别对后台和前台写一条 `take 2`。 |
| `put 2 per to 前台`、`take 2 per from memory` | 两处都要删除 `per`。诊断码为 `parse.per_unsupported`。 |
| 物品内部 ID 为 per | 用反引号写成 `` `per` ``。字符串和注释中的文本不受影响。 |
| `broken > 1` 用来挑出损坏物品 | 改用 `broken` 或 `broken = true`。布尔值最大为 1。 |
| `value like "%"` | 数字不参与模式匹配。按实际意图改用数值条件，或去掉此筛选。 |

旧脚本中 `take from 后台` 改为 `take * from 后台`，单独的 `activate` 改为 `activate *`。`use` 与 `pour` 必须写出两侧。缺少必需操作数会阻止整个脚本文件加载。

### 加载诊断

加载诊断带文件、行列和出错子表达式。**运行时以文件为单位**：`ScriptRuntime.Reload` 只加载 `CompileResult.Success` 为真的文件，一个块有编译错误会使该脚本文件的全部块都不加载（编译器内部仍保留合法块信息供诊断/单测），不是只停用坏块。常见拒绝情况：缺少子级对象（`A >`）、重复 `from`、旧 `with`、未知伪类/字段/排序键、`:root` 不在路径开头、暂存下钻、来源写 `:cell(auto/keep)`、非法旋转、对 `faucet`/`drain` 错用端点等。运行期零命中/容器不可达通常静默跳过；执行日志主要只汇总 `taken/moved/failed/skipped` 计数，部分动词有逐项跳过日志，并没有按“未命中/不可操作/已满足/各类放置失败”统一逐条记原因。编译入口捕获语句异常后记录日志，结束该块本次执行，其余块继续。事件派发时，逃出入口的异常（如 `when` 求值抛错）由 `ScriptRuntime.RunOne` 捕获并把该块加入会话级禁用集合（重启/重新加载后清除）。脚本管理器“测试”在当前文件有编译错误时只弹错误、不触发事件。

从归档的 v0.41 迁移到统一选择器：

| 旧写法/意图 | 现写法 |
|---|---|
| `from 后台` 只搜表层 | 旧语义已变：默认递归。要表层写 `后台 > 绷带`；`from 后台 >` 等 |
| `from fridge chill` | `from fridge::chill`（空格现在是路径） |
| `from 背包 with free >= 4` | `from 背包[free>=4]`；`with` 移除 |
| `from backpack` 聚合所有背包 | 仅装备背包；全局写 `:root #BACKPACK_TAG` |
| `to 前台 cell 2 3 rot 90` | `to 前台:cell(2 3 rot 90)` |
| 旧作用域中目标仍全局 | 相对目标受 `within` 约束；全局目标写 `to :root …` |
| `take 后台 * to 前台` 整批表层 | 星号递归会摊开内容物；整批表层改 `take 后台 > * to 前台` |
| `has` / `with` 地址修饰词 | `:has(...)` / `[条件]` |
| `before/after` 六种时机词、旧事件名 | 见 §6；旧名报迁移错误，不提供兼容模式 |

旧脚本凡「仍能解析但语义变宽」的路径都要逐条检查。验证方式与当前测试结果见 [TESTING.md](TESTING.md)。
