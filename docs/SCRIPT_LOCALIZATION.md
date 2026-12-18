# 脚本语言声明与字段本地化

本文记录当前实现和改造建议。目标规则见 [脚本规范 §5.5](SCRIPT_SPEC.md#L301)，字段扩展接口见 [Provider 规范](PROVIDER_SPEC.md)。本文不改变现有脚本行为。

## 1. 当前结论

- 文件可以声明语言，解析器保存有序列表。编译和执行阶段尚未使用这个列表。没有声明时也没有统一绑定玩家语言。
- 条件写作 `where name = "医疗箱"`。字段名由 provider 注册，字段值由 provider 提供，比较由条件求值器完成。没有 `where by` 子句。
- 排序写作 `max by name` 或 `min by name`。目前排序绕过 provider。单独修改内置 provider 的 `name` 取值无法改变排序。
- 标头沿用注释语法。是否进入指令解析取决于前缀，指令内容和位置错误会产生诊断。

## 2. 哪些注释会成为声明

[Lexer.ScanComment / TryReadLangDirective](../src/Storehand.Core/Lang/Lexer.cs#L231) 读取双连字符之后的整行，去掉首尾空白。开头必须是 `lang`（忽略大小写），随后允许空格或制表符，再接半角冒号。满足此前缀就按声明解析，冒号后全部内容按半角逗号拆分。不会再次剥离行尾注释。

以下结果使用仓库 Release 版 Storehand.Core 的 Parser.Parse 实测。除注明位置的案例外，均置于 `on test do take * end` 之前。

| 输入 | 当前结果 |
|---|---|
| `--lang`、`-- lang zh`、`-- language: zh`、`--lang：zh`（全角冒号）、`--x --lang: zh` | 普通注释，不声明语言，也不报错 |
| `--lang:zh`、`-- lang: zh` | 声明 zh |
| `-- LANG : ZH, en` | 按顺序保存 zh、en |
| `--lang: zh,zh` | 保留两个 zh，不报重复声明 |
| `--lang:`、`--lang: zh,` | 空项，`lex.lang_empty` |
| `--lang: xx`、`--lang: zh -- note` | 未知代码，`lex.lang_unknown` |
| 连续两行分别声明 en 和 zh | `parse.lang_duplicate` |
| 首个块之后单独写 `--lang: zh`，或写在块内语句尾部 | `parse.lang_before_block` |

[Parser.ApplyLangDirectives](../src/Storehand.Core/Lang/Parser.cs#L70) 以首个触发词的位置为界，不要求声明位于第一行。语言代码对照 Lexer.KnownLocales 的固定列表，未动态查询游戏。指令出错时即使部分块仍有效，[ScriptRuntime](../src/Storehand.Game/Scripts/ScriptRuntime.cs#L50) 也会跳过编译失败的整个文件。实测空值、未知代码和尾随说明均使 Compiler.Compile 的 Success 为 false。

建议保留前缀识别边界，避免误伤普通注释。说明文字请另起一行。规范 §5.5 的行尾说明示例应拆开写。

```text
-- 先按中文查找，再按英文查找
-- lang: zh, en
on test do
    take 1 max by value @医疗品#赃物
end
```

## 3. 名称解析覆盖情况

| 入口 | 当前来源 | 需要做的事 |
|---|---|---|
| 文件语言 | ScriptFile.LanguageDeclared 和 Languages，仅解析期写入 | 加载时确定有效语言，随块传递 |
| 事件、根容器 | EventTable、RootNames 共享全局配置别名 | 区分语言别名和通用别名，编译和运行时使用同一规则 |
| 裸词、引号物品名 | Selector 使用当前显示名和 AliasIndex 的英文补充 | 按指定语言读取 Item 表，玩家改名独立处理 |
| 类型、标签、标志词 | ModifierNames 混合当前语言、中英文，部分别名写死；标志词由 Selector 固定匹配 | 按语言分开建索引，保留类型与标签各自的判定 |
| 容器栏位 | MatchesPane 检查索引或角色 ID | 保留索引和 ID，确认有可靠译名来源后再增加别名 |
| 条件与排序中的 name | 两条路径分别读取当前显示名 | 共用名称解析服务与字段取值路径 |
| 条件中的 type、tag、feature | 返回内部 ID 集合 | 精确比较时按字段语义解析字面量，保留原始 ID |

出处见 [Selector](../src/Storehand.Game/Select/Selector.cs)、[AliasIndex](../src/Storehand.Game/Select/AliasIndex.cs)、[ModifierNames](../src/Storehand.Game/Select/ModifierNames.cs) 和 [内置字段](../src/Storehand.Game/Providers/BuiltinProviders.cs#L113)。

## 4. Provider 现有能力与缺口

### 条件

[接口](../src/Storehand.Game/Providers/IFieldProvider.cs) 提供 Scope、Fields、Supports、TryGet。FieldContext 只有作用域、物品、容器和深度。provider 能返回字符串、集合和数值等字段值，但拿不到文件语言，也没有字段本地化语义或可排序性声明。

[CondEvaluator.TryRead](../src/Storehand.Game/Exec/CondEvaluator.cs#L145) 对事件字段、深度和部分库存字段有专门处理。其余交给 [FieldRegistry](../src/Storehand.Game/Providers/FieldRegistry.cs#L44)，按作用域和字段查找，取首个成功结果。容器回退到物品时会重新创建上下文。现有 name 调用 GetDisplayName(true)，type 和 tag 分别提供类型 ID 和已启用标签 ID。引号内的字符串不会自动通过 @ 或 # 的译名索引。

### 排序

[ParseSort](../src/Storehand.Core/Lang/Parser.cs#L483) 接受标识符和带冒号的键。实测 `max by whatever *`、`max by mod:key *` 都能通过语法解析。`where by name = "a"` 则报 `parse.reserved_field`。

[BlockExecutor.MapSort](../src/Storehand.Game/Exec/BlockExecutor.cs#L318) 只映射 value、base_value（兼容 basevalue）、size、id、name，其他键走 UID，包括 uid 本身。[Selector.Compare](../src/Storehand.Game/Select/Selector.cs#L600) 做实际比较，平局保留输入顺序。即使 provider 已注册新字段，也不会自动成为可用排序键。当前脚本加载器的 KnownSelectorField 回调没有校验排序键。

## 5. 建议改造顺序

### 第一步：按文件确定语言

1. 加载时创建不可变的文件语言上下文。声明存在时只用声明列表，按顺序查询。无声明时捕获玩家当前语言，并在检查结果提示。保留内部 ID、UID 和语法字段键，不翻译 `name`、`value` 等键。
2. 文件上下文随编译结果和执行块传递。分别传给事件、根、物品、修饰词、栏位和条件解析。避免通过可变全局语言切换脚本。缓存按语言和名称类别隔离，裸词缓存也要区分文件语言。
3. 按语言顺序取首个有结果的表。同一语言内一个译名对应多个不同 ID 时列出候选并报错。同一 ID 的多个物品实例不算歧义。禁止 Unity 隐式回退到未声明语言。显式声明下查不到译名时可保留内部 ID，不补用玩家语言。

### 第二步：让字段值感知语言

- 将语言上下文从执行块传给 EvalContext、FieldContext 和所有工厂方法。FieldRegistry 的容器回退路径也要保留它。保留旧构造函数及 IFieldProvider.TryGet 签名，已有 provider 可以继续忽略语言。Supports 保持只检查静态身份。
- 抽出共享名称服务，供显示名选择器和内置 name 使用。建议玩家改名作为语言无关的原文优先返回。多语言文件的标量 name 只取第一个可用译名，保证排序和条件读取同一个值。物品选择器可按语言顺序反查多个表。两种操作有区别，需写入规范。
- 对 type、tag 等集合保持 ID 存储。给字段增加可选语义描述，在等值和 in 比较前把本地化字面量转换成对应 ID。不要把任意第三方字符串都当成物品名，也不要改写正则或通配模式。feature 没有译名来源时只接受 ID。

### 第三步：统一排序和条件读取

最小改动可以先让 name 排序调用同一个名称服务，解决语言不一致。若要支持第三方排序键，建议继续完成以下改造。

1. 在注册表增加可选字段描述，包含作用域、值类型、是否可排序及名称语义。保留旧 provider 的条件查询能力。只有声明了可比较标量的字段可参与排序。多 provider 同键需验证描述一致。
2. 编译阶段按物品作用域绑定排序键，保留 uid 和 basevalue 别名。未知键、集合键、未约定的冒号键报明确错误，禁止悄然改按 UID 排序。不要将物品和容器字段的并集直接当作可排序字段表。
3. 执行时在排序前为每个候选读取一次字段，传入与条件一致的物品、深度和语言。保留原始候选序号。数值按数值比较，字符串沿用序数比较。建议缺值在升降序均置后，平局保留原顺序，只反转主键方向。
4. 覆盖 take、put、per 和嵌套路径。旧版 Selector.Pick 自检路径和脚本执行路径分别验证，避免仅测试辅助函数。

## 6. 验收用例

- 对上表各类注释分别断言声明列表、诊断码和文件是否加载。额外覆盖普通注释后接标头、无标头、重复语言代码。
- 中文客户端同时加载 en、zh 和无声明文件。切换游戏语言后检查已绑定文件不变，重新加载后仅无声明文件跟随新语言。
- 用两个测试语言表人为构造跨语言重名、同语言冲突和缺失译名，验证查询顺序、候选提示和无隐式回退。
- 验证原始 ID、玩家改名、译名、@type、#tag、where name 和 max/min by name。核对容器回退后语言仍一致。
- 注册一个第三方数值字段，验证 where 与排序读到相同值。覆盖未知键、集合键、缺值、平局和每个候选只取值一次。

以上验收项是后续实现计划。本次仅实测标头和语法解析、部分文件编译结果；字段行为依据代码审查。
