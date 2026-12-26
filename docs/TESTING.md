# 构建、测试与本次验证记录

## 聚合表达式与 if（2026-12-26）

- Core 101/101，Catalog 80/80。Catalog 按基因更新提交 `fa820ec` 校对了三个动物字段的现行译名，其余迁移基线仍逐项检查。
- [离线表达式测试](../tests/Storehand.Expression.Tests/Program.cs) 53 项检查通过，另验证分支执行。按 README 的命令运行。测试工程链接游戏层源码，使用本机 Managed 程序集、独立字段注册表和内存数据，覆盖嵌套展开、动态右值、重名字段、空集与缺失、基因与百分比极值。无需启动 Unity。
- 在 Probably Stolen 1.0.2.2 的 6 号测试档使用临时无额外权限测试构建运行 [AggregateSmoke](../tests/Storehand.Game.Tests/AggregateSmoke.cs)，7/7 通过。对照相对查询与 `:has`，检查分支暂存、物品与数值去重、字段读取、极值、集合过滤和不可达根。仅登记暂存，不搬动物品。常规开发版可用 `-Suite aggregate` 在有可拿取物品的店内测试档运行同一组用例。
- 实测结束恢复运行时数据。重新启动前，存档、索引、Storehand 的 ModData 与 ModConfigs 共 164 个文件和备份哈希一致。部署玩家版并确认两份 DLL 与构建输出一致，启动后加载器报告 `running=True`、`caps=none`，13 个钩子均可用。本次未跑完整开发版 `all`。

## 基因比较与 `gene_number`（2026-12-26）

- Core 97/97（新增 GeneRank01、GeneBoundary01、GenePercent01、GeneValue01），Catalog 80/80；玩家版与开发版构建均 0 警告、0 错误。
- 用构建产物和临时离机探针加载实际 `mod/config/types/animal.json` 与单基因字段声明，成功注册 `gene_number` 和 `GeneNumberProvider`；该探针不进入仓库，也不代替游戏内取值验证。
- 自动覆盖：A/B/C/S 大小写不敏感、`C < B < A < S`、三档下界、饥饿速度方向、非法字符串在含 `!=` 的六种比较中恒假、数字字符串不回退、百分比阈值不取整且不按方向反转、缺规则时保留原始数字能力、原始值排序。
- 实机加载暴露 `max_health` 仍传旧 `tag` 参数，整个动物 provider 组因此被拒绝，基础字段回退后又导致所有动物基因路径变成未知字段。修正为 `gene` 后，Catalog 新增断言检查七个基因字段都使用 `args.gene`、五个 `gene_number` 成员都接收 `{gene}`。
- 新增游戏内 `provider` 断言：默认成员与 `.a` 的实际绑定 kind、数字/等级/百分比、方向、缺失游戏规则，以及非法 `gene_number` 配置。开发版已编译这些断言，但本轮未取得游戏内结果。
- 尝试在 6 号测试档运行开发版 `all` 时，加载器审计显示原安装为无能力的玩家版；开发版新增 `files` 能力后为 `Not loaded: Changed`，未执行自检、未生成新报告。按要求没有更改加载器或信任配置。
- 已停止测试启动的进程，恢复测试前的存档、索引、`ModData/storehand`、已安装 Storehand 与信任清单并重启原玩家版；实际存档、索引、模组安装与备份一致。游戏正常启动会重写运行时 `SaveFile.es3`，该文件不作为静态存档一致性依据。

## 枚举自动注册

新增植物特性来源规则后，清单含 89 个资源。8 个静态枚举来自映射文件，植物特性由游戏提供。Core 93/93，Catalog 78/78，玩家版和开发版构建通过。离线测试以模拟 ID 检查动态来源，并覆盖新域自动发现、额外域登记、特殊槽位、无效来源和成员冲突。新增游戏内 Enum01 检查真实植物特性列表和枪械特殊槽位，本轮尚未实机执行。

## 枚举资源去重

移除动物物种、鱼种、制造商的重复 JSON 清单后，资源从 91 个减至 88 个，另有 index.json。按大小写逐项比对原清单与映射，1、6、25 个 ID 全部一致。Core 93/93，Catalog 63/63，玩家版和开发版构建通过。新增检查覆盖三组成员数与顺序、无译名 ID 保留、译文误写 ID 和空映射拒绝。本次仅做离线验证，下方实机结果属于去重前版本。

