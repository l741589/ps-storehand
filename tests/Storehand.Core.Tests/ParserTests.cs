using System;
using System.Collections.Generic;
using System.IO;

using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Tests
{
    /// <summary>P04–P17: parser level cases (spec sections 4, 6, 7, 8).</summary>
    internal static class ParserTests
    {
        public static List<TestCase> Cases()
        {
            var cases = new List<TestCase>();

            // ---------------------------------------------------------------- P04 无换行依赖

            const string oneLine =
                "before waking_up do take 5 contraband where value >= 200 order by value desc " +
                "from front with free >= 4 put to hidden end";
            const string multiLine =
                "before waking_up do\n" +
                "    take 5 contraband\n" +
                "        where value >= 200\n" +
                "        order by value desc\n" +
                "        from front\n" +
                "        with free >= 4\n" +
                "    put to hidden\n" +
                "end\n";

            cases.Add(new TestCase
            {
                Id = "P04",
                Description = "换行/缩进不参与语法：整块写一行与多行等价",
                Input = multiLine,
                Body = ctx =>
                {
                    ScriptFile single = H.ParseOk(oneLine);
                    ScriptFile multi = H.ParseOk(multiLine);

                    Block a = H.OnlyBlock(single);
                    Block b = H.OnlyBlock(multi);
                    ctx.Equal(a.Statements.Count, b.Statements.Count, "语句数一致");
                    ctx.Equal(2, a.Statements.Count, "语句数");

                    TakeStatement takeA = (TakeStatement)a.Statements[0];
                    TakeStatement takeB = (TakeStatement)b.Statements[0];
                    ctx.Equal(5, takeA.Count.Value, "单行：数量");
                    ctx.Equal(5, takeB.Count.Value, "多行：数量");
                    ctx.Equal(takeA.What.Items[0].Text, takeB.What.Items[0].Text, "选择器一致");
                    ctx.Equal(takeA.Sort.Key, takeB.Sort.Key, "排序键一致");
                    ctx.Equal(takeA.Sort.Descending, takeB.Sort.Descending, "排序方向一致");
                    ctx.Equal(takeA.From[0].Name.Text, takeB.From[0].Name.Text, "来源一致");
                    ctx.NotNull(takeA.With, "单行：容器条件");
                    ctx.NotNull(takeB.With, "多行：容器条件");

                    PutStatement putA = (PutStatement)a.Statements[1];
                    PutStatement putB = (PutStatement)b.Statements[1];
                    ctx.Equal(putA.To[0].Name.Text, putB.To[0].Name.Text, "目标一致");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P04b",
                Description = "CRLF 换行与制表符缩进等价于 LF",
                Input = "before waking_up do\r\n\ttake from front\r\nend\r\n",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("before waking_up do\r\n\ttake from front\r\nend\r\n");
                    Block block = H.OnlyBlock(file);
                    ctx.Equal(1, block.Line, "块行号");
                    ctx.Equal(1, block.Statements.Count, "语句数");
                    ctx.Equal("front", ((TakeStatement)block.Statements[0]).From[0].Name.Text, "来源");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P04c",
                Description = "语句自界定：take 与 put 相邻不需要分隔符",
                Input = "on shutter_closed do take from front put to hidden end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("on shutter_closed do take from front put to hidden end");
                    Block block = H.OnlyBlock(file);
                    ctx.Equal(2, block.Statements.Count, "语句数");
                    Check.Type<TakeStatement>(block.Statements[0], "第一条语句");
                    PutStatement put = Check.Type<PutStatement>(block.Statements[1], "第二条语句");
                    ctx.Equal("hidden", put.To[0].Name.Text, "目标");
                }
            });

            // ---------------------------------------------------------------- P05 end 配对

            cases.Add(new TestCase
            {
                Id = "P05a",
                Description = "缺 end 报错并带行号",
                Input = "before waking_up do\n    take from front\n",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do\n    take from front\n");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "end", "诊断内容");
                    ctx.Equal(1, file.Diagnostics[0].Line, "诊断行号（块起始行）");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P05b",
                Description = "多余的 end 报错并带行号",
                Input = "before waking_up do\n    take from front\nend\nend\n",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do\n    take from front\nend\nend\n");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "end", "诊断内容");
                    ctx.Equal(4, file.Diagnostics[0].Line, "诊断行号");
                    ctx.Equal(1, file.Blocks.Count, "好块仍然产出");
                }
            });

            // ---------------------------------------------------------------- P06 触发

            const string timingSource =
                "before a do end\n" +
                "after a do end\n" +
                "very_before a do end\n" +
                "very_after a do end\n" +
                "on a do end\n" +
                "init a do end\n";

            cases.Add(new TestCase
            {
                Id = "P06a",
                Description = "六个时机词都能解析",
                Input = timingSource,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(timingSource);
                    ctx.Equal(6, file.Blocks.Count, "块数");
                    TimingWord[] expected =
                    {
                        TimingWord.Before, TimingWord.After, TimingWord.VeryBefore,
                        TimingWord.VeryAfter, TimingWord.On, TimingWord.Init
                    };
                    for (int i = 0; i < expected.Length; i++)
                    {
                        ctx.Equal(expected[i], file.Blocks[i].Trigger.Timing, "第 " + i + " 个块的时机");
                    }
                }
            });

            cases.Add(new TestCase
            {
                Id = "P06b",
                Description = "逗号分隔多事件",
                Input = "on shutter_closed, shutter_opened do forget end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("on shutter_closed, shutter_opened do forget end");
                    Block block = H.OnlyBlock(file);
                    ctx.Equal(2, block.Trigger.Events.Count, "事件数");
                    ctx.Equal("shutter_closed", block.Trigger.Events[0].Name, "第一个事件");
                    ctx.Equal("shutter_opened", block.Trigger.Events[1].Name, "第二个事件");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P06c",
                Description = "when 只在触发行：语句里写 when 报错",
                Input = "before waking_up do take from front when day >= 10 end",
                Body = ctx =>
                {
                    ScriptFile ok = H.ParseOk("before waking_up when day >= 10 do forget end");
                    Block block = H.OnlyBlock(ok);
                    CondCompare comparison = H.Comparison(block.When, "day");
                    ctx.Equal(CompareOp.GreaterEqual, comparison.Op, "when 比较符");
                    ctx.Equal(10L, comparison.Value.IntValue, "when 值");

                    ScriptFile bad = H.Parse("before waking_up do take from front when day >= 10 end");
                    ctx.Equal(1, bad.Diagnostics.Count, "诊断数：" + H.Errors(bad));
                    ctx.Contains(bad.Diagnostics[0].Message, "when", "诊断内容");
                    ctx.Contains(bad.Diagnostics[0].Message, "触发行", "诊断内容");
                    ctx.Equal(0, bad.Blocks.Count, "坏块不应产出");
                }
            });

            // ---------------------------------------------------------------- P07 钩子全名

            cases.Add(new TestCase
            {
                Id = "P07a",
                Description = "on + 钩子全名允许（精确钩子）",
                Input = "on shutter_closed_late do forget end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("on shutter_closed_late do forget end");
                    ctx.Equal(1, file.Blocks.Count, "块数");

                    CompileResult result = H.CompileOk("on shutter_closed_late do forget end");
                    Block block = result.File.Blocks[0];
                    ctx.SameSet(new[] { "OnShutterClosedLate" }, block.Hooks.Hooks, "钩子集合");

                    CompileResult veryEarly = H.CompileOk("on customer_generate_very_early do forget end");
                    ctx.SameSet(new[] { "OnGenerateCustomerVeryEarly" },
                        veryEarly.File.Blocks[0].Hooks.Hooks, "远早钩子");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P07b",
                Description = "before + 钩子全名报错并说明只能配 on",
                Input = "before shutter_closed_late do forget end",
                Body = ctx =>
                {
                    CompileResult result = H.Compile("before shutter_closed_late do forget end");
                    ctx.False(result.Success, "应编译失败");
                    ctx.Equal(1, result.Diagnostics.Count, "诊断数：" + H.Errors(result));
                    ctx.Contains(result.Diagnostics[0].Message, "只能配 'on'", "诊断内容");
                    ctx.False(result.File.Blocks[0].IsValid, "块应被标记为无效");
                }
            });

            // ---------------------------------------------------------------- P08 take 子句

            const string takeFull =
                "before waking_up do take 5 per contraband, *.食物 where value >= 200 " +
                "order by value desc from front, \"儿童背包\"#BACKPACK_TAG with free >= 4 end";

            cases.Add(new TestCase
            {
                Id = "P08a",
                Description = "take 子句按固定顺序完整解析",
                Input = takeFull,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(takeFull);
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal(5, take.Count.Value, "数量");
                    ctx.True(take.Per, "per");
                    ctx.Equal(2, take.What.Items.Length, "选择器项数");
                    ctx.Equal("contraband", take.What.Items[0].Text, "第一项核心词");
                    ctx.Equal(NameKind.Any, take.What.Items[1].Kind, "第二项核心词 *");
                    ctx.Equal(ModifierKind.Category, take.What.Items[1].Modifiers[0].Kind, "分类修饰词");
                    ctx.Equal("食物", take.What.Items[1].Modifiers[0].Value, "分类名");

                    CondCompare where = H.Comparison(take.Where, "value");
                    ctx.Equal(CompareOp.GreaterEqual, where.Op, "where 比较符");
                    ctx.Equal(200L, where.Value.IntValue, "where 值");

                    ctx.Equal(SortKey.Value, take.Sort.Key, "排序键");
                    ctx.True(take.Sort.Descending, "降序");
                    ctx.True(take.SortSpecified, "排序已显式指定");

                    ctx.Equal(2, take.From.Length, "地址数");
                    ctx.Equal("front", take.From[0].Name.Text, "第一个地址");
                    ctx.Equal(NameKind.Quoted, take.From[1].Name.Kind, "第二个地址类型");
                    ctx.Equal("儿童背包", take.From[1].Name.Text, "第二个地址文本");
                    ctx.Equal(ModifierKind.Tag, take.From[1].Name.Modifiers[0].Kind, "地址标签修饰符");
                    ctx.Equal("BACKPACK_TAG", take.From[1].Name.Modifiers[0].Value, "地址标签");

                    CondCompare with = H.Comparison(take.With, "free");
                    ctx.Equal(CompareOp.GreaterEqual, with.Op, "with 比较符");
                    ctx.Equal(4L, with.Value.IntValue, "with 值");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P08b",
                Description = "take 子句乱序报错（where 写在 from 之后）",
                Input = "before waking_up do take from front where value > 1 end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do take from front where value > 1 end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "顺序", "诊断内容");
                    ctx.Contains(file.Diagnostics[0].Message, "where", "诊断内容");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P08c",
                Description = "take 缺少 from 报错",
                Input = "before waking_up do take 5 contraband end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do take 5 contraband end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "缺少 'from'", "诊断内容");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            // ---------------------------------------------------------------- P09 put 子句

            const string putFull =
                "before waking_up do put 3 contraband where value >= 200 to hidden, back " +
                "with locked = false slot index 3 overflow stop end";

            cases.Add(new TestCase
            {
                Id = "P09a",
                Description = "put 子句按固定顺序完整解析",
                Input = putFull,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(putFull);
                    PutStatement put = H.Statement<PutStatement>(file, 0);
                    ctx.Equal(3, put.Count.Value, "数量");
                    ctx.Equal("contraband", put.What.Items[0].Text, "选择器");
                    ctx.Equal(200L, H.Comparison(put.Where, "value").Value.IntValue, "where 值");
                    ctx.Equal(2, put.To.Length, "目标数");
                    ctx.Equal("hidden", put.To[0].Name.Text, "第一个目标");
                    ctx.Equal("back", put.To[1].Name.Text, "第二个目标");
                    ctx.Equal(CompareOp.Equal, H.Comparison(put.With, "locked").Op, "with 比较符");
                    ctx.Equal(SlotKind.Index, put.Slot.Kind, "slot 类型");
                    ctx.Equal(3, put.Slot.Index, "slot 序号");
                    ctx.Equal(Overflow.Stop, put.Overflow, "overflow 策略");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P09b",
                Description = "put 子句乱序报错（where 写在 to 之后）",
                Input = "before waking_up do put to hidden where value > 1 end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do put to hidden where value > 1 end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "顺序", "诊断内容");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P09c",
                Description = "put 缺少 to 报错",
                Input = "before waking_up do put 3 contraband end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do put 3 contraband end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "缺少 'to'", "诊断内容");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P09d",
                Description = "slot 的四种写法与 overflow 默认值",
                Input = "before waking_up do put to showcase slot at 2 3 end",
                Body = ctx =>
                {
                    ScriptFile at = H.ParseOk("before waking_up do put to showcase slot at 2 3 end");
                    PutStatement atPut = H.Statement<PutStatement>(at, 0);
                    ctx.Equal(SlotKind.At, atPut.Slot.Kind, "slot at 类型");
                    ctx.Equal(2, atPut.Slot.X, "slot at x");
                    ctx.Equal(3, atPut.Slot.Y, "slot at y");

                    ScriptFile auto = H.ParseOk("before waking_up do put to showcase end");
                    PutStatement autoPut = H.Statement<PutStatement>(auto, 0);
                    ctx.Equal(SlotKind.Auto, autoPut.Slot.Kind, "slot 默认 auto");
                    ctx.Equal(Overflow.Skip, autoPut.Overflow, "overflow 默认 skip");
                    ctx.False(autoPut.SlotSpecified, "slot 未显式指定");

                    ScriptFile keep = H.ParseOk("before waking_up do put to showcase slot keep end");
                    ctx.Equal(SlotKind.Keep, H.Statement<PutStatement>(keep, 0).Slot.Kind, "slot keep");

                    ScriptFile overflow = H.ParseOk("before waking_up do put to back overflow skip end");
                    ctx.Equal(Overflow.Skip, H.Statement<PutStatement>(overflow, 0).Overflow, "overflow skip");
                }
            });

            const string pourSource =
                "before waking_up do pour from #BOTTLE_TAG with 重金属 > 100ml " +
                "to drain, #BOTTLE_TAG with liquid = 0 end";

            cases.Add(new TestCase
            {
                Id = "P09e",
                Description = "pour 子句顺序：from → with → to → with",
                Input = pourSource,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(pourSource);
                    PourStatement pour = H.Statement<PourStatement>(file, 0);
                    ctx.Equal(1, pour.From.Length, "源数量");
                    ctx.Equal(NameKind.Any, pour.From[0].Name.Kind, "源核心词省略");
                    ctx.Equal(ModifierKind.Tag, pour.From[0].Name.Modifiers[0].Kind, "源标签");
                    ctx.Equal(CompareOp.Greater, H.Comparison(pour.FromCond, "重金属").Op, "源条件比较符");
                    ctx.Equal(100000L,
                        H.Comparison(pour.FromCond, "重金属").Value.VolumeUnits(), "100ml 换算");
                    ctx.Equal(2, pour.To.Length, "目标数量");
                    ctx.Equal("drain", pour.To[0].Name.Text, "第一个目标");
                    ctx.Equal(CompareOp.Equal, H.Comparison(pour.ToCond, "liquid").Op, "目标条件比较符");
                    ctx.Equal(0L, H.Comparison(pour.ToCond, "liquid").Value.IntValue, "目标条件值");
                }
            });

            // ---------------------------------------------------------------- P10 多地址/per/排序

            cases.Add(new TestCase
            {
                Id = "P10a",
                Description = "多地址、per、order by 全键位",
                Input = "before waking_up do take 2 per from front, back, showcase end",
                Body = ctx =>
                {
                    ScriptFile multi = H.ParseOk("before waking_up do take 2 per from front, back, showcase end");
                    TakeStatement take = H.Statement<TakeStatement>(multi, 0);
                    ctx.Equal(2, take.Count.Value, "数量");
                    ctx.True(take.Per, "per");
                    ctx.Equal(3, take.From.Length, "地址数");
                    ctx.Equal("front", take.From[0].Name.Text, "地址顺序 0");
                    ctx.Equal("back", take.From[1].Name.Text, "地址顺序 1");
                    ctx.Equal("showcase", take.From[2].Name.Text, "地址顺序 2");

                    string[] keys = { "value", "base_value", "size", "id", "uid", "name" };
                    SortKey[] expected =
                    {
                        SortKey.Value, SortKey.BaseValue, SortKey.Size,
                        SortKey.Id, SortKey.Uid, SortKey.Name
                    };
                    for (int i = 0; i < keys.Length; i++)
                    {
                        string source = "before waking_up do take 1 order by " + keys[i] +
                                        " asc from front end";
                        ScriptFile file = H.ParseOk(source);
                        TakeStatement sorted = H.Statement<TakeStatement>(file, 0);
                        ctx.Equal(expected[i], sorted.Sort.Key, "排序键 " + keys[i]);
                        ctx.False(sorted.Sort.Descending, "升序 " + keys[i]);
                    }

                    ScriptFile desc = H.ParseOk("before waking_up do take 1 order by value desc from front end");
                    ctx.True(H.Statement<TakeStatement>(desc, 0).Sort.Descending, "降序");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P10b",
                Description = "未知排序键报错并列出候选",
                Input = "before waking_up do take 1 order by mana from front end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("before waking_up do take 1 order by mana from front end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "未知的排序键", "诊断内容");
                    ctx.Contains(file.Diagnostics[0].Message, "base_value", "候选列表");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            // ---------------------------------------------------------------- P11 选择器

            const string selectorSource =
                "before waking_up do take 5 kids_backpack, \"儿童背包\"#BACKPACK_TAG, `2865`, *, " +
                "#CONTRABAND_ITEM_TAG, @WEAPON, .食物, *#CONTRABAND_ITEM_TAG@WEAPON.食物 from front end";

            cases.Add(new TestCase
            {
                Id = "P11a",
                Description = "选择器全部形态：裸词/引号/反引号/*/#/@//逗号 OR",
                Input = selectorSource,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(selectorSource);
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal(8, take.What.Items.Length, "选择器项数");

                    ctx.Equal(NameKind.Bare, take.What.Items[0].Kind, "项0 裸词");
                    ctx.Equal("kids_backpack", take.What.Items[0].Text, "项0 文本");

                    ctx.Equal(NameKind.Quoted, take.What.Items[1].Kind, "项1 引号");
                    ctx.Equal("儿童背包", take.What.Items[1].Text, "项1 文本");
                    ctx.Equal(1, take.What.Items[1].Modifiers.Length, "项1 修饰词数");
                    ctx.Equal(ModifierKind.Tag, take.What.Items[1].Modifiers[0].Kind, "项1 标签");

                    ctx.Equal(NameKind.Backtick, take.What.Items[2].Kind, "项2 反引号");
                    ctx.Equal("2865", take.What.Items[2].Text, "项2 文本");
                    ctx.True(take.What.Items[2].IsUid, "项2 是 uid");

                    ctx.Equal(NameKind.Any, take.What.Items[3].Kind, "项3 *");
                    ctx.Equal(0, take.What.Items[3].Modifiers.Length, "项3 无修饰词");

                    ctx.Equal(ModifierKind.Tag, take.What.Items[4].Modifiers[0].Kind, "项4 标签");
                    ctx.Equal("CONTRABAND_ITEM_TAG", take.What.Items[4].Modifiers[0].Value, "项4 标签值");

                    ctx.Equal(ModifierKind.Type, take.What.Items[5].Modifiers[0].Kind, "项5 类型");
                    ctx.Equal("WEAPON", take.What.Items[5].Modifiers[0].Value, "项5 类型值");

                    ctx.Equal(ModifierKind.Category, take.What.Items[6].Modifiers[0].Kind, "项6 分类");
                    ctx.Equal("食物", take.What.Items[6].Modifiers[0].Value, "项6 分类值");

                    ctx.Equal(3, take.What.Items[7].Modifiers.Length, "项7 三个修饰词 AND");
                    ctx.Equal(ModifierKind.Tag, take.What.Items[7].Modifiers[0].Kind, "项7 修饰词0");
                    ctx.Equal(ModifierKind.Type, take.What.Items[7].Modifiers[1].Kind, "项7 修饰词1");
                    ctx.Equal(ModifierKind.Category, take.What.Items[7].Modifiers[2].Kind, "项7 修饰词2");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P11b",
                Description = "反引号纯数字 = uid，非数字 = 内部 id",
                Input = "before waking_up do take `2865`, `kids_backpack` from front end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("before waking_up do take `2865`, `kids_backpack` from front end");
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal(NameKind.Backtick, take.What.Items[0].Kind, "项0 类型");
                    ctx.True(take.What.Items[0].IsUid, "项0 纯数字按 uid");
                    ctx.Equal("2865", take.What.Items[0].Text, "项0 文本");

                    ctx.Equal(NameKind.Backtick, take.What.Items[1].Kind, "项1 类型");
                    ctx.False(take.What.Items[1].IsUid, "项1 非数字按内部 id");
                    ctx.Equal("kids_backpack", take.What.Items[1].Text, "项1 文本");
                }
            });

            // ---------------------------------------------------------------- P12 条件

            cases.Add(new TestCase
            {
                Id = "P12a",
                Description = "谓词优先级：or < and < not，括号分组",
                Input = "before waking_up when a and b or c do end",
                Body = ctx =>
                {
                    Cond root = H.OnlyBlock(H.ParseOk("before waking_up when a and b or c do end")).When;
                    CondOr or = Check.Type<CondOr>(root, "a and b or c 顶层");
                    Check.Type<CondAnd>(or.Left, "顶层 or 的左侧是 and");
                    Check.Type<CondCompare>(or.Right, "顶层 or 的右侧是字段");

                    Cond second = H.OnlyBlock(H.ParseOk("before waking_up when a or b and c do end")).When;
                    CondOr or2 = Check.Type<CondOr>(second, "a or b and c 顶层");
                    Check.Type<CondCompare>(or2.Left, "or 左侧是字段");
                    Check.Type<CondAnd>(or2.Right, "or 右侧是 and");

                    Cond third = H.OnlyBlock(H.ParseOk("before waking_up when not a and b do end")).When;
                    CondAnd and3 = Check.Type<CondAnd>(third, "not a and b 顶层");
                    Check.Type<CondNot>(and3.Left, "not 绑定 a");
                    Check.Type<CondCompare>(and3.Right, "and 右侧是字段");

                    Cond fourth = H.OnlyBlock(H.ParseOk("before waking_up when (a or b) and not (c) do end")).When;
                    CondAnd and4 = Check.Type<CondAnd>(fourth, "(a or b) and not (c) 顶层");
                    Check.Type<CondOr>(and4.Left, "括号里的 or");
                    Check.Type<CondNot>(and4.Right, "括号外的 not");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P12b",
                Description = "has：when 带主体、with 省略主体、数量比较",
                Input = "before waking_up when front has >= 3 contraband do end",
                Body = ctx =>
                {
                    Cond cond = H.OnlyBlock(H.ParseOk(
                        "before waking_up when front has >= 3 contraband do end")).When;
                    CondHas has = Check.Type<CondHas>(cond, "when 里的 has");
                    ctx.NotNull(has.Subject, "when 里的 has 必须有主体");
                    ctx.Equal("front", has.Subject.Name.Text, "has 主体");
                    ctx.True(has.HasComparison, "has 带数量比较");
                    ctx.Equal(CompareOp.GreaterEqual, has.Op, "has 比较符");
                    ctx.Equal(3L, has.Count, "has 数量");
                    ctx.Equal("contraband", has.What.Items[0].Text, "has 宾语");

                    CondHas paneHas = Check.Type<CondHas>(H.OnlyBlock(H.ParseOk(
                        "before waking_up when fridge freeze has > 0 * do end")).When, "栏 has");
                    ctx.Equal("fridge", paneHas.Subject.Name.Text, "栏 has 主体");
                    ctx.Equal("freeze", paneHas.Subject.Pane, "栏 has 栏名");
                    ctx.Equal(NameKind.Any, paneHas.What.Items[0].Kind, "has 宾语 *");

                    ScriptFile withSource = H.ParseOk(
                        "before waking_up do take 5 from #BACKPACK_TAG with free >= 4 and has 违禁品 end");
                    TakeStatement take = H.Statement<TakeStatement>(withSource, 0);
                    CondAnd withAnd = Check.Type<CondAnd>(take.With, "with 里的 and");
                    Check.Type<CondCompare>(withAnd.Left, "with 左侧容器字段");
                    CondHas withHas = Check.Type<CondHas>(withAnd.Right, "with 右侧 has");
                    ctx.Null(withHas.Subject, "with 里的 has 省略主体");
                    ctx.Equal("违禁品", withHas.What.Items[0].Text, "with has 宾语");

                    ScriptFile bad = H.Parse("before waking_up when has contraband do end");
                    ctx.Equal(1, bad.Diagnostics.Count, "when 里省略 has 主体应报错：" + H.Errors(bad));
                    ctx.Contains(bad.Diagnostics[0].Message, "主体", "诊断内容");
                    ctx.Equal(0, bad.Blocks.Count, "坏块不应产出");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P12c",
                Description = "谓词：in / like / regexp",
                Input = "before waking_up when type in (FOOD, MEDICAL) do end",
                Body = ctx =>
                {
                    CondIn inCond = Check.Type<CondIn>(H.OnlyBlock(H.ParseOk(
                        "before waking_up when type in (FOOD, MEDICAL) do end")).When, "in 条件");
                    ctx.Equal("type", inCond.Path.Name, "in 字段");
                    ctx.Equal(2, inCond.Values.Length, "in 值数量");
                    ctx.Equal(ValueKind.Identifier, inCond.Values[0].Kind, "值0 类型");
                    ctx.Equal("FOOD", inCond.Values[0].Text, "值0");
                    ctx.Equal("MEDICAL", inCond.Values[1].Text, "值1");

                    CondLike like = Check.Type<CondLike>(H.OnlyBlock(H.ParseOk(
                        "before waking_up when name like \"%背包\" do end")).When, "like 条件");
                    ctx.Equal("name", like.Path.Name, "like 字段");
                    ctx.Equal("%背包", like.Pattern, "like 模式");

                    CondRegexp regexp = Check.Type<CondRegexp>(H.OnlyBlock(H.ParseOk(
                        "before waking_up when id regexp \"^kids_.*$\" do end")).When, "regexp 条件");
                    ctx.Equal("id", regexp.Path.Name, "regexp 字段");
                    ctx.Equal("^kids_.*$", regexp.Pattern, "regexp 模式");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P12d",
                Description = "事件字段 event.xxx 与模组前缀字段 modid:字段",
                Input = "on afterhour_arrive_late when event.location = \"dock\" do forget end",
                Body = ctx =>
                {
                    const string eventSource =
                        "on afterhour_arrive_late when event.location = \"dock\" do forget end";
                    ScriptFile file = H.ParseOk(eventSource);
                    CondCompare comparison = H.Comparison(H.OnlyBlock(file).When, "location");
                    ctx.True(comparison.Path.IsEventField, "标记为事件字段");
                    ctx.Equal("event.location", comparison.Path.Text, "字段全名");
                    ctx.Equal(ValueKind.String, comparison.Value.Kind, "事件字段值类型");
                    ctx.Equal("dock", comparison.Value.Text, "事件字段值");

                    CompileResult result = H.CompileOk(eventSource);
                    ctx.SameSet(new[] { "OnAfterhourArriveLate" },
                        result.File.Blocks[0].Hooks.Hooks, "事件字段块的钩子");

                    const string scopedSource =
                        "before waking_up when mymod:mana >= 10 do forget end";
                    ScriptFile scoped = H.ParseOk(scopedSource);
                    CondCompare scopedComparison = H.Comparison(H.OnlyBlock(scoped).When, "mana");
                    ctx.Equal("mymod", scopedComparison.Path.Scope, "字段来源前缀");
                    ctx.Equal("mymod:mana", scopedComparison.Path.Text, "带前缀的字段全名");
                }
            });

            // ---------------------------------------------------------------- P13 字面量归类

            const string literalCondition =
                "before waking_up when a = 10 and b = 1.2 and c = 1.2L and d = 120ml and e = 5ul " +
                "and f = 10% and g = true and h = STOLEN_TAG do end";

            cases.Add(new TestCase
            {
                Id = "P13b",
                Description = "条件里的字面量归类（整数/小数/容量/百分比/布尔/裸标识符）",
                Input = literalCondition,
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk(literalCondition);
                    Cond when = H.OnlyBlock(file).When;
                    List<CondCompare> comparisons = ConditionShape.Comparisons(when);
                    ctx.Equal(8, comparisons.Count, "比较项数量");

                    ctx.Equal(ValueKind.Int, comparisons[0].Value.Kind, "a = 10 类型");
                    ctx.Equal(10L, comparisons[0].Value.IntValue, "a = 10 值");

                    ctx.Equal(ValueKind.Decimal, comparisons[1].Value.Kind, "b = 1.2 类型");
                    ctx.Near(1.2, comparisons[1].Value.Number, 1e-9, "b = 1.2 值");

                    ctx.Equal(ValueKind.Volume, comparisons[2].Value.Kind, "c = 1.2L 类型");
                    ctx.Equal(VolumeUnit.Liter, comparisons[2].Value.Unit, "c 单位");
                    ctx.Equal(1200000L, comparisons[2].Value.VolumeUnits(), "1.2L 换算");

                    ctx.Equal(ValueKind.Volume, comparisons[3].Value.Kind, "d = 120ml 类型");
                    ctx.Equal(VolumeUnit.Milliliter, comparisons[3].Value.Unit, "d 单位");
                    ctx.Equal(120000L, comparisons[3].Value.VolumeUnits(), "120ml 换算");

                    ctx.Equal(ValueKind.Volume, comparisons[4].Value.Kind, "e = 5ul 类型");
                    ctx.Equal(VolumeUnit.Microliter, comparisons[4].Value.Unit, "e 单位");
                    ctx.Equal(5L, comparisons[4].Value.VolumeUnits(), "5ul 换算");

                    ctx.Equal(ValueKind.Percent, comparisons[5].Value.Kind, "f = 10% 类型");
                    ctx.Near(10, comparisons[5].Value.Number, 1e-9, "10% 数值");

                    ctx.Equal(ValueKind.Bool, comparisons[6].Value.Kind, "g = true 类型");
                    ctx.True(comparisons[6].Value.BoolValue, "g = true 值");

                    ctx.Equal(ValueKind.Identifier, comparisons[7].Value.Kind, "h = 裸标识符类型");
                    ctx.Equal("STOLEN_TAG", comparisons[7].Value.Text, "h 值");
                }
            });

            // ---------------------------------------------------------------- P14 保留字

            cases.Add(new TestCase
            {
                Id = "P14a",
                Description = "保留字当名字裸写报错",
                Input = "before waking_up do take at from front end",
                Body = ctx =>
                {
                    ScriptFile selector = H.Parse("before waking_up do take at from front end");
                    ctx.Equal(1, selector.Diagnostics.Count, "诊断数：" + H.Errors(selector));
                    ctx.Contains(selector.Diagnostics[0].Message, "保留字", "诊断内容");
                    ctx.Contains(selector.Diagnostics[0].Message, "'at'", "诊断内容");
                    ctx.Equal(0, selector.Blocks.Count, "坏块不应产出");

                    ScriptFile address = H.Parse("before waking_up do take from at end");
                    ctx.Equal(1, address.Diagnostics.Count, "地址里的保留字诊断数：" + H.Errors(address));
                    ctx.Contains(address.Diagnostics[0].Message, "保留字", "地址诊断内容");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P14b",
                Description = "保留字用反引号/引号转义可以通过",
                Input = "before waking_up do take `at`, \"at\" from front end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("before waking_up do take `at`, \"at\" from front end");
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal(2, take.What.Items.Length, "选择器项数");
                    ctx.Equal(NameKind.Backtick, take.What.Items[0].Kind, "项0 类型");
                    ctx.Equal("at", take.What.Items[0].Text, "项0 文本");
                    ctx.Equal(NameKind.Quoted, take.What.Items[1].Kind, "项1 类型");
                    ctx.Equal("at", take.What.Items[1].Text, "项1 文本");
                }
            });

            // ---------------------------------------------------------------- P15 lang 声明

            cases.Add(new TestCase
            {
                Id = "P15a",
                Description = "-- lang: zh, en 声明被识别（有序）",
                Input = "-- lang: zh, en\nbefore waking_up do forget end",
                Body = ctx =>
                {
                    ScriptFile file = H.ParseOk("-- lang: zh, en\nbefore waking_up do forget end");
                    ctx.True(file.LanguageDeclared, "应标记为已声明语言");
                    ctx.Equal(2, file.Languages.Count, "语言数量");
                    ctx.Equal("zh", file.Languages[0], "第一语言");
                    ctx.Equal("en", file.Languages[1], "第二语言");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P15b",
                Description = "非法语言代码报错并列出可用语言",
                Input = "-- lang: zz\nbefore waking_up do forget end",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("-- lang: zz\nbefore waking_up do forget end");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "未知语言代码", "诊断内容");
                    ctx.Contains(file.Diagnostics[0].Message, "ptBR", "候选列表");
                    ctx.False(file.LanguageDeclared, "非法声明不应生效");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P15c",
                Description = "lang 重复声明与写在块之后都报错",
                Input = "-- lang: zh\n-- lang: en\nbefore waking_up do forget end",
                Body = ctx =>
                {
                    ScriptFile duplicate = H.Parse("-- lang: zh\n-- lang: en\nbefore waking_up do forget end");
                    ctx.Equal(1, duplicate.Diagnostics.Count, "重复声明诊断数：" + H.Errors(duplicate));
                    ctx.Contains(duplicate.Diagnostics[0].Message, "重复", "重复声明诊断内容");

                    ScriptFile late = H.Parse("before waking_up do forget end\n-- lang: zh\n");
                    ctx.Equal(1, late.Diagnostics.Count, "迟到声明诊断数：" + H.Errors(late));
                    ctx.Contains(late.Diagnostics[0].Message, "第一个块之前", "迟到声明诊断内容");

                    ScriptFile none = H.ParseOk("before waking_up do forget end");
                    ctx.False(none.LanguageDeclared, "未声明语言不算错误");
                }
            });

            // ---------------------------------------------------------------- P16 错误恢复

            const string recoverySource =
                "before waking_up do\n" +
                "    take 5 contraband\n" +
                "end\n" +
                "\n" +
                "after shutter_closed do\n" +
                "    take from front\n" +
                "    put to hidden\n" +
                "end\n";

            cases.Add(new TestCase
            {
                Id = "P16a",
                Description = "错误恢复：一个块坏，其他块照常产出",
                Input = recoverySource,
                Body = ctx =>
                {
                    ScriptFile file = H.Parse(recoverySource);
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Equal(1, file.Blocks.Count, "好块数量");
                    Block block = file.Blocks[0];
                    ctx.Equal(5, block.Line, "好块行号");
                    ctx.Equal("shutter_closed", block.Trigger.Events[0].Name, "好块事件");
                    ctx.Equal(2, block.Statements.Count, "好块语句数");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P16b",
                Description = "错误恢复：缺 end 的块不吞掉下一个块",
                Input = "before waking_up do\n    take from front\n\nafter shutter_closed do\n    take from back\nend\n",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse(
                        "before waking_up do\n    take from front\n\nafter shutter_closed do\n    take from back\nend\n");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "缺少 'end'", "诊断内容");
                    ctx.Equal(1, file.Blocks.Count, "好块数量");
                    Block block = file.Blocks[0];
                    ctx.Equal("shutter_closed", block.Trigger.Events[0].Name, "好块事件");
                    ctx.Equal(1, block.Statements.Count, "好块语句数");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P16c",
                Description = "空文件与纯注释文件不报错、不产块",
                Input = "-- 只有注释\n\n",
                Body = ctx =>
                {
                    ScriptFile empty = H.Parse("");
                    ctx.Equal(0, empty.Blocks.Count, "空文件块数");
                    ctx.Equal(0, empty.Diagnostics.Count, "空文件诊断数：" + H.Errors(empty));

                    ScriptFile comments = H.Parse("-- 只有注释\n-- 第二行\n\n");
                    ctx.Equal(0, comments.Blocks.Count, "纯注释块数");
                    ctx.Equal(0, comments.Diagnostics.Count, "纯注释诊断数：" + H.Errors(comments));
                }
            });

            cases.Add(new TestCase
            {
                Id = "P16d",
                Description = "顶层垃圾不吞掉后面的好块",
                Input = "junk junk\nbefore waking_up do forget end\n",
                Body = ctx =>
                {
                    ScriptFile file = H.Parse("junk junk\nbefore waking_up do forget end\n");
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Equal(1, file.Blocks.Count, "好块数量");
                    ctx.Equal("waking_up", file.Blocks[0].Trigger.Events[0].Name, "好块事件");
                }
            });

            cases.Add(new TestCase
            {
                Id = "P16e",
                Description = "畸形输入不抛出、都能给出诊断（含编译期）",
                Input = "见用例内的 25 段畸形脚本",
                Body = ctx =>
                {
                    string[] malformed =
                    {
                        "end",
                        "before",
                        "before do end",
                        "before waking_up",
                        "before waking_up do",
                        "before waking_up do end end",
                        "before waking_up do take end",
                        "before waking_up do take 5 from end",
                        "before waking_up do put 5 to end",
                        "before waking_up do pour end",
                        "before waking_up do take from front, end",
                        "before waking_up when do end",
                        "before waking_up when ( do end",
                        "before waking_up when a = do end",
                        "before waking_up when a in () do end",
                        "before waking_up when a like 1 do end",
                        "before waking_up do take `2865 from front end",
                        "before waking_up do take \"unterminated from front end",
                        "before waking_up do take from 5 end",
                        "take from front end",
                        "before waking_up do take from front where end",
                        "before waking_up do take 5 contraband order by from front end",
                        "before waking_up do put to back slot ban end",
                        "before waking_up do put to back overflow maybe end",
                        "before waking_up do forget 5 end"
                    };

                    foreach (string source in malformed)
                    {
                        ScriptFile file = H.Parse(source);
                        ctx.True(file.Diagnostics.Count >= 1, "畸形输入应有诊断：" + source);
                        foreach (Diagnostic diagnostic in file.Diagnostics)
                        {
                            ctx.True(diagnostic.Line >= 1, "诊断行号 >= 1：" + source);
                            ctx.True(diagnostic.Column >= 1, "诊断列号 >= 1：" + source);
                            ctx.False(string.IsNullOrEmpty(diagnostic.Message), "诊断说明非空：" + source);
                        }

                        // The compiler must also survive whatever came out of the parser.
                        CompileResult result = H.Compile(source);
                        ctx.True(result.Diagnostics.Count >= 1, "编译期也应有诊断：" + source);
                    }
                }
            });

            // ---------------------------------------------------------------- P17 黄金文件

            cases.Add(new TestCase
            {
                Id = "P17",
                Description = "黄金文件 fixtures/example.pssh：AST 关键字段断言",
                Input = "fixtures/example.pssh（见文件）",
                Body = ctx =>
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "fixtures", "example.pssh");
                    if (!File.Exists(path))
                    {
                        throw new AssertFailed("找不到黄金文件：" + path);
                    }
                    string source = File.ReadAllText(path);

                    ScriptFile file = H.ParseOk(source);
                    ctx.Equal(5, file.Blocks.Count, "块数");
                    ctx.False(file.LanguageDeclared, "未声明 lang 不算错误");

                    Block block0 = file.Blocks[0];
                    ctx.Equal(TimingWord.Before, block0.Trigger.Timing, "块1 时机");
                    ctx.Equal("waking_up", block0.Trigger.Events[0].Name, "块1 事件");
                    TakeStatement take0 = (TakeStatement)block0.Statements[0];
                    ctx.Equal(5, take0.Count.Value, "块1 数量");
                    ctx.True(take0.Per, "块1 per");
                    ctx.Null(take0.What, "块1 无选择器");
                    CondNot notBroken = Check.Type<CondNot>(take0.Where, "块1 where 结构");
                    CondCompare broken = Check.Type<CondCompare>(notBroken.Inner, "块1 where 内层");
                    ctx.Equal("broken", broken.Path.Name, "块1 字段");
                    ctx.True(broken.ImplicitTrue, "裸布尔字段按 = true 处理");
                    ctx.Equal("back", take0.From[0].Name.Text, "块1 来源");
                    ctx.Equal("showcase", ((PutStatement)block0.Statements[1]).To[0].Name.Text, "块1 目标");

                    Block block1 = file.Blocks[1];
                    ctx.Equal(TimingWord.After, block1.Trigger.Timing, "块2 时机");
                    ctx.Equal("shutter_closed", block1.Trigger.Events[0].Name, "块2 事件");
                    TakeStatement take1 = (TakeStatement)block1.Statements[0];
                    ctx.Equal("fridge", take1.From[0].Name.Text, "块2 来源");
                    ctx.Equal("chill", take1.From[0].Pane, "块2 栏");

                    Block block2 = file.Blocks[2];
                    CondAnd when2 = Check.Type<CondAnd>(block2.When, "块3 when");
                    CondCompare day = Check.Type<CondCompare>(when2.Left, "块3 when 左侧");
                    ctx.Equal("day", day.Path.Name, "块3 字段");
                    ctx.Equal(10L, day.Value.IntValue, "块3 值");
                    CondHas has = Check.Type<CondHas>(when2.Right, "块3 when 右侧");
                    ctx.Equal("front", has.Subject.Name.Text, "块3 has 主体");
                    ctx.Equal("contraband", has.What.Items[0].Text, "块3 has 宾语");
                    TakeStatement take2 = (TakeStatement)block2.Statements[0];
                    ctx.Equal("contraband", take2.What.Items[0].Text, "块3 选择器");
                    ctx.Equal(SortKey.Value, take2.Sort.Key, "块3 排序键");
                    ctx.True(take2.Sort.Descending, "块3 降序");
                    ctx.Equal(200L, H.Comparison(take2.Where, "value").Value.IntValue, "块3 where 值");
                    ctx.Equal("hidden", ((PutStatement)block2.Statements[1]).To[0].Name.Text, "块3 目标");

                    Block block3 = file.Blocks[3];
                    TakeStatement take3 = (TakeStatement)block3.Statements[0];
                    ctx.Null(take3.What, "块4 无选择器（#BACKPACK_TAG 是地址）");
                    ctx.Equal(NameKind.Any, take3.From[0].Name.Kind, "块4 省略核心词 = *");
                    ctx.Equal(1, take3.From[0].Name.Modifiers.Length, "块4 修饰词数");
                    ctx.Equal(ModifierKind.Tag, take3.From[0].Name.Modifiers[0].Kind, "块4 修饰词类型");
                    ctx.Equal("BACKPACK_TAG", take3.From[0].Name.Modifiers[0].Value, "块4 标签");

                    Block block4 = file.Blocks[4];
                    List<CondCompare> when4 = ConditionShape.Comparisons(block4.When);
                    ctx.Equal(2, when4.Count, "块5 条件数量");
                    ctx.Equal("day", when4[0].Path.Name, "块5 条件0");
                    ctx.Equal("cash", when4[1].Path.Name, "块5 条件1");
                    ctx.Equal(CompareOp.Less, when4[1].Op, "块5 cash 比较符");
                    TakeStatement take4 = (TakeStatement)block4.Statements[0];
                    ctx.Equal(NameKind.Any, take4.What.Items[0].Kind, "块5 选择器 *");
                    ctx.Equal(CompareOp.LessEqual,
                        H.Comparison(take4.Where, "value").Op, "块5 where 比较符");

                    CompileResult result = H.Compile(source);
                    ctx.True(result.Success, "黄金文件应编译成功：" + H.Errors(result));
                    ctx.SameSet(new[] { "OnWakingUpEarly" }, result.File.Blocks[0].Hooks.Hooks, "块1 钩子");
                    ctx.SameSet(new[] { "OnShutterClosedLate" }, result.File.Blocks[1].Hooks.Hooks, "块2 钩子");
                    ctx.SameSet(new[] { "OnShutterClosedLate" }, result.File.Blocks[2].Hooks.Hooks, "块3 钩子");
                    ctx.SameSet(new[] { "OnReturningStoreLate" }, result.File.Blocks[3].Hooks.Hooks, "块4 钩子");
                    ctx.SameSet(new[] { "OnShutterClosedLate" }, result.File.Blocks[4].Hooks.Hooks, "块5 钩子");
                }
            });

            return cases;
        }
    }
}
