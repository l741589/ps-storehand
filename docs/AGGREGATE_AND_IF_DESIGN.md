# 聚合表达式与 if 分支设计

> 实现说明。现行语法见 [脚本语言](SCRIPT_LANGUAGE.md)，字段契约见 [字段与本地化](FIELDS_AND_I18N.md)。分组和列表等假设字段只用于展示路径行为。

## 1. 使用方式

聚合器把一次查询的结果归纳成一个值。`when` 决定是否进入事件块，`if` 在执行到该语句时选择分支，`[]` 和 `where` 对每个候选分别判断。

```sql
after close_store when exists(绷带 from 后台) do
    if count(绷带 from 前台) = 0 then
        take 3 绷带 from 后台 to 前台
    elseif count(绷带 from 前台) < 3 then
        take 1 绷带 from 后台 to 前台
    else
        take 1 绷带 from 后台 to 前台 医疗箱:empty
    end
end
```

对象条件可以查询容器内容物，也可以展开当前对象的集合字段。

```sql
take 背包[count(>> 绷带) >= 3] from 后台
take 箱子[max(>> *.value) > .value] from 后台
take * from 后台 where count(feature) >= 2
```

第二句中，左侧的 `value` 属于内容物，右侧的 `.value` 属于箱子。第三句的 `where` 属于动作语句。聚合调用内部只用路径上的 `[cond]` 过滤。

## 2. 增量文法

沿用[现有文法](SCRIPT_LANGUAGE.md)中的 `stmt`、`path`、`rel`、`scopes`、`key`、`op`、`value` 等产生式。将 `ifStmt` 加入 `stmt`，扩展条件中的值表达式。聚合器名称由注册表解析。

```ebnf
ifStmt     = "if" cond "then" {stmt}
             {"elseif" cond "then" {stmt}}
             ["else" {stmt}] "end" ;

cond       = andExpr {"or" andExpr} ;
andExpr    = unary {("and" | ",") unary} ;
unary      = "not" unary | "(" cond ")" | predicate ;
predicate  = subject [op rhs | ("like" | "regexp") STRING | "in" list]
           | field (["not"] "has" key
                   | "has" ("any" | "all" | "none") "(" key {"," key} ")") ;
subject    = fieldRef | aggregateCall ;
rhs        = value | fieldRef | aggregateCall ;
fieldRef   = ["."] field ;

aggregateCall = NAME "(" sequence ")" ;
sequence      = fieldSequence | relativeSequence | scopedSequence ;
fieldSequence = ["."] fieldHead {fieldStep | expansion} ;
fieldHead     = [NAME ":"] NAME ;
fieldStep     = "." ([NAME ":"] NAME | STRING) ;
expansion     = "[" [cond] "]" ;
relativeSequence = relativeBranch {"," relativeBranch} ;
relativeBranch   = rel node {link node} [projection] ;
scopedSequence   = projectedPath {"," projectedPath} "from" (scopes | "memory") ;
projectedPath    = path [projection] ;
projection       = fieldStep {fieldStep | expansion} ;
```

- 每个 `if` 只消耗一个 `end`。`then` 引出分支体，`elseif`、`else` 和 `end` 只结束同一嵌套层的分支。事件块和 `within` 保持 `do … end`。
- `relativeBranch` 必须以一个关系符起始，禁止重复关系和绝对根。下钻后的路径仍支持原有面板、伪类及后代关系。字段投影紧贴末端节点。
- 在调用参数顶层查找 `from`，忽略引号、嵌套括号和方括号内的内容。有 `from` 时按物品查询解析。否则每个内容物分支须以 `>` 或 `>>` 起始，其余按字段路径解析。例如 `count(绷带)` 查找名为“绷带”的字段，`count(>> 绷带)` 才查询内容物。
- 聚合内部不支持 `where`、排序、限量和路径分组。并集各分支独立过滤，例如 `count(绷带[value > 100], 药品[value > 100] from 后台)`。普通动作的 `where` 和原有选择器语法保持不变。
- 聚合器接收一维序列。若整条路径返回单个可枚举集合值，绑定器在聚合入口补一次枚举。已有序列直接传入，普通标量不能作为聚合数据源。详见第 3 节。

### 字段与字面量

条件左侧默认引用字段。右侧单个裸标识符先按当前作用域查找字段定义，找不到时按原有标识符字面量处理。此规则只适用于普通比较右值。布尔、数字、百分比、体积和引号字符串保留字面量语义。成员键、列表和模式仍用已有规则。