## Catalog 重构（2026-12-25）

- 游戏 1.0.2.2，Bridge Lite 0.6.0-lite.2 确认 InventoryScene 就绪。6 号档开发版 `all` 191/191（22-34-45），`i18n` 141/141（22-35-07），均无失败与跳过。报告在本地 `test-results/run-2026-12-25_*.json`。两套有重叠，不能累加。覆盖旧执行器对拍、字段与枚举、字符串与数值排序、复合成员和菜单回读。
- 备份后的标准开发安装在店内运行 `./tools/Test-CatalogReload.ps1`，要求无待处理请求。脚本暂改安装目录中的资源并恢复。原始、直接译文、游戏 Key、追加别名、恢复五轮各测 en/zh，10/10（22-35-11、12、14、16、17）。中文脚本读取 item:value，检查菜单、诊断参数、反查、生成排序语句回读及两份 DLL 哈希。
- 直接修改 Unity SelectedLocale 曾触发无效 Addressables 句柄，异步等待也未解决。最终测试只在开发版替换 Storehand 当前 Locale，使用真实游戏表。未验证玩家从原生设置切换语言、窗口焦点及视觉效果。未使用 Computer Use。
- 已恢复 MOD、ModData、ModConfigs、信任配置、存档与索引等 342 个文件，哈希一致。游戏初始与结束均未运行。保留日志与本地备份。
- 恢复后修正内置模板分号和转义，菜单刷新增加 Unity 初始化检查。最终 Core 93/93，Catalog 57/57，玩家和开发构建均通过。最后两处改动只做离线验证，未重新部署。测试项目仍使用已停止支持的 netcoreapp3.1。

### 复测顺序

先备份原安装、游戏数据和权限配置。按 [README](../README.md) 在仓库根目录构建并运行 Core、Catalog 测试。开发版需要游戏内授权 files，使用独立测试档。

1. 用 `tools/cycle.ps1 -DevBuild -Suite all` 部署并启动。通过 Bridge 的 `get_game_status` 核对实例、槽位和店内就绪状态。核对本轮报告时间及通过、失败、跳过数量。
2. 用 `tools/cycle.ps1 -DevBuild -Suite i18n` 单独运行本地化套件。若使用 `test-results/load-slot.once`，每次重启前重新写入测试槽号。
3. 等请求处理完、游戏仍在店内时运行 `./tools/Test-CatalogReload.ps1`。该脚本需要标准资源目录，先备份自定义内容。按时间保存五轮报告，避免只查看会被覆盖的 `latest.json`。
4. 退出游戏，恢复原 MOD、存档、索引、ModData 和配置，核对文件哈希。报告与备份仅留在本机。

### 对照 I18N_DESIGN 第 7 节

1. 旧版 750e1b0 的 60 个输入冻结在 Legacy/catalog-750e1b0.json，仅开发部署使用。尚无全域、全语言运行时反查与排序基线。
2. 内存加载器覆盖等价路径排列、跨所有者隔离、别名冲突、缺键、显式停止、回退配置及导入循环。跨 MOD 实际资源读取、全部动态域错误路径和所有模板参数个数尚未逐项验证。
3. 清单 91 个资源，另有 index.json。Catalog 测试按盘点表逐一核对旧 ID 和值，包括 17 类条件拆分、排除项、水质和别名。旧用户别名转换验证重复运行及冲突。未完成全部业务未引用键与单语言独有 ID 的分类审计。
4. Diff01 以隔离旧资源运行同批脚本。菜单回读和重载独立验证，未做所有域的新旧生成文本逐条对拍。
5. 玩家部署核对不含旧对拍夹具。中英文内置诊断逐条对照资源。原生切换和最终版本实机复测仍待完成。

## 操作数显式化与排序限量（2026-12-25）

Core 93/93，玩家版和开发版构建通过。游戏 1.0.2.2 的 6 号测试档 all 自检通过 191 项，失败和跳过均为 0，报告为 `test-results/run-2026-12-25_00-18-04.json`。Options01–02 覆盖独立操作数、特殊端点和缺失选择器。Rank01–03 验证范围和动作限量、未知字段拒绝、同一容器多面板跨分支去重及按空余格数排序。Rank01 使用空目标或空来源验证 use、pour 的限量，未验证成功配对的实际效果。测试后恢复原安装、模组数据、权限配置、存档和索引，共 139 个文件哈希一致。

