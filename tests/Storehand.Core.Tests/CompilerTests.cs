using System;
using System.Collections.Generic;
using Storehand.Core.Lang;

namespace Storehand.Core.Tests
{
    /// <summary>Load-time validation tests for SCRIPT_SPEC v0.41 events and existing compiler rules.</summary>
    internal static class CompilerTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            return new[]
            {
                Case("KEY1", "组合键规范化和去重", "on test, key ' shift + CTRL + f6 ', key 'Ctrl+Shift+F6' when open = false do forget end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "编译");
                        var mask = r.Blocks[0].Hooks;
                        ctx.True(mask.Count == 2 && mask.Contains("test") && mask.Contains("key_down:Ctrl+Shift+F6"), "标准名");
                    }),
                Case("KEY2", "仅松开绑定", "after key 'Ctrl+F6' do forget end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "编译");
                        var hooks = new HashSet<string>(r.Blocks[0].Hooks.Hooks);
                        var p = new List<KeyPress>(KeyPress.Bind(hooks))[0];
                        ctx.True(p.Up() == null, "未按先松");
                        ctx.True(p.Down(KeyModifiers.Ctrl) == null, "按下不执行");
                        ctx.True(p.Up() == "key_up:Ctrl+F6" && p.Up() == null, "松开不依赖当前修饰键且只触发一次");
                        p.Down(KeyModifiers.None);
                        ctx.True(p.Up() == null, "后按 Ctrl 无效");
                        p.Down(KeyModifiers.Ctrl);
                        p.Reset();
                        ctx.True(p.Up() == null, "输入中断");
                    }),
                Case("KEY3", "禁用只留测试", "-- disabled: true\non key 'Num0', test do forget end\nafter key 'Alt+1' do forget end",
                    (ctx, r) => ctx.True(r.Success && r.Blocks[0].Hooks.Count == 1 && r.Blocks[0].Hooks.Contains("test") &&
                        r.Blocks[1].Hooks.Count == 0, "禁用")),
                Case("KEY4", "无效键名和时序", "before key 'F6' do forget end",
                    (ctx, r) =>
                    {
                        ctx.True(!r.Success && HasCode(r, "compile.key_before"), "禁止 before");
                        foreach (string key in new[] { "", "Ctrl", "Ctrl+CTRL+A", "A+B", "F13", "Alt++1", "Mouse0", "1+Ctrl" })
                        {
                            var bad = new Compiler().Compile("on key '" + key + "' do forget end");
                            ctx.True(!bad.Success && HasCode(bad, "compile.key_invalid"), key);
                        }
                        ctx.True(HasCode(new Compiler().Compile("on key F6 do forget end"), "parse.key_string"), "需要引号");
                    }),
                Case("KEY5", "按下松开配对与重载", "after key 'F6' do forget end\non key 'F6', key 'Ctrl+F6' do forget end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "编译");
                        var hooks = new HashSet<string>();
                        foreach (var b in r.Blocks) hooks.UnionWith(b.Hooks.Hooks);
                        var presses = new List<KeyPress>(KeyPress.Bind(hooks));
                        ctx.True(presses.Count == 2, "同一组合仅监听一次");
                        foreach (var p in presses)
                        {
                            bool ctrl = p.Chord.Modifiers == KeyModifiers.Ctrl;
                            ctx.True(p.Down(KeyModifiers.Ctrl) == (ctrl ? "key_down:Ctrl+F6" : null), "精确匹配");
                            ctx.True(p.Up() == null, "无误触");
                            ctx.True(p.Down(KeyModifiers.None) == (ctrl ? null : "key_down:F6"), "单键");
                        }
                        foreach (var p in KeyPress.Bind(hooks)) ctx.True(p.Up() == null, "重载丢弃旧状态");
                        foreach (var p in presses) ctx.True(p.Up() == (p.Chord.Modifiers == KeyModifiers.None ? "key_up:F6" : null), "配对");
                    }),
                Case("TAB1", "分页名与层级", "on test do take rat from back to `410806`::storage::第1页 take A::storage::\"幼鼠 区\" end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "分页名");
                        var tab = ((Take)r.Blocks[0].Statements[0]).To[0].Name;
                        ctx.True(tab.BeforePane.Pane == "storage" && tab.TabCaption == "第1页" && !tab.QuotedPane, "目标分页");
                        var quoted = ((Take)r.Blocks[0].Statements[1]).Source.What.Items[0];
                        ctx.True(quoted.QuotedPane && quoted.TabCaption == "幼鼠 区", "引用分页名");
                    }),
                Case("DEEP1", "跨层面板", "on test do take `rat` from back to `410806`:::第1页 take A:has(:::幼鼠区) from B::storage:::\"0\"::0 end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "跨层目标与来源");
                        var tab = ((Take)r.Blocks[0].Statements[0]).To[0].Name;
                        ctx.True(tab.DeepPane && tab.TabCaption == "第1页", "目标");
                        var source = ((Take)r.Blocks[0].Statements[1]).Source;
                        var path = source.From[0].Name;
                        ctx.True(!path.DeepPane && path.BeforePane.DeepPane && path.BeforePane.QuotedPane &&
                            !path.BeforePane.BeforePane.DeepPane && source.What.Items[0].Has.What.Items[0].DeepPane,
                            "混合路径逐层保留");
                    }),
                Case("DEEP2", "跨层仅接受名称", "on test do take A:::0 end", (ctx, r) =>
                {
                    ctx.False(r.Success, "拒绝序号");
                    foreach (var suffix in new[] { "*", "1", "\"\"", ":name" })
                        ctx.False(new Compiler().Compile("on test do take A::: " + suffix + " end").Success, suffix);
                }),
                Case("DEEP3", "不同搜索深度", "on test do pour A from B::input into A from B:::input end",
                    (ctx, r) => ctx.True(r.Success, "区分严格与跨层地址")),
                Case("PAN1", "多层面板与计数", "on test do take A:has(::storage::*[locked] >= 2) end",
                    (ctx, r) =>
                    {
                        ctx.True(r.Success, "面板查询");
                        var has = ((Take)r.Blocks[0].Statements[0]).Source.What.Items[0].Has;
                        var path = has.What.Items[0];
                        ctx.True(has.Panels && has.Count == 2 && path.Pane == "*" &&
                            path.BeforePane.Pane == "storage" && path.Filter != null, "保留每层路径");
                    }),
                Case("PAN2", "嵌套面板查询", "on test do take A:not(:has(::chill[locked=true])) from B::0::1 end",
                    (ctx, r) => ctx.True(r.Success, "否定与序号")),
                Case("PAN3", "面板计数与物品不可混用", "on test do take A:has(::0,B) end",
                    (ctx, r) => ctx.False(r.Success, "混合列表")),
                Case("PAN4", "禁止反向混写", "on test do take A:has(B,::0) end",
                    (ctx, r) => ctx.False(r.Success, "混合列表")),
                Case("PAN5", "不同面板的同序号子栏", "on test do pour A from B::input::0 into A from B::output::0 end",
                    (ctx, r) => ctx.True(r.Success, "不同来源")),
                Case("PER1", "拒绝分组配额", "on test do take 1 per A end", (ctx, r) =>
                {
                    foreach (var action in new[] { "take 1 per A", "put 1 PER to back", "take 1 per from memory", "take per" })
                    {
                        var result = new Compiler().Compile("on test do forget end\non test do " + action + " end");
                        ctx.True(!result.Success && HasCode(result, "parse.per_unsupported"), action);
                    }
                }),
                Case("PER2", "转义名称", "on test do take `per` where id='per' end -- per",
                    (ctx, r) => ctx.True(r.Success, "per 作为文本")),
                Case("P04", "拒绝暂存路径下钻", "on test do take A B from memory end",
                    (ctx, r) => ctx.True(HasCode(r, "parse.memory_path"), "平面暂存")),
                Case("P05", "未知伪类", "on test do take A:emty end",
                    (ctx, r) => ctx.True(HasCode(r, "parse.unknown_pseudo"), "伪类拼写")),
                Case("P06", "递归验证嵌套字段", "on test do take A:has(> B[fre>0]) end", (ctx, r) =>
                {
                    var compiler = new Compiler { KnownSelectorField = key => key == "free" };
                    var checkedScript = compiler.Compile("on test do take A:has(> B[fre>0]) end");
                    ctx.True(HasCode(checkedScript, "compile.selector_field"), "未知字段");
                }),
                Case("P07", "禁止路径中途重置根", "on test do take A :root B end",
                    (ctx, r) => ctx.False(r.Success, "根位置")),
                Case("P08", "拒绝前置数量", "on test do take A:has(>= 3 B) end",
                    (ctx, r) => ctx.False(r.Success, "末尾比较")),
                Case("R01", "机器栏与隐藏槽位",
                    "on test do\n take * from 磁带机::仓库\n put to vending_machine::inventory\n take * from doc_slot\nend",
                    (ctx, result) => ctx.True(result.Success, "支持双冒号栏和槽位")),
                Case("R02", "槽位无栏且诊断隐藏内部名",
                    "on test do\n take * from backpack_slot::0\nend", (ctx, result) =>
                {
                    ctx.True(HasCode(result, "compile.root_pane"), "拒绝槽位栏");
                    ctx.True(RootNames.TryResolve("柜台", out string name) && name == "counter", "柜台");
                    ctx.True(RootNames.TryResolve("垃圾桶", out name) && name == "trashbin", "垃圾桶");
                    ctx.False(RootNames.TryResolve("trashcan", out name), "废弃根");
                    ctx.False(RootNames.Redact("backpack_slot").Contains("_slot"), "隐藏");
                }),

                Case("C2-01", "test 的中英文名与三种时机都只绑定 test 钩子",
                    "before test do\n take * from back\nend\n" +
                    "after test do\n take * from back\nend\n" +
                    "on test do\n take * from back\nend\n" +
                    "before 测试 do\n take * from back\nend\n" +
                    "after 测试 do\n take * from back\nend\n" +
                    "on 测试 do\n take * from back\nend",
                    (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(6, result.Blocks.Count, "块数");
                    for (int i = 0; i < result.Blocks.Count; i++)
                    {
                        Block block = result.Blocks[i];
                        ctx.Equal(1, block.Hooks.Count, "钩子数");
                        ctx.Equal("test", block.Hooks.Hooks[0], "钩子名");
                    }
                }),

                Case("C2-02", "未知事件报错并只列出公开事件",
                    "after no_such_event do\n take * from back\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.unknown_event"), "提示未知事件");
                    string message = MessageOf(result, "compile.unknown_event");
                    foreach (string name in new[] { "open_store", "close_store", "travel", "return", "sleep", "test" })
                        ctx.Contains(message, name, "候选含公开事件 " + name);
                    ctx.NotContains(message, "shutter_opened", "候选不含已移除事件");
                }),

                Case("C2-03", "公开事件不接受 on，只接受 before/after",
                    "on open_store do\n take * from back\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.timing_unsupported"), "提示时机不支持");
                    string message = MessageOf(result, "compile.timing_unsupported");
                    ctx.Contains(message, "Available: before / after", "可用时机只列 before / after");
                }),

                Case("C2-04", "白名单原生钩子名只能配 on",
                    "on shutter_closed_late do\n take * from front\nend\nbefore shutter_closed_late do\n take * from front\nend",
                    (ctx, result) =>
                {
                    ctx.False(result.Success, "整体有错误");
                    ctx.True(result.Blocks[0].IsValid, "第一个块有效");
                    ctx.False(result.Blocks[1].IsValid, "第二个块无效");
                    ctx.Equal(1, result.Blocks[0].Hooks.Count, "只绑定一个钩子");
                    ctx.Equal("OnShutterClosedLate", result.Blocks[0].Hooks.Hooks[0], "原生钩子");
                    ctx.True(HasCode(result, "compile.hook_requires_on"), "提示原生钩子只能配 on");
                }),

                Case("C2-05", "根容器不能写栏",
                    "on test do\n take * from front::0\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.root_pane"), "提示栏错误");
                }),

                Case("C2-06", "默认/default 只能作来源",
                    "on test do\n put to 默认\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.default_source_only"), "提示来源限制");
                }),

                Case("C2-07", "put 不能以 memory 为目标",
                    "on test do\n put to memory\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                }),

                Case("C2-08", "faucet/drain 只能出现在 pour 的正确一侧",
                    "on test do\n take * from faucet\nend\non test do\n pour drain into 瓶 from back\nend\non test do\n pour faucet into drain\nend",
                    (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.faucet_special"), "faucet 位置");
                    ctx.True(HasCode(result, "compile.drain_target_only"), "drain 位置");
                    ctx.True(HasCode(result, "compile.faucet_drain_forbidden"), "禁止组合");
                }),

                Case("C2-09", "cell auto/keep 只能写在目标地址",
                    "on test do\n take * from back:cell(auto)\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.cell_source_only"), "提示来源 cell");
                }),

                Case("C2-10", "中文根名规范化成内部名",
                    "on test do\n take * from 后台 to 展示柜\nend", (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    var take = (Take)result.Blocks[0].Statements[0];
                    ctx.Equal("back", take.Source.From[0].Name.Text, "后台 → back");
                    ctx.Equal("showcase", take.To[0].Name.Text, "展示柜 → showcase");
                }),

                Case("C2-11", "pour 源目标不能是同一个容器",
                    "on test do\n pour 瓶 from back into 瓶 from back\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.pour_same_container"), "提示同容器");
                }),

                Case("C2-12", "完整脚本无错误",
                    "after close_store when day >= 10 do\n take 5 max by value contraband from front where value >= 200 to hidden:cell(2 3)\nend\n" +
                    "after sleep do\n within back do\n take 5 * from #BACKPACK_TAG[free >= 4]\n put to showcase\n end\nend",
                    (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(2, result.ValidBlocks().Count, "两个有效块");
                }),

                Case("C2-13", "坏块损坏自身但不影响好块",
                    "after close_store do\n take 1 * from inv\nend\nafter close_store do\n totally bogus tokens\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "整体有错误");
                    ctx.Equal(1, result.ValidBlocks().Count, "有效块数");
                }),

                Case("C2-14", "test 事件的物品选择器可保留中文名",
                    "-- lang: zh\n\nafter test do\n    take 食物 from showcase to 柜台\nend\n", (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(1, result.ValidBlocks().Count, "一个有效块");
                    var take = (Take)result.ValidBlocks()[0].Statements[0];
                    ctx.True(take.Source.What != null && take.Source.What.Items.Length == 1, "解析出选择器");
                    ctx.Equal("食物", take.Source.What.Items[0].Text, "选择器文本");
                }),

                Case("C2-15", "五个公开事件的中英文名与 before/after 精确绑定", "on test do\n forget\nend", (ctx, result) =>
                {
                    ctx.True(result.Success, "测试块可编译");
                    var compiler = new Compiler();
                    ctx.Equal(6, compiler.Events.Definitions.Count, "5 个公开事件和 test");
                    ctx.SameSet(new[] { "open_store", "close_store", "travel", "return", "sleep", "test" },
                        compiler.Events.BaseNames(), "公开事件名单");

                    var cases = new[]
                    {
                        new[] { "open_store", "开店", "OnShutterOpenedEarly", "OnShutterOpenedLate" },
                        new[] { "close_store", "关店", "OnShutterClosedEarly", "OnShutterClosedLate" },
                        new[] { "travel", "出发", "OnAfterhourArriveEarly", "OnAfterhourArriveLate" },
                        new[] { "return", "返回", "OnAfterhourLeaveEarly", "OnAfterhourLeaveLate" },
                        new[] { "sleep", "睡觉", "OnGoingSleepEarly", "OnWakingUpLate" }
                    };
                    foreach (string[] row in cases)
                    {
                        foreach (string name in new[] { row[0], row[1] })
                        {
                            CompileResult before = compiler.Compile("before " + name + " do\n forget\nend", "events.pssh");
                            ctx.True(before.Success && before.Blocks[0].Hooks.Count == 1 &&
                                     before.Blocks[0].Hooks.Contains(row[2]), "before " + name);
                            CompileResult after = compiler.Compile("after " + name + " do\n forget\nend", "events.pssh");
                            ctx.True(after.Success && after.Blocks[0].Hooks.Count == 1 &&
                                     after.Blocks[0].Hooks.Contains(row[3]), "after " + name);
                            foreach (string timing in new[] { "very_before", "very_after", "init", "on" })
                            {
                                CompileResult bad = compiler.Compile(timing + " " + name + " do\n forget\nend", "events.pssh");
                                ctx.False(bad.Success, timing + " " + name + " 必须失败");
                            }
                        }
                    }
                }),

                Case("C2-16", "on 只接受十个白名单原生钩子名与 test", "on test do\n forget\nend", (ctx, result) =>
                {
                    ctx.True(result.Success, "on test 可编译");
                    var compiler = new Compiler();
                    var expected = new[,]
                    {
                        { "shutter_opened_early", "OnShutterOpenedEarly" },
                        { "shutter_opened_late", "OnShutterOpenedLate" },
                        { "shutter_closed_early", "OnShutterClosedEarly" },
                        { "shutter_closed_late", "OnShutterClosedLate" },
                        { "afterhour_arrive_early", "OnAfterhourArriveEarly" },
                        { "afterhour_arrive_late", "OnAfterhourArriveLate" },
                        { "afterhour_leave_early", "OnAfterhourLeaveEarly" },
                        { "afterhour_leave_late", "OnAfterhourLeaveLate" },
                        { "going_sleep_early", "OnGoingSleepEarly" },
                        { "waking_up_late", "OnWakingUpLate" }
                    };
                    var seen = new HashSet<string>();
                    for (int i = 0; i < expected.GetLength(0); i++)
                    {
                        string script = expected[i, 0];
                        string native = expected[i, 1];
                        CompileResult bound = compiler.Compile("on " + script + " do\n forget\nend", "events.pssh");
                        ctx.True(bound.Success && bound.Blocks[0].Hooks.Count == 1 &&
                                 bound.Blocks[0].Hooks.Contains(native), "on " + script + " → " + native);
                        ctx.True(seen.Add(native), "原生钩子不重复 " + native);
                        ctx.False(compiler.Compile("before " + script + " do\n forget\nend", "events.pssh").Success,
                            "before " + script + " 必须失败");
                        ctx.False(compiler.Compile("after " + script + " do\n forget\nend", "events.pssh").Success,
                            "after " + script + " 必须失败");
                    }
                    ctx.Equal(10, seen.Count, "白名单原生钩子数");

                    foreach (string invalid in new[]
                    {
                        "OnShutterClosedLate", "nightly_services_late", "waking_up_early",
                        "going_sleep_late", "leaving_store_early", "customer_generate_late"
                    })
                    {
                        CompileResult bad = compiler.Compile("on " + invalid + " do\n forget\nend", "events.pssh");
                        ctx.False(bad.Success, "非白名单 " + invalid + " 必须失败");
                    }
                }),

                Case("C2-17", "废弃公开名给迁移提示，已删除事件不再支持", "on test do\n forget\nend", (ctx, result) =>
                {
                    var compiler = new Compiler();
                    var renamed = new Dictionary<string, string>
                    {
                        { "shutter_opened", "open_store" }, { "shutter_closed", "close_store" },
                        { "afterhour_arrive", "travel" }, { "afterhour_leave", "return" },
                        { "going_sleep", "sleep" }, { "waking_up", "sleep" },
                        { "returning_store", "return" }
                    };
                    foreach (var pair in renamed)
                    {
                        CompileResult old = compiler.Compile("after " + pair.Key + " do\n forget\nend", "legacy.pssh");
                        ctx.False(old.Success, pair.Key + " 必须失败");
                        ctx.True(HasCode(old, "compile.event_renamed"), pair.Key + " 给更名提示");
                        ctx.Contains(MessageOf(old, "compile.event_renamed"), pair.Value, "提示新名 " + pair.Value);
                    }
                    foreach (string removed in new[]
                    {
                        "game_loaded", "new_game_started", "leaving_store", "nightly_services",
                        "customer_generate", "inventor_place_item", "afterhour_event_started",
                        "afterhour_event_ended"
                    })
                    {
                        CompileResult old = compiler.Compile("after " + removed + " do\n forget\nend", "legacy.pssh");
                        ctx.False(old.Success, removed + " 必须失败");
                        ctx.True(HasCode(old, "compile.event_removed"), removed + " 标记为已移除");
                    }
                }),

                Case("C2-18", "废弃时机词报专用错误且后续块仍可编译",
                    "very_before sleep do\n forget\nend\nvery_after sleep do\n forget\nend\n" +
                    "init test do\n forget\nend\nafter sleep do\n forget\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "含废弃时机词时整体失败");
                    ctx.Equal(3, CountCode(result, "parse.timing_deprecated"), "三个废弃时机词各报一次");
                    ctx.Equal(4, result.Blocks.Count, "四个块均被解析");
                    for (int i = 0; i < 3; i++) ctx.False(result.Blocks[i].IsValid, "废弃词所在块无效");
                    ctx.True(result.Blocks[3].IsValid, "后续好块仍有效");
                    ctx.Equal(1, result.ValidBlocks().Count, "仅最后一个块可执行");
                }),

                Case("C2-19", "when 中解析为事件字段 event.location", "on test do\n forget\nend", (ctx, result) =>
                {
                    var compiler = new Compiler();
                    CompileResult field = compiler.Compile(
                        "after travel when event.location = \"dr_jackson\" do\n forget\nend", "fields.pssh");
                    ctx.True(field.Success, "旅行事件字段条件可编译");
                    var cmp = (CondCompare)field.Blocks[0].Trigger.When;
                    ctx.True(cmp.Path.IsEventField, "是事件字段");
                    ctx.Equal("location", cmp.Path.Name, "字段名称");
                    ctx.Equal(CompareOp.Equal, cmp.Op, "等号");
                    ctx.Equal("dr_jackson", cmp.Value.Text, "地点值");
                }),

                Case("C2-20", "事件别名来自共享配置，按文件层叠且可完整重载", "on test do\n forget\nend", (ctx, result) =>
                {
                    ctx.True(result.Success, "默认配置已加载，on test 可编译");
                    var warnings = new List<string>();
                    try
                    {
                        AliasConfig.Load(new[]
                        {
                            "root.counter=checkout\nevent.open_store=open_shop\nevent.test=smoke\n",
                            "event.open_store=open_market\nevent.close_store=open_shop\nevent.close_store=bad-alias\n"
                        }, warnings.Add);
                        var compiler = new Compiler();
                        CompileResult before = compiler.Compile("before open_shop do\n forget\nend", "aliases.pssh");
                        ctx.True(before.Success && before.Blocks[0].Hooks.Contains("OnShutterOpenedEarly"),
                            "基础文件别名可用");
                        ctx.True(RootNames.TryResolve("checkout", out string root) && root == "counter",
                            "同一配置里的 root 别名同时生效");
                        CompileResult after = compiler.Compile("after open_market do\n forget\nend", "aliases.pssh");
                        ctx.True(after.Success && after.Blocks[0].Hooks.Contains("OnShutterOpenedLate"),
                            "后续本地化文件可叠加别名");
                        CompileResult smoke = compiler.Compile("after smoke do\n forget\nend", "aliases.pssh");
                        ctx.True(smoke.Success && smoke.Blocks[0].Hooks.Count == 1 &&
                                 smoke.Blocks[0].Hooks.Contains("test"), "test 别名同样来自配置");
                        ctx.False(compiler.Compile("after 关店 do\n forget\nend", "aliases.pssh").Success,
                            "配置中不含当前内置中文时，中文名不生效（证明未硬编码）");
                        bool conflict = false;
                        foreach (string warning in warnings)
                            if (warning.Contains("Event alias conflict") && warning.Contains("open_shop")) conflict = true;
                        ctx.True(conflict, "同一别名指向不同事件时告警并跳过");
                    }
                    finally
                    {
                        AliasConfig.Load(new[]
                        {
                            System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "aliases.properties"))
                        }, warnings.Add);
                    }
                    ctx.True(new Compiler().Compile("after 关店 do\n forget\nend", "aliases.pssh").Success,
                        "重新加载随附配置后中文别名恢复");
                })
            };
        }

        private static string MessageOf(CompileResult result, string code)
        {
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                if (string.Equals(result.Diagnostics[i].Code, code, StringComparison.Ordinal))
                    return result.Diagnostics[i].Message;
            }
            return string.Empty;
        }

        private static int CountCode(CompileResult result, string code)
        {
            int count = 0;
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                if (string.Equals(result.Diagnostics[i].Code, code, StringComparison.Ordinal)) count++;
            }
            return count;
        }

        private static bool HasCode(CompileResult result, string code)
        {
            return CountCode(result, code) > 0;
        }

        private static TestCase Case(string id, string description, string source, Action<Ctx, CompileResult> body)
        {
            return new TestCase
            {
                Id = id,
                Description = description,
                Input = source,
                Body = ctx =>
                {
                    CompileResult result = new Compiler().Compile(source, "lang2.pssh");
                    body(ctx, result);
                }
            };
        }
    }
}
