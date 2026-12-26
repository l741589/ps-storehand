using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Tests
{
    /// <summary>Parser tests for SCRIPT_SPEC v0.39 (v0.39).</summary>
    internal static class ParserTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            return new[]
            {
                Case("Branch01", "分支边界与嵌套", "on test when exists(* from back) do " +
                    "if cash > .world:day then if open then forget end elseif count(* from memory) = 0 then " +
                    "take * else forget end forget end", (ctx, file) =>
                {
                    ctx.False(file.HasErrors, "可解析");
                    var steps = file.Blocks[0].Statements;
                    var choice = (IfStatement)steps[0];
                    ctx.Equal(3, choice.Branches.Count, "三个分支");
                    ctx.Equal("world:day", ((CondCompare)choice.Branches[0].Test).RightField.Path.Text, "强制字段");
                    ctx.True(choice.Branches[0].Body[0] is IfStatement, "嵌套");
                    ctx.Null(choice.Branches[2].Test, "else");
                    ctx.Equal(2, steps.Count, "外层");
                }),
                Case("Sequence01", "层级过滤、字段路径与并集",
                    "on test do take *[sum(groups[enabled].items[].value) > max(>> *.value, > *.value)] end",
                    (ctx, file) =>
                {
                    ctx.False(file.HasErrors, "可解析");
                    var cmp = (CondCompare)((Take)file.Blocks[0].Statements[0]).Source.What.Items[0].Filter;
                    ctx.Equal(5, cmp.Aggregate.Branches[0].Steps.Count, "路径步数");
                    ctx.True(cmp.RightAggregate.Relative, "相对路径");
                    ctx.Equal(2, cmp.RightAggregate.Branches.Count, "并集");
                }),
                Case("Sequence02", "禁止聚合内 where", "on test when exists(* from back where value > 0) do end",
                    (ctx, file) => ctx.True(file.HasErrors, "拒绝 where")),
                Case("Branch02", "缺少 then", "on test do if open do forget end end",
                    (ctx, file) => ctx.True(file.HasErrors, "拒绝 do")),
                Case("Options01", "独立操作数和范围",
                    "on test do take 3 max by value A from 2 B, C > to 1 min by inventory:free D::* " +
                    "use 1 A on 2 max by age B pour 2 A into 3 B within 1 C do pin 2 * on end end", (ctx, file) =>
                {
                    var steps = file.Blocks[0].Statements;
                    var take = (Take)steps[0];
                    ctx.Equal(3, take.Source.Options.Count.Value, "物品");
                    ctx.Equal(2, take.Source.FromOptions.Count.Value, "范围");
                    ctx.Equal(2, take.Source.From.Length, "来源分支");
                    ctx.Equal("inventory:free", take.ToOptions.Sort.Path, "目标");
                    ctx.Equal(2, ((UseOn)steps[1]).Target.Options.Count.Value, "use");
                    ctx.Equal(3, ((Pour)steps[2]).To.Ref.Options.Count.Value, "pour");
                    ctx.Equal(1, ((Within)steps[3]).ScopeOptions.Count.Value, "within");
                }),
                Case("Options02", "显式操作数与特殊端点",
                    "on test do activate 1 #TAG toggle @TYPE unload [broken] put 2 to back pour faucet into 1 A pour 1 B into drain end",
                    (ctx, file) =>
                {
                    ctx.True(new Compiler().Compile("on test do pour 1 max by 水 A from back into 1 min by 水 A from back end", "rank.pssh").Success, "同类容器");
                    foreach (var bad in new[] { "take", "take 2 from back", "take where broken", "take A to",
                        "activate", "toggle 1", "unload max by value", "pin on", "use on A", "use A on",
                        "pour into A", "pour A into", "pour 2 faucet into A", "pour A into 2 drain",
                        "take A, 2 B", "take A from 2 memory", "put to", "activate 2147483648 A" })
                        ctx.False(new Compiler().Compile("on test do " + bad + " end", "bad.pssh").Success, bad);
                }),
                Case("Repeat01", "重复上限与语句边界",
                    "on test do take 1 * from inv to memory overflow repeat put 1 to back overflow repeat 9999 forget end",
                    (ctx, file) =>
                {
                    var steps = file.Blocks[0].Statements;
                    ctx.Equal(3, steps.Count, "语句数");
                    var take = (Take)steps[0];
                    var put = (Put)steps[1];
                    ctx.Equal(Overflow.Repeat, take.Overflow, "take");
                    ctx.Equal(1000, take.RepeatLimit, "默认轮数");
                    ctx.Equal(Overflow.Repeat, put.Overflow, "put");
                    ctx.Equal(9999, put.RepeatLimit, "显式轮数");
                    foreach (string bad in new[] { "repeat 0", "repeat -1", "repeat 1.5", "repeat 2147483648", "skip 2", "stop 2" })
                        ctx.True(!new Compiler().Compile("on test do put to back overflow " + bad + " end", "bad.pssh").Success, bad);
                }),
                Case("HDR-01", "禁用脚本只保留 test，包括混合触发器和原生钩子",
                    "\uFEFF-- lang: zh\n-- disabled: true\nafter close_store, test do forget end\n" +
                    "on shutter_opened_early do forget end\non test do forget end", (ctx, file) =>
                {
                    var result = new Compiler().Compile(file);
                    ctx.True(file.Disabled && Lexer.IsDisabled(file.Source) && result.Success, "列表与编译一致");
                    ctx.Equal(1, result.Blocks[0].Hooks.Count, "混合触发器只保留一个");
                    ctx.True(result.Blocks[0].Hooks.Contains("test"), "混合 test");
                    ctx.Equal(0, result.Blocks[1].Hooks.Count, "原生事件已屏蔽");
                    ctx.True(result.Blocks[2].Hooks.Contains("test"), "单独 test");
                }),
                Case("HDR-02", "只有文件开头的 disabled: true 才禁用", "after sleep do forget end", (ctx, file) =>
                {
                    foreach (var prefix in new[] { "", "--disabled: false", "-- disabled: 1", "-- disabled: true extra", "-- note: disabled: true" })
                    {
                        string source = prefix + "\n" + file.Source + "\n-- disabled: true";
                        var result = new Compiler().Compile(source, "enabled.pssh");
                        ctx.True(result.Success && !Lexer.IsDisabled(source) && !result.File.Disabled &&
                            result.Blocks[0].Hooks.Contains("OnWakingUpLate"), prefix);
                    }
                    ctx.True(Lexer.IsDisabled("--DISABLED : TRUE\n--lang: en\n" + file.Source), "忽略大小写");
                }),
                Case("HDR-03", "启用删除整行，禁用插入首行或仅替换 false",
                    "on test do forget end", (ctx, file) =>
                {
                    string body = "-- lang: zh\r\n" + file.Source + "\r\n-- disabled: true";
                    string off = Lexer.ToggleDisabled(body);
                    ctx.Equal("-- disabled: true\r\n" + body, off, "首行与换行");
                    ctx.Equal(body, Lexer.ToggleDisabled(off), "恢复草稿");
                    ctx.Equal("--lang: en\n  --Disabled : true  \n", Lexer.ToggleDisabled("--lang: en\n  --Disabled : FALSE  \n"), "只改值");
                    ctx.Equal("--lang: en\n", Lexer.ToggleDisabled("--lang: en\n  --disabled:true"), "末行");
                    ctx.Equal("", Lexer.ToggleDisabled(Lexer.ToggleDisabled("")), "空脚本");
                    ctx.Equal("--disabled:false\n", Lexer.ToggleDisabled("--disabled:true\n--disabled:false\n--disabled:true"), "清除全部 true");
                }),
                Case("L01", "§4.1 完整脚本的五个块", SpecExample, (ctx, file) =>
                {
                    ctx.Equal(5, file.Blocks.Count, "块数");
                    ctx.True(file.Diagnostics.Count == 0, "无诊断");
                    Block first = file.Blocks[0];
                    ctx.Equal(TimingWord.After, first.Trigger.Timing, "① after");
                    ctx.Equal("sleep", first.Trigger.Events[0].Name, "① 事件");
                    ctx.Equal(2, first.Statements.Count, "① 语句数");
                    var take = (Take)first.Statements[0];
                    ctx.Equal(5, take.Source.Options.Count.HasValue ? take.Source.Options.Count.Value : -1, "① 数量");
                    ctx.True(take.Source.Where is CondNot, "① where not broken");
                    ctx.Equal("back", take.Source.From[0].Name.Text, "① 来源");
                    ctx.True(take.To == null, "① 默认写暂存");
                }),

                Case("L02", "最小块", "after sleep do\n take * from hidden\n put to showcase\nend", (ctx, file) =>
                {
                    ctx.Equal(1, file.Blocks.Count, "块数");
                    var take = (Take)file.Blocks[0].Statements[0];
                    ctx.Equal("hidden", take.Source.From[0].Name.Text, "来源 hidden");
                    ctx.True(take.To == null, "默认 memory");
                    var put = (Put)file.Blocks[0].Statements[1];
                    ctx.Equal("showcase", put.To[0].Name.Text, "目标 showcase");
                }),

                Case("L03", "take 全子句：数量/排序/选择器/from/where/to/overflow",
                    "after close_store do\n take 5 max by value contraband from front where value >= 200 to hidden overflow stop\nend",
                    (ctx, file) =>
                {
                    var take = (Take)file.Blocks[0].Statements[0];
                    ctx.Equal(5, take.Source.Options.Count.Value, "数量");
                    ctx.True(take.Source.Options.Sort.Specified, "排序已写");
                    ctx.Equal("value", take.Source.Options.Sort.Path, "排序键");
                    ctx.True(take.Source.Options.Sort.Descending, "max = 降序");
                    ctx.Equal("contraband", take.Source.What.Items[0].Text, "选择器");
                    ctx.Equal("front", take.Source.From[0].Name.Text, "来源");
                    var cmp = (CondCompare)take.Source.Where;
                    ctx.Equal("value", cmp.Path.Name, "条件字段");
                    ctx.Equal(CompareOp.GreaterEqual, cmp.Op, "条件操作符");
                    ctx.Equal("hidden", take.To[0].Name.Text, "目标");
                    ctx.Equal(Overflow.Stop, take.Overflow, "overflow stop");
                }),

                Case("L04", "memory：默认写入与 from memory",
                    "on test do\n take 10 * from back\n take 5 * from memory to front\nend", (ctx, file) =>
                {
                    var t1 = (Take)file.Blocks[0].Statements[0];
                    ctx.True(t1.To == null, "t1 默认 memory");
                    var t2 = (Take)file.Blocks[0].Statements[1];
                    ctx.True(t2.Source.FromMemory, "t2 from memory");
                    ctx.True(t2.Source.From.Length == 0, "t2 没有真实来源");
                    ctx.Equal("front", t2.To[0].Name.Text, "t2 目标 front");
                }),

                Case("L05", "put 的 count/sort/选择器/to",
                    "on test do\n put 3 min by value contraband to hidden\nend", (ctx, file) =>
                {
                    var put = (Put)file.Blocks[0].Statements[0];
                    ctx.Equal(3, put.Options.Count.Value, "数量");
                    ctx.True(put.Options.Sort.Specified, "排序");
                    ctx.Equal("value", put.Options.Sort.Path, "键");
                    ctx.False(put.Options.Sort.Descending, "min = 升序");
                    ctx.Equal("contraband", put.What.Items[0].Text, "选择器");
                    ctx.Equal("hidden", put.To[0].Name.Text, "目标");
                }),

                Case("L06", "within 作用域（可嵌套）",
                    "on test do\n within back, back_counter do\n take 5 contraband\n within front do\n take *\n end\n end\nend", (ctx, file) =>
                {
                    ctx.Equal(1, file.Blocks.Count, "块数");
                    var within = (Within)file.Blocks[0].Statements[0];
                    ctx.Equal(2, within.Scope.Length, "作用域地址数");
                    ctx.Equal(2, within.Body.Count, "体内语句数");
                    var inner = (Within)within.Body[1];
                    ctx.Equal("front", inner.Scope[0].Name.Text, "内层作用域");
                }),

                Case("L07", "pour 物品操作数 + faucet/drain",
                    "on test do\n pour 瓶装水 from back into #BOTTLE_TAG from front where liquid = 0\n pour 瓶装水 from back into drain\n pour faucet into 空瓶 from front\nend", (ctx, file) =>
                {
                    var p1 = (Pour)file.Blocks[0].Statements[0];
                    ctx.True(p1.From.Ref != null, "p1 源是物品引用");
                    ctx.Equal("back", p1.From.Ref.From[0].Name.Text, "p1 源地址");
                    ctx.Equal("BOTTLE_TAG", p1.To.Ref.What.Items[0].Modifiers[0].Value, "p1 目标标签");
                    ctx.Equal("front", p1.To.Ref.From[0].Name.Text, "p1 目标地址");
                    ctx.NotNull(p1.To.Ref.Where, "p1 目标 where");

                    var p2 = (Pour)file.Blocks[0].Statements[1];
                    ctx.True(p2.To.Drain, "p2 to drain");
                    var p3 = (Pour)file.Blocks[0].Statements[2];
                    ctx.True(p3.From.Faucet, "p3 from faucet");
                }),

                Case("L08", "物品动作 activate/toggle/unload/pin/use",
                    "on test do\n activate fridge from back\n toggle * #FRIDGE_TAG from back\n unload fridge from back\n pin \"儿童背包\" from inv on\n use water_test_strip from inv on water_bottle from back\nend", (ctx, file) =>
                {
                    var verbs = file.Blocks[0].Statements;
                    ctx.Equal(5, verbs.Count, "语句数");
                    ctx.Equal("activate", verbs[0].Keyword, "activate");
                    ctx.Equal(VerbKind.Toggle, ((Verb)verbs[1]).VerbKind, "toggle");
                    ctx.Equal("unload", verbs[2].Keyword, "unload");
                    var pin = (Pin)verbs[3];
                    ctx.True(pin.State, "pin on");
                    var use = (UseOn)verbs[4];
                    ctx.Equal("water_test_strip", use.Source.What.Items[0].Text, "use 源");
                    ctx.Equal("water_bottle", use.Target.What.Items[0].Text, "use 目标");
                }),

                Case("L09", "cell：auto/keep/坐标+rot+flip",
                    "on test do\n put to hidden:cell(2 3 rot 90 flip)\n put to back:cell(auto)\n take * from back:cell(0 0)\nend", (ctx, file) =>
                {
                    var p1 = (Put)file.Blocks[0].Statements[0];
                    ctx.Equal(CellKind.At, p1.To[0].Cell.Kind, "kind At");
                    ctx.Equal(2, p1.To[0].Cell.X, "X");
                    ctx.Equal(3, p1.To[0].Cell.Y, "Y");
                    ctx.Equal(90, p1.To[0].Cell.Rot, "rot");
                    ctx.True(p1.To[0].Cell.Flip, "flip");
                    var p2 = (Put)file.Blocks[0].Statements[1];
                    ctx.Equal(CellKind.Auto, p2.To[0].Cell.Kind, "auto");
                    var t = (Take)file.Blocks[0].Statements[2];
                    ctx.Equal(CellKind.At, t.Source.From[0].Cell.Kind, "来源 cell 0 0");
                }),

                Case("L10", "has：地址内含物修饰",
                    "on test do\n take * from front:has(> contraband >= 3)\n take * from #BACKPACK_TAG:has(违禁品)\nend", (ctx, file) =>
                {
                    var t1 = (Take)file.Blocks[0].Statements[0];
                    ctx.NotNull(t1.Source.From[0].Name.Has, "has 第1个");
                    ctx.True(t1.Source.From[0].Name.Has.HasComparison, "有比较");
                    ctx.Equal(3L, t1.Source.From[0].Name.Has.Count, "数量");
                    ctx.Equal("contraband", t1.Source.From[0].Name.Has.What.Items[0].Text, "选择器");
                    var t2 = (Take)file.Blocks[0].Statements[1];
                    ctx.False(t2.Source.From[0].Name.Has.HasComparison, "省略比较符");
                    ctx.Equal("违禁品", t2.Source.From[0].Name.Has.What.Items[0].Text, "中文选择器");
                }),

                Case("L11", "属性只约束紧挨的地址",
                    "on test do\n take * from back[free >= 2], back_counter\nend", (ctx, file) =>
                {
                    var take = (Take)file.Blocks[0].Statements[0];
                    ctx.Equal(2, take.Source.From.Length, "地址数");
                    ctx.NotNull(take.Source.From[0].Name.Filter, "第一个有条件");
                    ctx.Null(take.Source.From[1].Name.Filter, "第二个没有");
                }),

                Case("L12", "多事件/中文事件/钩子全名",
                    "before open_store, 关店 do\n take * from back\nend\nafter 关店 do\n take * from front\nend\non shutter_closed_late do\n take * from front\nend", (ctx, file) =>
                {
                    ctx.Equal(3, file.Blocks.Count, "块数");
                    ctx.Equal(2, file.Blocks[0].Trigger.Events.Count, "多事件");
                    ctx.Equal("关店", file.Blocks[1].Trigger.Events[0].Name, "中文事件");
                    ctx.Equal("shutter_closed_late", file.Blocks[2].Trigger.Events[0].Name, "钩子全名");
                }),

                Case("L13", "条件：not/括号/and/or/like/in",
                    "on test do\n take * from front where not contraband and (value >= 200 or name like \"%背包\")\n take * from front where type in (FOOD, MEDICAL)\nend", (ctx, file) =>
                {
                    var t1 = (Take)file.Blocks[0].Statements[0];
                    var and = (CondAnd)t1.Source.Where;
                    ctx.True(and.Right is CondOr, "括号 or");
                    var t2 = (Take)file.Blocks[0].Statements[1];
                    ctx.True(t2.Source.Where is CondIn, "in");
                }),

                Case("Members", "成员判断、带引号的类别和负数",
                    "on test do take * where type has FOOD take * where tag not has X " +
                    "take * where tag has all (A, B) take * where feature.hasName.modValue = -75 " +
                    "take * where feature.'Water purity' = 'Pure water' end", (ctx, file) =>
                {
                    Cond Read(int i) => ((Take)file.Blocks[0].Statements[i]).Source.Where;
                    ctx.Equal(Membership.Any, ((CondIn)Read(0)).Mode, "has");
                    ctx.Equal(Membership.None, ((CondIn)Read(1)).Mode, "not has");
                    ctx.Equal(Membership.All, ((CondIn)Read(2)).Mode, "has all");
                    ctx.Equal("modValue", ((CondCompare)Read(3)).Path.Member, "member");
                    ctx.Equal(-75L, ((CondCompare)Read(3)).Value.IntValue, "negative");
                    ctx.Equal("Water purity", ((CondCompare)Read(4)).Path.Key, "quoted category");
                }),

                Case("L14", "坏语句只影响自身并给出诊断",
                    "on test do\n take * from\n take * from back\nend", (ctx, file) =>
                {
                    ctx.Equal(1, file.Blocks.Count, "块仍存在");
                    ctx.True(file.Diagnostics.Count > 0, "有诊断");
                    ctx.Equal(1, file.Blocks[0].Statements.Count, "好的语句保留");
                }),

                Case("L15", "坏块恢复后继续解析下一个块",
                    "after a when do\nend\nafter b do\n take * from back\nend", (ctx, file) =>
                {
                    ctx.Equal(2, file.Blocks.Count, "两个块");
                    ctx.True(file.Diagnostics.Count > 0, "有诊断");
                    ctx.True(file.Blocks[1].IsValid, "第二个块有效");
                }),

                Case("L16", "选择器：显示名/星号+标签/uid",
                    "on test do\n take \"儿童背包\"#BACKPACK_TAG, *#STOLEN_TAG, `2865` from front\nend", (ctx, file) =>
                {
                    var take = (Take)file.Blocks[0].Statements[0];
                    var items = take.Source.What.Items;
                    ctx.Equal(3, items.Length, "三个选择器");
                    ctx.Equal(NameKind.Quoted, items[0].Kind, "引号");
                    ctx.Equal("BACKPACK_TAG", items[0].Modifiers[0].Value, "标签修饰");
                    ctx.Equal(NameKind.Any, items[1].Kind, "星号");
                    ctx.Equal(NameKind.Backtick, items[2].Kind, "反引号");
                    ctx.True(items[2].IsUid, "纯数字 = uid");
                }),

                Case("L17", "虚拟根与暂存别名",
                    "on test do\n take * from 默认\n put to 垃圾桶\n take * from trashbin\n take * from 暂存 to back\nend", (ctx, file) =>
                {
                    var t1 = (Take)file.Blocks[0].Statements[0];
                    ctx.Equal("默认", t1.Source.From[0].Name.Text, "默认");
                    var p1 = (Put)file.Blocks[0].Statements[1];
                    ctx.Equal("垃圾桶", p1.To[0].Name.Text, "垃圾桶");
                    var t2 = (Take)file.Blocks[0].Statements[2];
                    ctx.Equal("trashbin", t2.Source.From[0].Name.Text, "trashbin");
                }),

                Case("P01", "复合范围和条件边界",
                    "on test do within back >, front >> where free>0 do take >> A#T B[value>1,not broken] to :root C::chill:cell(1 2) where free>2 end end", (ctx,file) =>
                {
                    ctx.Equal(0,file.Diagnostics.Count,"诊断");
                    var w = (Within)file.Blocks[0].Statements[0];
                    ctx.Equal(Relation.Direct,w.Scope[0].Name.Tail,"首分支");
                    ctx.Equal(Relation.Deep,w.Scope[1].Name.Tail,"次分支");
                    var t = (Take)w.Body[0];
                    ctx.True(t.Source.What.Items[0].Next.Filter is CondAnd,"属性条件");
                    ctx.True(t.To[0].Name.Global,"全局根");
                    ctx.Equal("chill",t.To[0].Name.Next.Pane,"栏");
                    ctx.NotNull(t.To[0].With,"目标条件");
                }),
                Case("P02", "has 的三类大于号",
                    "on test do take A:has(> B[value>50] > 3) end", (ctx,file) =>
                {
                    ctx.Equal(0,file.Diagnostics.Count,"诊断");
                    var h = ((Take)file.Blocks[0].Statements[0]).Source.What.Items[0].Has;
                    ctx.Equal(3L,h.Count,"数量");
                    ctx.Equal(Relation.Direct,h.What.Items[0].Link,"子级");
                }),
                Case("P03", "修饰与后代",
                    "on test do take A#T, A #T end", (ctx,file) =>
                {
                    var names = ((Take)file.Blocks[0].Statements[0]).Source.What.Items;
                    ctx.Equal(1,names[0].Modifiers.Length,"紧贴");
                    ctx.Equal(1,names[1].Next.Modifiers.Length,"后代");
                }),
                Case("P-LOC", "本地化修饰词与带空格的类型名",
                    "on test do take @医疗品#赃物, *@'Household Good' end", (ctx, file) =>
                {
                    ctx.Equal(0, file.Diagnostics.Count, "诊断");
                    var items = ((Take)file.Blocks[0].Statements[0]).Source.What.Items;
                    ctx.Equal(ModifierKind.Type, items[0].Modifiers[0].Kind, "类型");
                    ctx.Equal("医疗品", items[0].Modifiers[0].Value, "中文类型");
                    ctx.Equal(ModifierKind.Tag, items[0].Modifiers[1].Kind, "标签");
                    ctx.Equal("赃物", items[0].Modifiers[1].Value, "中文标签");
                    ctx.Equal("Household Good", items[1].Modifiers[0].Value, "英文类型");
                }),
                Case("P-DOT", "已删除分类选择器", "on test do take .食物 end", (ctx, file) =>
                {
                    ctx.Equal("parse.category_removed", file.Diagnostics[0].Code, "迁移提示");
                    var attached = Parser.Parse("on test do take *.FOOD end", "old.pssh");
                    ctx.Equal("parse.category_removed", attached.Diagnostics[0].Code, "紧贴核心词");
                }),
                Case("L18", "单行块与 CRLF",
                    "after close_store do take * from front put to hidden end\r\n", (ctx, file) =>
                {
                    ctx.Equal(1, file.Blocks.Count, "块数");
                    ctx.Equal(2, file.Blocks[0].Statements.Count, "语句数");
                    ctx.True(file.Diagnostics.Count == 0, "无诊断");
                })
            };
        }

        private const string SpecExample =
            "-- ①\nafter sleep do\n    take 5 * from back where not broken\n    put to showcase\nend\n" +
            "-- ②\nafter close_store do\n    take * from fridge::chill\n    put to back\nend\n" +
            "-- ③\nafter close_store when day >= 10 do\n    take max by value contraband from front where value >= 200\n    put to hidden\nend\n" +
            "-- ④\nafter return do\n    take * from #BACKPACK_TAG\n    put to back\nend\n" +
            "-- ⑤\nafter open_store when day >= 10 and cash < 5000 do\n    take * where value <= 50 from front\n    put to trashbin\nend";

        private static TestCase Case(string id, string description, string source, Action<Ctx, ScriptFile> body)
        {
            return new TestCase
            {
                Id = id,
                Description = description,
                Input = source,
                Body = ctx =>
                {
                    ScriptFile file = Parser.Parse(source, "lang2.pssh");
                    body(ctx, file);
                }
            };
        }
    }
}