## overflow repeat（2026-12-24）

Core 91/91。Repeat01 检查默认 1000 轮、自定义上限、语句边界和非法参数。玩家版与开发版构建均为零警告、零错误。离线提取执行器 Repeat 方法，以模拟上下文验证 8 种情况，覆盖空操作、实际搬运、暂存增减、上限、警告和中止。新增游戏内 exec 用例 RepeatBlocked 和 RepeatPut 系列，验证目标缺失时继续下一句、原地出队与轮数限制。本次未部署或运行游戏内套件。

## 键盘事件（2026-12-24）

Core 86/86。KEY1–KEY5 覆盖组合键规范化、去重、仅松开绑定、精确匹配、禁用、无效键名、输入中断及重载。玩家版和开发版均编译通过。另用本机 UnityEngine.CoreModule 的 KeyCode 枚举名和模拟输入运行 KeyEventBridge，检查 62 个主键映射和 7 组输入序列（正常配对、失焦、读档、改键、文本输入、暂停、管理器阻断）。未部署或进行游戏内实测。

实机复核可在测试档给按下和松开分别绑定可观察的搬运操作。先松 Ctrl，再松 F6，应各执行一次。按住期间打开管理器后松开，应取消回收。另检查单键与组合键互斥、编辑器打字和改键时不搬运。

## JSON 复合类型（2026-12-24）

游戏 1.0.2.2，6 号档 all 自检 181/181，0 失败、0 跳过，见 `test-results/run-2026-12-24_00-27-08.json`。Core 81/81。Composite 系列覆盖默认成员、缺值与零值、译名、has、枪械排序、基因标签、无默认成员的混合类型、模板参数错误和菜单候选回读。菜单使用实际生成方法，未模拟点击。Detach01 包含复合字段的排序和筛选。恢复原安装、ModData、存档及索引后核对 135 个文件，哈希一致。

## 恢复原生字段名（2026-12-23）

移除最后两处定制译名后，L12 检查裸名 `标签`、限定名 `chem:标签` 和 `module:模组卡住` 的绑定。物品测试使用 `chem:标签` 编译条件。开发版编译通过，尚未重跑游戏内套件。下方 173 项通过的记录早于这两处改名。

## 物品值翻译与 Map 插入（2026-12-23）

游戏 1.0.2.2，槽位 6，开发版全套 173 项通过，失败和跳过均为 0。报告 `test-results/run-2026-12-23_22-42-15.json`。Core 80/80，玩家版构建通过。Items20–24 覆盖六个值的中文译名与原始 ID 映射与中文菜单条件回读、植物特性和配方材料的原始键及译名条件、混合计量单位，以及中文直接覆盖与游戏表重复检查。菜单验证调用实际候选生成方法和脚本求值器，未模拟鼠标点击。测试后还原原安装、ModData、槽位 4 和 6 及存档索引，137 个文件哈希一致。

## Provider 拆分与命名整理（离线验证）

使用游戏 1.0.2.2 的 Managed 程序集重建开发版和玩家版，均为零警告、零错误。Core 80/80，新增 LookupMap 验证绑定后新增、替换、删除条目以及零值与缺键的区别。离线读取玩家版程序集，检查植物和配方条目的默认数值、具名成员、false 与缺失，并核对 19 个 C# 字段与 225 个配置字段的限定名无重复。此轮未部署或执行游戏内自检，下方 168 项通过记录属于拆分前版本。

## 2026-12-23 20:43 物品 Provider

玩家版、开发版构建成功，Core 79/79（netcoreapp3.1 有生命周期警告）。6 号档 all 自检见 `test-results/run-2026-12-23_20-43-31.json`，168 项通过，0 失败，0 跳过。Diff01 对拍 72 份脚本、107055 次判断与 20788 个有序命中。Detach01 确认 413 个受监测对象释放。测试后恢复原安装和 ModData，连同 4、6 号档及索引共核对 69 个文件，哈希全部一致。

