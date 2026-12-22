# 成分字段设计（Part）

取值、绑定和排序已实现。脚本概览见[脚本语言参考](SCRIPT_LANGUAGE.md)，验证范围见[测试记录](TESTING.md)。

## 1. 脚本用法

同一个成分字段既能按含量过滤，也能按占比过滤。右侧单位决定比较方式。中文示例假定已加载对应译名。

```text
水 >= 500mL and 水 >= 95%
WATER >= 0.5L
part:WATER >= 500000uL
part:水 >= 95%
咖啡因 > 0 and 重金属 < 1%
```

第二、三行的含量阈值相同。裸数字也表示微升。占比指该成分在物品当前全部成分中的比例，半瓶纯水的水占比仍是 100%。

成分字段适用于液体容器和普通化学物品。现有 `liquid`、`capacity` 仍由 `ItemFieldProvider` 提供，适用范围不变。具有成分不会赋予物品 `pour` 能力。

## 2. 适用范围与零值

`PartFieldProvider` 使用 `FieldScope.Item`。`Supports` 只判断是否存在物品，遵守静态身份约束。`TryGet` 检查可读状态和游戏原生标签，以下任一标签启用即视为具有成分系统。

- `LIQUID_CONTAINER_TAG` 标识液体容器。
- `CHEM_ITEM_TAG` 标识化学物品。游戏的 `ChemicalHelper.InitChemItem` 会启用该标签并初始化成分。

存档抽查中，水壶具有前者，梦尘、咖啡因药片和填料草具有后者，填料草种子两者皆无。物品名称、是否有非零成分和是否为化学成品均不参与判定。

| 物品状态 | 水含量 | 水占比 | `水 = 0` | `水 = 0%` |
|---|---:|---:|---|---|
| 无成分系统或状态不可读 | 不可读 | 不可读 | 不匹配 | 不匹配 |
| 空容器，成分总量为零 | 0 | 无分母 | 匹配 | 不匹配 |
| 总量大于零且不含水 | 0 | 0% | 匹配 | 匹配 |
| 总量大于零且含水 | 正数 | 正数 | 不匹配 | 不匹配 |

**有有效分母时，零含量和零占比必须同时可用。** 对具有成分系统且状态可读的物品，已注册成分缺项按零处理。未注册的成分名仍报未知字段。

总量为零时，所有直接百分比比较均不匹配，包括 `水 != 0%`。外层 `not` 仍按现有布尔规则取反，因此 `not (水 = 0%)` 与 `水 != 0%` 在分母缺失时结果不同。

## 3. 注册、译名与冲突

1. 在游戏初始化 `Liquid.Liquids` 后，从原生目录生成固定字段定义。以 `Liquid.currentPart` 去掉前缀 `CURRENT_PART_` 后的名称作为字段键，例如 `HEAVY_METAL`。不根据存档里当前出现的物品增删字段。
2. 在其他内置 Provider 之后调用 `registry.Register(new PartFieldProvider())`。`ProviderId` 为 `part`，字段类型为可排序的 `FieldKind.Percent`。
3. 使用游戏 `Mechanic` 表，通过 `part.fields.keys.properties` 按 `Liquid.InitLiquid` 的键映射读取译名，包括 `BLACK_POWDER` 对应的 `liquid_gunpowder`。沿用脚本声明的语言顺序，无需单独维护中文资源。
4. 裸名冲突时报歧义。使用 `part:WATER` 或 `part:水` 显式选择成分字段。译名冲突时也要验证限定名能在指定 Provider 内解析。

裸名的字段定义和读取均固定使用第一个注册者。即使该物品无法读取此字段，也不会转向其他 Provider。

`tag.CURRENT_PART_WATER.valueInt` 可直接访问标签整数，不提供占比语义。`feature.xxx` 用于物品特性，保持现有含义。

## 4. 原生数据与求值

游戏 1.0.1.5 程序集中的相关行为如下。

| 来源 | 用途与限制 |
|---|---|
| `item.ReadTagInt(liquid.currentPart)` | 读取指定成分的微升数。化学物品也有 `SetChemContentUL` 和 `SetChemContentML` 接口 |
| `WaterHelper.GetTotalVolume(item)` | 遍历 `Liquid.Liquids` 累加各成分，无容器标签限制，作为统一分母 |
| `WaterHelper.GetCurrentCapacityUL`、`ChemicalHelper.GetTotalVolume` | 分别限制液体容器和化学物品，不能单独覆盖两类物品 |
| `ChemicalProductHelper.GradeProduct` | 有效成分量除以总量再乘 100，作为占比计算依据 |
| `WaterHelper.GetContaminantPercentage` | 分母为水量，计算污染程度，不适用于通用成分占比 |

在 Core 定义只读的 `PercentValue`，保存 `Amount` 和 `Total` 两个数值，成分来源为整数，提供 `HasPercentage`（`Total > 0`）。仅在分母有效时计算 `Amount * 100d / Total`，先放大整数以避免 `1981 / 2000` 与 `99.05%` 的浮点等值误差。游戏纯度格式化方法显示两位小数，比较沿用原生评级的完整精度。其他成分展示界面的舍入规则仍待核对。

保持 `IFieldProvider.TryGet` 签名不变。游戏层读取数据，Core 不引用游戏类型。`CondEvaluator.Compare` 在普通标量转换前处理 `FieldKind.Percent`，保留右侧字面量的单位信息。

- 数字和体积按含量比较，复用现有微升换算。
- 百分比按占比比较，`95%` 对应数值 95。其他字段的比较规则不变。
- `in` 的每个候选值独立选择比较方式，同一次读取可复用同一个 `PercentValue`。

## 5. 排序与查询缓存

`PercentValue` 是实现 `IComparable<PercentValue>` 的不可变引用类型，由 `PercentProvider.Create` 创建并存入 `FieldValue.Receiver`。排序时 `BlockExecutor` 通过 `IOrdered.CompareSame` 比较已读取的值。

1. 先比较含量，含量相等再比较占比。`max by` 两项均降序，`min by` 两项均升序。
2. 含量相同且仅一方有分母时，将有定义的占比视为较大。双方均无分母或占比相等时沿用现有稳定顺序。
3. 整个字段不可读的候选始终排在可读候选之后。

例如 `max by 咖啡因` 的顺序为 10 mL（50%）、8 mL（100%）、8 mL（80%）。纯度只在含量相同时决定顺序。

原生总量方法每次都遍历成分目录，目前未发现通用的预计算总量。`take`、`put` 在各自单次查询内按物品实例缓存总量，供过滤和排序共享。首次读取即可构造完整的 `PercentValue`，代价是只比较含量也会计算一次总量。查询结束即丢弃缓存，搬运或倾倒后的新查询必须重新读取。

## 6. 实现时的验收重点

- 对照第 2 节逐项验证零值、缺失字段、无分母及否定条件。
- 用梦尘样本验证 `1981 / 2000 = 99.05%`，用咖啡因药片验证 `4963 / 5000 = 99.26%`。另选显示值经过舍入的样本核对比较边界。
- 验证原始键、中文译名、限定名、同名冲突及未知字段诊断，覆盖条件和排序两条路径。
- 验证混合单位、含量相同但纯度不同、完全平局、无分母与不可读候选的升降序。
- 验证多条件查询复用总量，倾倒后的下一次查询读取新值。回归现有液体量、容量和倾倒行为。
