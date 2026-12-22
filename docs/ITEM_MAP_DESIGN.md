# Provider 重构设计：Kind、Map 与求值

本页记录已议定的重构方向，现有四个 Provider 已迁移到 Kind 注册、路径绑定、Map 查询和 PercentValue。本文的物品专属字段、右侧字段引用与点路径排序仍未实现，取代早期“Set 附加按键读取接口”的方案。统一 tag、feature、配方和植物的路径求值协议。现有行为以[字段文档](FIELDS_AND_I18N.md)与源码为准。

## 重构结论

- `FieldValue` 只存储 `Kind`、`NumberValue` 和 `Receiver`。整数、浮点数和布尔值内联存储，布尔值使用 0 或 1。字符串、集合、百分比及游戏对象共用引用槽。数值转换由主 Provider 的 `AsNumber` 决定。
- `Provider<T>` 负责引用类型的强类型读取、转换和比较。可排序引用类型继承 `OrderedProvider<T>`。集合直接复用原集合引用，`PercentProvider.Create` 每次分配一个不可变的 `PercentValue`。新增复合类型无需改动 `FieldValue`。

- Kind 用稳定字符串注册，主 Provider 和扩展 Provider 共用基类，原 Scope 已由接收者 Kind 取代。ProviderId 保留为脚本命名空间。字段按接收者、命名空间和字段名唯一注册，同一个命名空间可以由多组 JSON 和 C# Provider 提供。
- Get 绑定成员并返回读取器，Has 判断单键，Compare 处理终点谓词，AsNumber、AsBool、AsString 提供转换。可排序类型额外实现 CompareSame。能力从已注册操作推导，编译期诊断不支持的操作，运行时用 Try 表示实例缺失。
- tag、feature 和领域 Map 共享逐段求值，保留各自的键目录、可见性、多值和默认比较规则。PartValue 泛化为 PercentValue，脚本保留 part 命名空间。
- 显式右侧字段引用和点路径排序是后续扩展，语法尚未确定。配置契约见 [JSON Provider 设计](JSON_PROVIDER_DESIGN.md)，物品实现分批记录在 [TODO-04](TODO.md#todo-04)。

## 脚本接口

| 条件示例 | 含义 |
|---|---|
| `recipe:ingredients has 金属锭` | 存在有效的金属锭材料行 |
| `recipe:ingredients has all (金属锭, 废金属)` | 两种材料均为必需 |
| `recipe:ingredients has none (金属锭, 废金属)` | 适用的配方不需要这两种材料 |
| `recipe:ingredients.金属锭 >= 2` | 比较金属锭总需求量，默认成员是 count |
| `recipe:ingredients.metal_ingot.count >= 2` | 显式指定原生 ID 和数量成员 |
| `recipe:ingredients.金属锭.in_uses = false` | 有此项且按件数计量 |
| `plant:traits has 高产` | 高产特性等级为正 |
| `plant:traits.高产 >= 2` | 默认按等级比较，等价于 `plant:traits.bountiful.rank >= 2` |
| `item:parts.水 >= 50%` | 可选扩展，按成分占比比较，保留原有 `part:水` |

中文依赖脚本语言与对应目录。键可用原始 ID、译名、引号字符串，例如 `recipe:ingredients."Metal Ingot".count` 由相应语言目录解析。成员名固定英文，路径长度由成员的返回类型决定。普通 Map 没有键时只允许 has、not has、has any、has all、has none。普通 Map 本身不与数字比较，不定义遍历值、通配键或按值量化。

## 候选字段与类型

| 字段 | 中文短名与建议资源 | 键目录 | 默认成员 | 具名成员 |
|---|---|---|---|---|
| recipe:ingredients | 配方材料，`recipe.fields.zh.properties#ingredients` | 现有 item 物品 ID 目录 | count | count Int，in_uses Bool |
| plant:traits | 植物特性，`plant.fields.zh.properties#traits` | 新建 plant/trait，与 DNA 特性共用 | rank | rank Int |
| item:parts（可选） | 所含成分，`item.fields.zh.properties#parts` | 复用 part 的已注册键与译名 | amount | amount Percent，依赖 PercentValue 方案 |

采用 Map 后，ingredients 的键集合替代规划的 ingredient_ids，无需单独的 ingredient_counts 集合。原始下标字段可保留用于核对明细。plant:traits 直接升级原规划的同名 Set；trait_<id> 无需逐个注册。已有 part:成分 支持数值和比例比较及排序，只有需要成分组合查询时才值得加 item:parts。module:effects、gunmod:slot 及状态集合继续用 Set。

### 领域读取

- 配方先检查物品适用性。遍历启用的原始材料行，以 REQUIRED_ITEM_TYPE_COUNT_TAG 为界，同下标读取 REQUIRED_ITEM_ID_n、REQUIRED_ITEM_COUNT_n 和 REQUIRED_ITEM_IN_USES_n。遵循原生 GetAdditionalRequiredItems 的过滤规则，忽略空 ID 或数量非正的行。按 ID 查计量可参考 IsRequiredItemCountedInUses，判断重复行冲突须保留逐行标志。未要求额外材料的适用配方返回空键集。
- 原生材料为列表。现有 17 张芯片的 26 行未见同配方重复 ID，原生写入未强制唯一。建议同 ID 同单位用受检加法求和；数量溢出时 count 不可读。若同 ID 混合计量，键仍存在，count 与 in_uses 均不可读，避免把件数与使用次数相加。此为脚本聚合约定，不能据此推断游戏扣料算法。
- 植物用 PlantGeneticsHelper.GetTraits 的正等级已注册特性作为键。按 ID 查询可以调用 GetTraitRank，仅正等级返回值。样本 94 件物品共 451 条正等级记录。
- 成分只收录 Amount > 0 的已注册键，按键取值返回同一成分的 PercentValue。未含水的容器不匹配 `item:parts.水 = 0`，已有 `part:水 = 0` 保持原语义。两种接口的差异需在启用前确认。

### 边界规则

| 情况 | has K | not has K | 对 K 的直接比较（含 !=） |
|---|---|---|---|
| 字段不适用或状态不可用 | 假 | 假 | 假 |
| 适用，键不存在 | 假 | 真 | 假 |
| 键存在，指定成员不可读 | 真 | 假 | 假 |
| 键和成员可读 | 真 | 假 | 按成员类型比较 |

空集合面对非空候选时 has none 为真。外层 not 仍按布尔逻辑取反。字段和成员由静态定义校验，未知成员报编译错误。键沿用语言原始 ID 优先策略，未识别的字符串按原文查找。成员筛选和集合成员检查使用同一个键目录，不能让一种写法解析中文而另一种只接受 ID。

## 类型与 Provider

**Kind 表示接收者类型，ProviderId 表示命名空间。** 一次字段访问的静态签名是 (接收者 Kind, ProviderId, 字段名) → 结果 Kind。比如 animal:health 和 fish:health 的接收者都是 item，命名空间分别为 animal 和 fish。两者可以返回不同类型。FieldPath.Namespace 存放 ProviderId，BoundKind 对应根接收者。事件可作为 event 根，保留可用事件和场景检查。

| 概念 | 建议表示 | 约束 |
|---|---|---|
| Kind | 对外用稳定字符串，如 item、int、percent、game.tag_entry | 内置名保留，自定义名带命名空间。加载时解析为 KindId 或描述符引用，未知或重复定义报错 |
| 类型行为 | 每个 Kind 一个语义处理器 | 定义可用成员、动态键、默认比较、集合能力、排序能力，可复用通用实现 |
| 字段提供器 | 同一接收者允许多个 Provider 贡献字段 | 保留同名 JSON 与 C# 分组，重复完整字段键拒绝。类型行为由唯一处理器负责，避免按注册顺序重写 Compare |
| 值存储 | 有限的内部存储类别，如整数、浮点、文本、原生引用、复合数值 | 可保留内部枚举。新增业务类型无需修改公共枚举。Core 不引用 GameItem 等游戏类型 |
| Map | 一类共享行为，有键目录、元素 Kind、按键查询与成员判定 | TagMap、FeatureMap、IngredientMap 可各有自己的 Kind 和默认比较。无需构造完整字典 |

JSON 的 kind 是配置声明。int、string 等可直接指向同名类型。double 与 float 的来源槽不同，enabled 与 bool 也不同，加载时分别编译成读取器和结果 Kind。避免让游戏值槽名支配脚本比较规则。任意自定义 Kind 须先注册读取方式，不能靠配置字符串推断游戏成员。

### 操作协议

**按 Kind 注册可选操作，绑定时检查支持，执行时用 Try 表达数据缺失。** 能力属于接收者类型或特定字段，不由每个提供该类型的字段 Provider 重复实现。Int、String、Percent 等也有自己的类型处理器。脚本里的操作不需要为每个处理器生成一套固定方法。

| 操作 | 实现位置 | 约定 |
|---|---|---|
| Get | 类型提供静态字段表或动态键解析器 | 一次解析返回结果 Kind 与读取函数，读取函数接收当前实例 |
| Has | 可选的单键判断 | 由求值器组合 any、all、none。禁用标签可 Get 到而 Has 为假 |
| AsNumber | 可选转换 | 返回保留整数或浮点类别的数值。AsFloat 由此派生 |
| AsBool | 可选转换 | 兼作裸谓词判断，不再另设 IsTrue |
| AsString | 可选转换 | 只输出单个语义文本。多值由现有候选枚举逐个转换 |
| Compare | 默认标量比较器，特殊类型可覆盖 | 接收操作符和右值，返回谓词结果，允许不可用 |
| CompareSame | 可选的同类型三向比较器 | 定义有效值之间的默认顺序。注册即声明类型具备排序能力，默认同型条件比较也复用它 |

#### 能力与失败

- 把可选操作放在绑定期可见的类型描述符中。未提供且无默认实现的操作即不支持。若管理器要列出能力，可从描述符生成只读 Flags 掩码，不手工维护第二份声明。掩码只能表示粗粒度能力，不足以判断具体键、比较操作符和左右类型组合。
- 已知不支持在编译期定位到脚本，例如 int has X、未知固定成员、字段未开放排序或类型未注册 CompareSame。已支持但当前实例无数据用 Try 返回失败，例如配方没有金属锭。Try 成功且结果 false、0 或空串都是有效值。读取失败时所有直接谓词均为假，含 != 和 not has。外层 not 仍取反。
- 不用异常试探能力或选择下一条路线。重复注册、处理器返回错误 Kind 属于实现错误，可抛异常并在注册或执行边界记录。字符串不能解析为数字是数据不匹配，当前规则是仅 != 成立，有别于缺失。区分这两种结果，不能用失败后默认返回 0 的转换掩盖它们。

#### Get 的一个入口与两个阶段

建议只公开一个字段解析入口。静态字段直接返回已注册的描述，动态键生成针对该键的描述。下面是职责示意：

```csharp
bool TryBindGet(in BindContext context, string segment, out BoundGetter getter);
// BoundGetter 包含 ResultKind、所需的目录信息，以及以下读取委托
delegate bool ReadValue(in EvalContext context, in Value receiver, out Value result);
```

编译时没有当前物品。绑定 recipe:ingredients.金属锭.count 时先把“金属锭”解析为 metal_ingot，得知该键返回 IngredientEntry，随后验证 count 是 Int。拼成 coutn 时即使库存为空也能报错。运行时复用已绑定读取器，逐张芯片读取，金属锭可能不存在。动态键无需在编译时枚举当前实例的所有键。基础类型同样可注册 Get，也可没有成员。无需再为“结构”和“值”设计两套 Provider。

#### 转换与通用比较

- 类型只声明自己的转换。通用数值比较取左右 AsNumber，双方都是整数时按 long 比较，避免 9007199254740993 与 9007199254740992 经 double 转换后误判相等。浮点比较才转 double。两个字符串按序数比较，布尔参与数值比较用 0、1。AsBool 不用于替代数值比较。
- 完整 Percent 的默认 AsNumber 返回 Amount，百分数字面量的 AsNumber 返回百分号前的数。Percent 左侧与百分数字面量或完整 Percent 的特殊组合优先于通用转换。普通数字在左、完整 Percent 在右时取对方 Amount，与反向比较一致。与百分数字面量比较时若分母非正，直接判不可用。两个完整 Percent 按 CompareSame 比较，分母非正时仍有确定顺序。
- AsBool 默认规则为布尔原值、数字非零、非空字符串、非空集合、Percent 原量非零。标签和特性沿用候选逐项判真；无候选时没有真值匹配。字符串 "false" 非空，因此裸谓词为真。
- like 与 regexp 由公共求值器执行，保留现有通配符、正则超时和大小写规则。单值取 AsString，集合或多值按候选逐个匹配，任一成功即可。不能把多个成员拼成一个字符串，也不能用调试 ToString 自动开放数字的模式匹配。首版不提供可重写的 MatchText。

#### 条件比较与排序

**由 Kind 提供可选的 CompareSame(left, right) → int。** 输入为同一 Kind 的两个有效值，返回负数、零、正数分别表示小于、并列、大于。比较器本身定义顺序，不能只返回自身作为排序键。整数按整数比较，字符串按序数比较，复合类型可组合已有比较器或自行比较，不要求拆成下层字段。

类型 Provider 的 Sortable 是只读计算属性。委托方案用 `CompareSame != null`，接口方案用 `this is IComparableKind`，实现时二选一。无需另存布尔状态。FieldDefinition.Sortable 使用 bool?，默认 null。

| 字段声明 | 类型有 CompareSame | 类型无 CompareSame |
|---|---|---|
| null 或省略 | 可排序 | 不可排序 |
| true | 可排序 | 拒绝注册 |
| false | 不可排序 | 不可排序 |

注册时先检查 `definition.Sortable == true && !resultKind.Sortable`，命中则报告字段和结果 Kind。否则计算 `EffectiveSortable = definition.Sortable ?? resultKind.Sortable`。这里检查字段的结果类型，例如 animal:health 查 percent 的比较器。脚本绑定、执行器和菜单共用解析后的结果。迁移时明确禁止排序的字段显式写 false，例如 item:depth。关闭字段排序不影响条件比较。

- 绑定 max/min by 时拒绝未开放排序的字段。
- 条件 Compare(left, op, right) 在同型有序值上默认只调用一次 CompareSame，并将结果与零比较。异型转换、多值及特殊谓词由 Compare 处理。执行器不通过两次询问 < 和 > 猜测平局。同型有序值的条件比较与排序共享同一顺序。
- CompareSame 必须覆盖所有有效同型值。实现者保证自比较为零、交换参数符号相反、顺序传递、并列者与第三者比较结果同号。不能依赖变化的游戏状态。用成对及三元组测试验证。缺失不交给比较器，零分母但有原量的 Percent 是有效值。
- 执行器每项只读一次。名称和目录字段若以本地化文本排序，先按本轮语言生成文本，再调用字符串比较器。缺失在两个方向都排后。降序交换有效值参数，平局按原始位置升序。投影属于字段特例或优化，不能代替比较器。

**验收例**：60/120 与 50/50 比较时，前者原量更大，同型比较和降序排序都把前者排在前面。与 75% 比较时，前者不满足下限，后者满足。另覆盖上表六种注册组合、稳定平局和缺失值在两个方向都排后。

## 多层 Get 与终点语义

将 Name、Key、Member 的固定深度改为按段保存的路径。首段支持 ProviderId:字段，后续每个点执行一次 Get。引号内的点保留在键名里。Map 层按键目录解析，记录层按成员表解析，不尝试“找不到成员再猜键”。集合遇到后续 Get 时只允许声明过的逐项投影，不隐式遍历任意集合。

| 路径终点 | Has 或默认比较 | 再取一层 |
|---|---|---|
| tag | Has 只看启用标签，禁止 tag = X | 按原始标签键或译名取 TagEntry，存在但禁用仍可取得 |
| tag.X | 仅启用时按现行 TagValues 产生候选 | valueEnabled、valueBool、valueInt、valueLong、valueFloat、valueDouble、valueString 读取指定槽，零、false、空串均保留 |
| feature | Has 看全部可见类别；直接比较仅看可见且可编辑标签的特性 | 按类别取得所有可见匹配项，禁止只选第一项 |
| feature.X | 有状态时匹配状态 ID、译名与原文；无状态时取基础显示 | identifier、display、modValue、modValueDisplay、customValue、compareValue 作用于当前状态。无状态不产生成员值 |
| recipe:ingredients | Has 仅看有效材料 ID | 按 ID 取 IngredientEntry |
| recipe:ingredients.金属锭 | 默认比较 count | count 或 in_uses 返回单值 |
| plant:traits.高产 | 默认比较 rank | rank 返回 Int |
| item:parts.水 | 默认按 Percent 规则比较 | amount、total、percentage 可显式访问，百分比未定义时 percentage 缺失 |

**完整示例**：建议允许 `item:parts.水.percentage >= 50`。从 item 读取 parts 取得成分 Map，按“水”取 Percent，再取 percentage 得到数值 50 表示 50%。若停在 `item:parts.水 >= 50%`，由 Percent.Compare 选择占比；若停在 `item:parts has 水`，只检查键。默认比较不能改变下一层的接收者。

### 多值与缺省比较

- tag.X 的原有缺省候选由所有非默认槽组成。启用且六个槽均为默认值时，候选为整数 0、布尔 false、空串。未启用时无候选。显式槽访问无需启用。禁止按右值类型先丢弃其他槽。
- feature.X 必须保留 ItemQuery.Visible 的规则。水质通过 customValue 和 waterId 解析状态，同时保留原始 ID。显式 identifier 只读原始状态 ID，display 沿用译名和显示文本。无类别时不能扩大为所有可见状态。
- 由共用的多值处理器惰性投影，保留各条目间的对应关系。=、大小比较、in、like、regexp 任一候选满足即成立。!= 要有至少一个候选且所有候选都不相等。候选为空时全部直接比较为假。禁止把多值 != 写成“有任一不相等”。
- 普通 Set 可实现 Has 而不实现 Get。普通 Map 默认只提供 Has 与 Get。feature 单独开放根比较，tag 禁止根比较。现有字符串集合的模式匹配能力按类型显式声明。

## Percent 与右值

当前 Parser.ParseValue 只读字面量。50% 只含百分数，不携带 Amount 和 Total。建议增加 percent_literal 类型区分比例字面量与完整 percent 字段，保留数值字段原有百分数字面量语义。若需要字段互比，新增显式右值路径，例如 `$(power:energy)`，括号里只接受字段路径，使用同一个求值上下文。此语法待定，当前不能执行。普通裸 ID 和中文译名仍按字面量绑定。

| 左值 | 右值 | 拟议规则 |
|---|---|---|
| Percent | 数字、体积 | 以 Amount 比较，体积按现行单位换算 |
| Percent | 50% | 用 Percentage 比较 50，分母非正时所有直接比较均为假 |
| Percent | Percent | 复用 CompareSame，依次比较 Amount、HasPercentage、Percentage。无占比排在有占比之前，两者均无占比则跳过最后一项 |
| 数字 | 数字 | 沿用整数精确比较、涉及浮点时走数值比较 |
| Percent 排序 | 无右值 | 调用同一个 CompareSame |

两个完整 Percent 的比较尚未实现。建议 40/80 小于 50/100，显式取两边 percentage 则相等。与百分数字面量比较仍只看占比。对称类型组合可用交换操作数并反转大小运算符实现；不对默认多值比较自动交换。首版若只需要数字和百分数字面量，可先保留现有右值语法。

## 改造顺序与验证

1. Core 建 Kind 注册表、操作能力描述与路径段 AST。Game 中的字段 Provider 以接收者 Kind 注册，保留 Item 与 Inventory 根查找优先级、ProviderId 限定和语言目录。ScriptBinder 编译整条路径，求值时不再按路径文本分支。
2. 用 TagMap、FeatureMap 和对应元素行为替换 CondEvaluator 中按 path.Name、path.Key 分流到 EvalQuery 的逻辑。复用 TagValues、Visible、ConditionId 等经验证的规则。右值目录由终点决定，不能把键目录当成成员值目录。
3. 迁入配方、植物和 Percent。按键访问仍可调用 C# 原生方法。JSON 继续只定义受限的字段来源。排序当前走独立 ParseSort，首版只保留原排序入口，新增点路径排序需要复用相同绑定器并验证 Sortable 与 CompareSame。
4. 回归标签禁用与显式 false、空值槽、多值 !=、同类别多个特性、隐藏特性、水质译名、无类别比较、配方重复 ID、未命中键、混合单位、非末端 Get 不触发 Compare、40/80 对 50、50% 和 50/100、零分母、未知成员诊断。额外检查 selector 菜单生成和编译诊断。