| 示例 | 绑定结果 |
|---|---|
| `value > base_value` | 优先比较两个字段 |
| `value > .base_value` | 强制字段，拼写错误时加载失败 |
| `value > item:base_value`、`value > .item:base_value` | 指定 Provider，点号只能放在命名空间之前 |
| `name = "value"` | 固定为字符串，沿用已有值目录绑定 |

带前导点、命名空间或多段路径时禁止回退。字段歧义、类型不兼容、运行时不适用或缺值都不触发回退。非标识符文本仍需引号。新增字段或译名可能改变旧脚本裸右值的含义，迁移时建议为字符串加引号。

## 3. 路径与作用域

| 路径 | 含义 |
|---|---|
| `list` | 集合值本身 |
| `list.value` | 读取集合自身的成员，不自动展开 |
| `list[]` | 枚举全部成员 |
| `list[enabled]` | 枚举成员，只保留条件成立的成员 |
| `list[].value` | 枚举后逐成员读取字段 |
| `groups[enabled].items[amount > 3].value` | 两层分别展开、过滤，再投影 |
| `> 绷带`、`>> 绷带` | 当前候选的直接内容物、任意深度内容物 |
| `>> *[value > 0].value` | 先过滤物品，再投影价值 |
| `*.value from 后台` | 在指定空间查询物品并投影 |
| `* from memory` | 只读查询暂存，沿用平面选择限制 |

`list`、`groups` 等为假设字段。物品节点上的 `[cond]` 只过滤该节点，空括号 `[]` 仅用于集合字段。每层条件以该层成员或物品为接收者，离开后恢复外层接收者。标量成员用 `it` 引用自身。已有按键路径如 `recipe:ingredients.metal_ingot.count` 继续逐段读取，不自动展开。

```sql
count(feature[])
sum(recipe:ingredients[count > 3].count)
sum(groups[enabled].items[amount > 3].value)
avg(*[value > 0].value from 后台)
max(>> 背包[free > 0].inventory:free)
```

### 集合展开与聚合入口

绑定器分别记录路径结果的基数（单值或序列）和元素类型。集合也可以作为一个值，因此单个集合与由多个集合值组成的序列具有不同的展开规则。

| 操作 | 输入为单值 | 输入为序列 |
|---|---|---|
| `.field` | 读取字段（Get） | 逐元素读取字段（Map），保留集合值 |
| `[]` | 枚举集合成员 | 逐元素枚举集合并依次拼接（FlatMap） |
| `[cond]`（集合字段） | 枚举并过滤成员 | 逐集合过滤成员，再依次拼接（FlatMap） |

每个 `[]` 或集合字段上的 `[cond]` 只展开一层。多层展开始终产生一维序列，不构造多维数组，也不保留分组边界。外层按分组枚举顺序、内层按成员枚举顺序输出。空集合展开后贡献零个元素。实现可以惰性枚举，无需复制集合。

只有整条路径返回单个集合值时，才可省略聚合输入末尾的 `[]`。例如 `count(feature)` 与 `count(feature[])` 等价。该规则只在聚合入口应用一次，不影响路径中间的字段访问。若要读取每个成员的字段，仍需写 `list[].value` 或 `list[cond].value`。

假设 `groups` 有两个分组，各自的 `items` 为 `[1, 2, 3]` 和 `[4, 5]`。

| 表达式 | 计数对象 | 结果 |
|---|---|---:|
| `count(groups)` | 聚合入口枚举分组 | 2 |
| `count(groups[])` | 显式枚举分组 | 2 |
| `count(groups[].items)` | 每组的集合值，即使集合为空也计一次 | 2 |
| `count(groups[].items[])` | 依次展开得到 1、2、3、4、5 | 5 |
| `count(groups[].items[it > 2])` | 过滤后依次得到 3、4、5 | 3 |

### 查询范围与作用域

物品查询沿用可达性和 `within` 的范围规则，每个物品路径分支内部按 UID 去重。分支间按输出类型合并，物品按 UID 去重，投影出的标量直接拼接，详见第 8 节。集合按 Provider 声明的成员粒度枚举，不对投影结果去重。

| 能力 | 触发器 `when` | 语句 `if` | 物品 `[]` / `where` |
|---|:---:|:---:|:---:|
| 世界字段、显式空间查询 | ✓ | ✓ | ✓ |
| 事件字段 | ✓ | ✓ | 沿用现有限制 |
| 当前物品字段、相对内容物查询 | — | — | ✓ |
| `memory` | — | ✓ | 仅在语句执行阶段 |