- Items01 遍历分组的适用物品并检查返回 Kind。测试档有 20 个新命名空间和 item 扩展的非缺失值，缺少金属锭样本。遍历检查不代表逐字段数值均已与游戏界面核对。
- Items02–19 覆盖条件和稳定排序、裸名首次适用与缺失不回退、鱼卵、动物状态、模组效果、菜单回读、材料聚合及混合单位、植物等级、零分母、槽位、英文绑定和整包回退。部分边界通过临时替换标签记录构造，在 finally 恢复。另验证注射器揭露前后、枪械基础和当前精度、莓果与种子、非法配置。
- 首轮发现排序委托保留编译器，已拆开绑定与执行。当时为解决 L12 的名称冲突，曾采用“注射器标签”，后续改动见上方记录。
- 仍需实物核验金属锭鉴定、真假成酒的全部状态和枪械实际装卸前后的变化。本轮玩家版仅构建，实机使用开发版。

## 2026-12-22 22:52 执行时传入 Selector 和 Mover

Core 79/79，开发版、玩家版构建通过。6 号档报告 `test-results/run-2026-12-22_22-52-31.json` 通过 141/141。Diff01 对拍 72 份脚本，107055 次条件判断、20788 个有序命中均一致。Detach01 保持编译入口可达，确认 99 个受监测对象均已回收，包括首次运行的执行器、选择器和搬运器。Detach02 用另一组实例执行同一入口，比较物品 UID、深度序列及统计摘要。检查两版程序集的编译器闭包字段，均未捕获执行服务，玩家版未包含 TestRunner。

首轮 PAN6、PAN7 失败，测试在执行结束后沿用已解除场景绑定的选择器。直接探测面板前重新加载根节点后复测通过。

## 2026-12-22 22:33 编译委托脱离 Provider

Core 79/79，新增比较操作符、百分比阈值快照及通用比较回退测试。玩家版、开发版均构建通过。6 号档完整报告 `test-results/run-2026-12-22_22-32-58.json` 通过 141/141，无失败或跳过。Diff01 在 72 份脚本上比较 107055 次条件结果和 20788 个有序命中，未发现差异。旧实现为适配委托属性调整了调用方式，循环计时不用于判断加速比例。

[生命周期测试](../tests/Storehand.Game.Tests/Detached.cs) 可用开发版 `-Suite detach` 单独运行。测试创建独立注册表，保持已编译入口可达，通过弱引用检查注册表、全部内置 Provider、字段定义、编译器、绑定器及样例脚本的文件、块和语句。首次运行发现开发版未绑定字段的备用分支与普通读取器共享闭包，已拆分。完整自检与独立复测 `test-results/run-2026-12-22_22-33-06.json` 均确认 96 个受监测对象被回收，随后两次执行的统计一致。强制回收只在开发版这项测试中使用。

## 2026-12-22 21:59 委托编译与差分测试

Core 78/78，玩家版、开发版构建均通过。测试项目仍有 netcoreapp3.1 生命周期警告。6 号档完整自检 `test-results/run-2026-12-22_21-59-20.json` 通过 139/139，无失败、无跳过。新增断言验证短路跳过右侧读取、编译后修改 AST 不改变执行结果、重复执行暂存隔离，以及执行结束释放场景根。恢复原安装和运行脚本后，含 4、6 号档及索引的 68 个文件与备份哈希相同。

### 只读对拍

开发版 `-Suite diff` 单独运行，`all` 也会包含此项。测试位于 [Storehand.Game.Tests](../tests/Storehand.Game.Tests/Differential.cs)。参考实现冻结自 `4b75c54` 工作区，添加 Legacy 前缀、观察点及接口适配。语言前端、基础值和游戏 API 共用，因此这部分仍依赖规范测试。开发版的旧执行器不订阅事件。

- 重构前 A/A 报告为 `run-2026-12-22_21-51-40.json`。新旧对拍在最终完整报告的 Diff01 中，随机种子 13217，72 份脚本含两份预期失败输入，共比较 107055 次条件结果、20788 个按顺序记录的 UID 与深度。命中计数在可搬运检查、排序及限量之后记录。
- 对拍使用同一批物品，比较诊断、钩子、谓词、块统计和命中顺序。计时只覆盖两轮物品谓词循环，运行顺序和预热会影响结果，不作性能验收阈值。

### 写入对拍

