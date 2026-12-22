备忘：
1. 管理器面板需要支持选择物品并插入属性 done
2. 机器的能量电池面板没有可打出来的名字（目前可以通过"::0"访问到） done
3. 脚本测试功能需要支持撤销 
4. disabled标头 done
5. 脚本管理器面板总是置于最前 done
6. 脚本管理器可能会被点穿 done
7. 物品化
8. 更多物品字段支持+模组化测试 
	液体，含化学成分的产品（液体，药品），模组，老鼠，荧光莓，酒，枪械，可鉴定品（荧光莓，烟，免疫宁，食品券），品质物品（枪，金属锭，水）
9. 液体过滤，液体百分比支持 done
10. 液体纯度标签，赝品标签 done


2026-12-20 更新：`per` 已禁用，比较规则已统一，测试前缀误判和管理器交互已修复。操作数显式化移入 [ROADMAP](docs/TODO.md#roadmap)。以下保留原始评审笔记。

review风险：
1. per语法现状 done
2. take 箱:cell(1 2) 仍是箱本身
3. 字段解析情况重新梳理 done
4. 两个内置液体 provider 都有 ProviderId="liquid" Liquid、ItemLiquid done
5. 硬编码中文
6. pour行为，水龙头和下水道行为


FieldValue是不是也改成class更好
catalog是干嘛的？
百分比的比较需要验证
BoundMember Get(string key) 里面遍历field是否有性能问题
测试用例挪到专门的目录去，不要跟正式代码混在一起