例如 `when exists(背包[count(>> 绷带) > 0] from 后台)` 合法。内层查询以背包为起点。嵌套不能绕过事件触发阶段对暂存的限制。

## 4. 与已有判定的关系

| 已有写法 | 对应聚合写法 |
|---|---|
| `医疗箱:has(绷带)` | `医疗箱[exists(>> 绷带)]` |
| `医疗箱:has(> 绷带 >= 3)` | `医疗箱[count(> 绷带) >= 3]` |
| `背包:has(医疗箱:has(绷带))` | `背包[exists(>> 医疗箱:has(绷带))]` |

保留 `:has` 原有的省略关系写法和诊断。两种形式共用内部空间解析、面板范围、路径遍历和去重。没有内部空间时，连 `:has(* = 0)` 也不匹配。应在判断零命中前识别数据源是否可用。

`feature has A` 继续按键查询。只有枚举粒度、可见性和键比较一致时，才能用集合聚合代替已有成员谓词。

## 5. Provider 与比较表达式

字段投影沿用 [Provider.Get](../src/Storehand.Core/Fields/Provider.cs)。通过字段绑定取得 `BoundMember`，运行时调用 `Read(receiver, context)`。集合 Provider 另行声明可选的枚举能力，包括成员 Kind、枚举顺序和枚举委托。只支持按键查询的类型不能据此推断可枚举。

字面量、字段和聚合结果统一作为单值表达式。解析时确定运算符和结构，绑定时解析字段、候选类型与值目录，编译时选择比较器。运行时读取实际值并按已绑定的类型分派。保留字面量的常量优化和特殊语义，例如基因等级和百分比。动态右值需要双值比较器，不能将运行时值转为文本再解析。首版仅六种普通比较运算符开放表达式右值。

## 6. 聚合器注册与结果类型

`AggregateRegistry` 按名称注册输入能力、结果类型推导、空集行为和求值状态工厂。路径负责查询、展开、过滤和投影。聚合器只消费序列，无需单独声明投影参数。绑定时保留终端字段定义，供排序能力和特殊比较校验使用。

| 名称 | 元素要求 | 结果 | 有效空集 |
|---|---|---|---|
| `exists` | 任意 | Boolean | false |
| `count` | 任意 | Number | 0 |
| `sum` | AsNumber | Number | 0 |
| `avg` | AsNumber | Number | 缺失 |
| `max`、`min` | Sortable | 胜出字段值 | 缺失 |

`exists` 命中即可结束。其他内置项可一次遍历完成。跳过缺失的投影值，`avg` 的分母只计有效值。全部投影缺失时按有效空集处理。合法空间查询无命中（含场景根不可达）按有效空集处理。接收者缺少所需能力（如普通物品没有内部空间）或集合字段缺失时，所有聚合均返回缺失，直接比较包括 `!=` 都不匹配。`not` 仍对判定结果取反，不能据此推断数据源存在。

### 极值与排序的一致性

`max` 和 `min` 必须覆盖所有可排序字段。抽取 [CompileSort](../src/Storehand.Game/Exec/BlockCompiler.cs) 的绑定和比较逻辑，统一处理以下规则。

- 尊重字段的 Sortable 覆盖设置、复合值默认成员和跨 Provider 适用顺序。同型按 `CompareSame`，异型沿用排序的数值兼容规则。不兼容时提示限定 Provider。
- 区分比较键和返回值。按首选语言标签排序的字符串返回对应原值，复合字段按默认投影返回标量。保留胜出值的 Kind 和比较所需元数据，避免丢失基因、成分等特殊语义。
- 跳过缺失值，平局保留枚举顺序中的首个有效值。无需对全部候选排序。异型候选在编译期校验全部可能类型，运行期按胜出值的实际类型分派比较。

## 7. 编译、执行与验收

Core 负责 AST、名称绑定契约、类型和作用域诊断。游戏层提供空间枚举、事件和执行上下文，复用现有委托编译方式。加载期检查未知聚合器、误作数据源的普通标量、不可枚举集合、不可排序字段、无效比较以及越界的接收者。错误定位到相应名称或子表达式。

`when` 在根重建后、语句执行前求值。聚合只读，不能移动物品、改变暂存或覆盖外层查询范围。`if` 按书写顺序求值，只执行首个成立的分支，均不成立时执行可选的 `else`。逻辑运算短路。嵌套分支共享块内暂存，沿用已有停止和异常传播规则。每次求值重新读取库存，编译委托不缓存跨次查询结果。