这两个套件会实际搬动物品，不包含在 all 内。按下方备份流程准备独立测试档。开发版分别以 `-Suite diff-old` 和 `-Suite diff-new` 启动，每轮从同一基准档重新加载，核对存档哈希，保存各自带时间戳的报告。比较脚本在项目根目录执行。

```powershell
./tests/Storehand.Game.Tests/Compare-Move.ps1 test-results/run-2026-12-22_21-51-52.json test-results/run-2026-12-22_21-59-06.json
```

本次从随身库存取一件物品加入暂存，再放入后仓。两侧均为 taken=1、moved=1、failed=0、skipped=0。比较了两个库存前后的直接子物品标识和坐标、候选标识与深度以及统计。该快照不区分同标识同位置但内部属性不同的物品，未对所有动作做跨存档对拍。完整套件另行覆盖倾倒等动作。

## 2026-12-22 02:08 FieldValue 存储调整

Core 78/78，新增集合引用复用、空集合、空字符串、布尔转换和大整数精度检查。玩家版与开发版构建通过。6 号测试档完整自检 136/136，零失败、零跳过，报告见 `test-results/run-2026-12-22_02-08-14.json`。测试后恢复原安装及脚本，66 个文件与备份一致。本轮未测量分配量和执行耗时。

## 2026-12-22 02:01 统一 Provider

Core 77/77，玩家版与开发版均构建成功。6 号测试档完整自检 136/136，零失败、零跳过，报告见 `test-results/run-2026-12-22_02-01-06.json`。新增用例覆盖物品和独立库存读取世界字段、跨 Kind 歧义、世界字段稳定排序、自定义接收者嵌套访问及上下文传递。测试后恢复原安装和运行脚本，含测试档及索引共 66 个文件与备份哈希一致。

## 2026-12-22 Provider 基础重构

Core 77/77。玩家版与开发版构建通过。6 号测试档最终 all 报告 `test-results/run-2026-12-22_01-05-25.json`，131 项通过，零失败和跳过。新增检查覆盖混合数值、零分母、排序继承、绑定成分成员、同命名空间注册、裸名及译名冲突。未包含新物品 Provider 和 JSON 加载器。

## 2026-12-20 23:24 本地化配置与水质回归

Core 76/76，玩家版与开发版构建通过。测试槽 6 的 `i18n` 请求共通过 86 项，失败和跳过均为 0。其中 `localization` 60 项、`provider` 13 项、`selector` 13 项。报告为 `test-results/run-2026-12-20_23-24-24.json`。本轮未重跑 `all`。测试后恢复了存档、索引、ModData 和安装版本，比对哈希后重新启动游戏。

- Core `I18N-04` 验证跨表引用、默认表、直接译名覆盖和保留原名。
- 离线调用游戏程序集验证六种水质的数值映射及未知值回退。实机 `WaterLocale` 给纯水测试对象写入旧标识和旧显示文本，验证英文译名、旧标识和旧文本均能匹配，且 `.identifier` 仅读原值。该用例模拟语言变化，未在游戏设置中实际切换语言。
- `Q20` 验证菜单插入稳定水质 ID 并重新编译。未逐项核对所有语言或所有自动发现的标签。

## 2026-12-20 22:05 Provider 命名空间与资源回归

Core 75/75，玩家版与开发版构建通过。测试槽 6 的开发版 all 套件 128/128，零跳过。报告为 `test-results/run-2026-12-20_22-05-34.json`。原安装、ModData 及存档共 64 个备份文件均已核对哈希。

NS01–03 覆盖直接译名优先、旧限定名拒载、物品和库存限定名。L10 通过 `world:天数` 及 `item:物品价值` 执行脚本，Part01–05 验证成分资源迁移。F11 验证同名字段优先级、限定访问和重复 ProviderId 拒绝。未遍历全部语言的译名。

## 2026-12-20 21:27 成分字段回归

Core 75/75，玩家版与开发版构建通过。测试槽 6 的开发版 all 套件 125/125，零跳过。报告为 `test-results/run-2026-12-20_21-27-46.json`。测试后已恢复原安装、ModData 和存档，并比对哈希。