回归覆盖范围见[测试记录](TESTING.md)。

1. **注册与解析**。用测试聚合器验证新增名称无需改解析器。覆盖同名物品、限定字段、旧字面量、嵌套括号、逗号及错误行列。
2. **查询与集合**。对照 `:has` 测试空容器、非容器、子级、跨面板、嵌套和重复路径。验证集合过滤、译名及缺失集合。按第 3 节示例核对五种计数，再将第二组改为空集合，预期结果依次为 2、2、2、3、1。
3. **投影与极值**。与同范围 `1 max/min by` 的首个有效结果对照，覆盖字符串、复合值、混合 Provider、平局、全部缺失及不可排序字段。
4. **控制流**。验证 `when` 与嵌套查询的权限、分支短路、嵌套 `end`、暂存共享，以及搬运前后同一条件结果的变化。

## 8. 边界规则与验收案例

### 8.1 按分支输出合并

[PathQuery.cs](../src/Storehand.Game/Exec/PathQuery.cs) 的 `SelectItems` 目前跨路径按物品 UID 去重，`:has` 统计不同 UID。`Walk` 的库存访问记录只在单次遍历内生效。地址排序或限量另有按面板、格子和关系等信息合并的规则。这些操作都不对投影出的数值去重。

聚合查询先在每个分支内选取物品，再执行该分支的投影，最后合并输出。输出仍为物品时沿用 UID 去重。输出为标量时按分支顺序拼接，保留每次出现的值，不再使用来源 UID。实现时不能先把所有投影分支交给同一次 `SelectItems`。暂存查询也要保留分支信息。

假设后台只有一件绷带，`value = 100`，`base_value = 60`。

| 表达式 | 合并后的输入 | 结果 |
|---|---|---:|
| `count(绷带, * from 后台)` | 同一件物品 | 1 |
| `sum(绷带.value, *.base_value from 后台)` | 100、60 | 160 |
| `sum(绷带.value, *.value from 后台)` | 100、100 | 200 |
| `count(绷带.value, *.value from 后台)` | 两次数值投影 | 2 |

### 8.2 同名字段沿用单值绑定规则

字段名解析与集合枚举分开处理。聚合复用 [ScriptBinder.ResolveKey](../src/Storehand.Game/Scripts/ScriptBinder.cs) 和 [CondEvaluator](../src/Storehand.Game/Exec/CondEvaluator.cs) 的单值选择顺序。

- 裸名命中多个不同 Provider，各自只有一个匹配时，按注册顺序选择当前接收者上首个适用的定义。选中后读取失败不再尝试后续定义，也不合并多个 Provider 的结果。
- 同一 Provider 内有多个匹配等单值绑定会报歧义的情况，聚合也在加载时报错。可用限定名或原始键消歧。
- 字段选定后才按其 Provider 的枚举契约产生集合成员。`feature` 按暴露的 feature 键枚举。用于匹配同一成员的多个显示文本、译名和标识符不增加计数。

例如测试用 Provider A、B 依次注册同名字段 `score`，同一件物品上两者都适用，分别返回 10、20。若后台只有这件物品，`score = 10` 成立，`sum(*.score from 后台)` 返回 10，显式指定 `sum(*.B:score from 后台)` 返回 20。若 A 不适用则裸名取 B。若 A 适用但缺值，则按缺失投影处理。

### 8.3 合法空间查询无命中即为空集

沿用 [Selector.Root](../src/Storehand.Game/Select/Selector.cs) 和 [PathQuery.Query](../src/Storehand.Game/Exec/PathQuery.cs) 的可达范围。聚合只统计当前能查到的对象。合法根在当前场景不可达时没有命中，无需为聚合增加场景判断。未知根仍按原有绑定规则诊断。

根据[场景可达根](GAME_FACTS.md)，店内开门时可以访问 `back`，外出到配给站时无法访问。以下各列均查询 `绷带 from back`。

| 场景 | `count` | `exists` | `count(...) = 0` |
|---|---:|---|---|
| 店内，后台没有绷带 | 0 | false | 成立 |
| 店内，后台有两件绷带 | 2 | true | 不成立 |
| 配给站，后台不可达 | 0 | false | 成立 |

因此零命中只能说明当前查不到绷带，不能证明不可达的后台确实没有库存。对照第 4 节，普通物品没有内部空间时，相对查询缺少接收者能力，不能用 `count(>> *) = 0` 将它当作空容器。