Core Part01–02 覆盖百分比精度、零分母和含量优先排序。游戏 localization Part01–05 覆盖中文限定名、未知字段、混合单位、不可读候选排序、液体容器和 198 件非液体化学物品。未逐项核对所有语言的成分译名，也未单独测量缓存命中次数。

## 2026-12-20 20:10 库存与面板回归

游戏 1.0.1.5，Unity 2021.3.45f2，槽 6 第 121 天。Core 73 项全部通过，开发版和玩家版构建成功。开发版 all 套件 120 项通过，0 失败，0 跳过。报告见 `test-results/run-2026-12-20_20-10-49.json`。测试后核对并恢复存档、模组数据和原安装版本。

- Core PAN1–5 验证面板路径、否定、计数、混合列表拒绝和多级地址。游戏 PAN1–8 使用真实冰箱验证锁定、中文栏名、面板筛选和暂存区，验证单库存根及聚合根。打烊时柜台只有后台可达，多库存根另用 default 验证。多层面板用真实库存构造测试树，未逐台验证所有机器。
- F08、F11、F13 验证 Item 液体字段、限定名读取、同一 owner 重名拒绝、不同 owner 限定名访问和三个内置提供器。L12、L15、L16 验证中文字段、排序及非液体物品。
- PER1/2 和 MENU_PER 覆盖保留字、转义、暂存及整份脚本拒载。
- CMP1–6 覆盖混合比较、布尔排序、小数真值、整数精度、目录标签、普通字段与模式转义。Q03/Q05 按新语义更新。
- MENU_PREFIX、MENU_DIALOG 和 Q21 覆盖前缀名隔离、测试按钮处理函数、原生对话框取消及窗口越界修正。通过程序调用，未模拟真实键盘输入、游戏输入框焦点、玩家改绑、切换分辨率或英文界面人工验收。

> 本文取代归档的 `DEV_TEST_PLAN.md`（历史计划）和 `ACCEPTANCE.md`（旧版验收累积）；它们只作历史查询。
> 测试报告在仓库根 `test-results/`，已被 `.gitignore` 忽略，含本机 worldId/存档槽/物品 UID，**不要提交**。下面只摘计数与结论。

## 1. 环境

| 项 | 本次值 |
|---|---|
| 游戏 / Unity | Probably Stolen 1.0.1.5 / Unity 2021.3.45f2 Mono |
| 游戏程序集 | `Probably Stolen_Data/Managed/Assembly-CSharp.dll`，SHA-256 `7736DA3F…7D6D`（全文见 [GAME_FACTS.md](GAME_FACTS.md)） |
| .NET SDK | 11.0.101 可完成构建；测试目标 `netcoreapp3.1` 会报 NETSDK1138 “目标框架不受支持”警告/EOL 提示，但不影响本次编译运行。机器同时装有 3.1/6/11 运行时。 |
| 探测桥 | PS Bridge Lite 0.6.0 / `0.6.0-lite.2`，MCP `http://127.0.0.1:18775/mcp`，只读查询 |
| 实机自检日 | 2026-12-20，Asia/Shanghai；报告 `test-results/run-2026-12-20_20-10-49.json` |
| 实机测试档 | 槽 6，`save_6.es3`，day 121，店内；只用于可写测试，未用玩家主档做写入探测 |

构建配置：`src/Storehand.Core` 为 `netstandard2.0`、C# 8、`NoStdLib`，仅引用游戏 Managed 的 `mscorlib/System/System.Core`，不引用 Unity/Game 类型；`src/Storehand.Game` 同样 C# 8/netstandard2.0，引用 Core 与游戏 Managed。`Directory.Build.props` 默认 `GameManaged`，也可用环境变量/`-p:GameManaged=` 覆盖。`Storehand.Game.csproj` 的 `StorehandDevBuild` 默认 **true**（带自检/图导出）；发布必须用默认玩家版的 `deploy.ps1` 或显式 `-p:StorehandDevBuild=false`。

## 2. 命令（本次实际跑通）

在仓库根、Windows PowerShell/Bash 均可调用 powershell：

```powershell
# 纯 .NET Core 单元测试（不启动游戏）
dotnet build tests\Storehand.Core.Tests\Storehand.Core.Tests.csproj -c Release
dotnet tests\Storehand.Core.Tests\bin\Release\netcoreapp3.1\Storehand.Core.Tests.dll

# 只构建不部署：玩家版 / 开发版
powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 -NoDeploy
powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1 -NoDeploy -DevBuild

# 完整开发循环：停游戏 → 构建部署 dev → 通过 Steam(AppId 4348910) 启动
powershell -NoProfile -ExecutionPolicy Bypass -File tools\cycle.ps1 -DevBuild -Suite all
# 仅运行本地化、字段提供器和选择器
powershell -NoProfile -ExecutionPolicy Bypass -File tools\cycle.ps1 -DevBuild -Suite i18n
# 不自动启动：加 -NoLaunch；其它 suite 见下
```

`deploy.ps1` 把 Release 产出的 `Storehand.dll`、`Storehand.Core.dll` 和 `mod/config` 复制到游戏 `Mods/Storehand/`，并按 `-DevBuild` 选择 `manifest.dev.xml` 或 `manifest.xml`。玩家版还会移除 dev `scripts/`、自检请求/完成标记；开发版复制 `mod/scripts/*.pssh` 夹具并写 `Mods/Storehand/selftest.request`（包含 `suite` 与 `reportDir`）。`cycle.ps1` 先强停进程再部署启动，游戏约需十几秒到主菜单。

### 实机自检的一次可重复流程

1. **先备份**测试存档、索引、`ModData/storehand`、已安装 `Mods/Storehand`（本轮使用忽略目录 `.tmp/pane-backup-*/`）。写入套件会改库存/脚本/窗口位置，绝不拿玩家主档试。`selftest.request` 的 `reportDir` 决定报告目录。
2. 若要无人加载测试槽：在游戏启动前把单个槽号写到 `test-results/load-slot.once`（纯文本，如 `6`）。dev 驱动只在启动后约 10 秒、主菜单且对应 `save_<slot>.es3` 存在时消费它，调用正常读档流程；没有标记则仍手动读档。进入世界后驱动自动执行 `selftest.request` 指定的 suite 并在世界就绪时/请求变化时写报告。
3. 运行 `cycle.ps1 -DevBuild -Suite all`，等待 `test-results/run-<时间>.json` 与 `test-results/latest.json` 更新；`selftest.request.done` 也会写 suite/报告目录。按报告时间戳和套件名确认本轮结果。随后启动游戏可能用其他套件覆盖 `latest.json`，复查时请使用带时间戳的报告。
4. 结束用 `close_test_session`（若用了 Lite session）并停游戏；**恢复备份的存档、索引、`ModData/storehand` 与已安装 MOD**，再按需正常启动游戏。本轮恢复了测试前的磁盘存档、模组数据及安装版本，并重启到主菜单。

**核对套件名和用例数。** `SelfTest.cs` 接受的本地化请求名是 `i18n`。`localization` 是报告中的子套件名，传入 `-Suite localization` 会生成空报告。确认 `suites` 包含预期套件、实际执行了用例，再查看失败和跳过数。

Lite 只读探测：先 `get_game_status` 核对 `ready/worldId/saveSlot/day`；`get_development_environment` 核对版本/托管目录；`query_items`、`get_item_details`、`query_localization` 等只读。`query_probes` 只查示例，不能执行动态探针/热重载。不要用输出里的物品 UID 写长期脚本。

## 3. 2026-12-20 早期全量测试记录（后续回归见文首）

### 3.1 Core 单元测试

`Storehand.Core.Tests` 共 73 项，73 通过、0 失败。覆盖词法、解析、编译诊断、事件、别名和标头，另有 PER1、PER2 验证保留字与转义。构建时仍有 NETSDK1138 目标框架支持期警告。

### 3.2 游戏内 dev 自检（当时的开发版）

用工作区源码构建并部署 dev 版后，在槽 6 执行 `all`：

| 套件 | 通过 | 关注点 |
|---|---:|---|
| `s0` | 5 | GameItem/Core 加载、MOD 目录、世界就绪、报告可写 |
| `localization` | 51 | PAN1–8 面板与库存、 CMP1–6 标量比较、Q21 原生窗口越界修正及诊断弹窗，另含 L01–L16（译名/根/字段/排序/语言隔离/事件 location/物品名/栏名）与 Q01–Q21（tag 默认值/多值/禁用、feature 可见性与属性、整数等级、插入物品核心与预览去重） |
| `provider` | 13 | World/Item/Inventory 字段（含物品液体量和容量）、free/locked/kind、库存与所属物品同时读取、未知字段拒绝、同名字段先注册者、非法排序键；F12 `free` 实测 |
| `selector` | 13 | 本地化类型/标签、根、名称优先级、id/UID/显示名、全局标签、并集、排序、栏、未知地址、扫描性能 |
| `mover` | 5 | 前后仓往返、移入容器再取出、不可搬运/满/占格冲突拒绝 |
| `events` | 3 | 订阅/退订数量对称、13 钩子（10 脚本+3 内部）、location 快照（命中/错地点/无地点/无事件/无字段） |
| `scripts` | 2 | 内置两个夹具全部编译；坏输入被拒绝并给诊断 |
| `exec` | 8 | 直接/全局 UID 去重、空目标停止、作用域退出、嵌套物品 UID 往返与直接 `has`、take/put、forget、when 跳过 |
| `e2e` | 2 | 手动执行块、真实 `going_sleep_early` 钩子触发 |
| `pour` | 1 | 水壶倒回另一容器，容量/总量守恒（P30） |
| `perf` | 2 | 全店扫描/解析耗时的小样本冒烟，不是性能承诺 |
| `diag` | 4 | 物品/不可移除/满槽/液体容器/冰箱三栏诊断信息 |
| `soak` | 1 | 200 次事件 + 中途 reload 的长跑冒烟 |
| `menu` | 10 | 前缀文件隔离、对话框取消、per 整份拒载、 名称校验、快捷键注册、存档侧读写删+BOM、按脚本过滤 test、编译错误不触发、位置持久化辅助、窗口状态机 |
| **合计** | **120** | **0 失败、0 跳过** |

同日 10:25 的旧版回归结果为 Core 66/66、游戏 100/100。以下三条环境和日志摘录来自该次历史验证。
- `/bridge/status`：Lite 0.6.0、`0.6.0-lite.2`、instanceId `03d53cddad704740b485349ca7cc1fc1`、`bridgeStartedAtUtc=2026-12-20T02:03:33.2657536Z`，磁盘/已加载 release 匹配。
- 当前源码 `-DevBuild -NoDeploy` 与 `deploy.ps1 -NoDeploy`（玩家）均 0 警告/0 错误；安装后的 dev DLL 由 cycle 重新部署。`Player.log`：`Init storehand core 0.0.1 (manifest=storehand)`、快捷键注册 `= I`、`hook probe: hook=yes members=13/13 script=10 internal=3 type=ModHook`、`selftest loading save_6.es3`、`world ready; hooks=13 blocks=7`、自检报告路径正确。
- 自检后只读实查：`ready=true, scene=InventoryScene, saveSlot=6, day=121, playerLocation=IN_STORE`；`query_items(root=inv)` 返回 `machine_bay_ext` 原生 UID 2865/7850、中文显示“机器区（扩建）”，`query_localization` 同一 key 返回该中文名。

### 3.3 本次没有覆盖/不能当作证明的

- 120 项仅覆盖上述套件。正常过夜时设备结算前后对照、排序平局组合、重叠来源共享全局限额等仍缺完整实机矩阵。
- `all` 不含单独的 `roots` 与 `rootmove:<slot>` 套件，也不含旧 `r`/`i`/`days` 套件；它们需要通过 `-Suite` 单独运行，其中 `rootmove` 是改变格位的写入测试。本次没有重跑它们，也没有据此宣称全部旧回归通过。
- 自检报告里的 F09 文案“候选=…”是测试自检代码自行列出候选；用户脚本实际加载诊断只给未知字段名，不列候选（源码核对）。`menu` 的 MENU6 只测位置持久化辅助与夹取函数，原生窗口越界修正由 Q21 另测。
- 20:10 的历史报告未覆盖[成分字段](PART_FIELD_DESIGN.md)，新增测试见本文开头。`category` 已移除，外部 provider API 仍为归档草案。过夜时序待复测，见 [TODO](TODO.md)。
- 本机另有其它 MOD（运行时有 40 个条目）。Storehand 自检使用真实库存/事件，不保证与所有第三方 MOD 的组合兼容；观测到的 F02/F01 等具体数值只属于这一次测试档快照。
