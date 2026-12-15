using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Lang;

namespace Storehand.Core.Tests
{
    /// <summary>Load-time validation tests for SCRIPT_SPEC v0.39 (v0.39).</summary>
    internal static class CompilerTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            return new[]
            {
                Case("R01", "机器栏与隐藏槽位",
                    "on test do\n take from 磁带机 仓库\n put to vending_machine inventory\n take from doc_slot\nend",
                    (ctx, result) => ctx.True(result.Success, "支持空格栏和槽位")),
                Case("R02", "槽位无栏且诊断隐藏内部名",
                    "on test do\n take from backpack_slot 0\nend", (ctx, result) =>
                {
                    ctx.True(HasCode(result, "compile.root_pane"), "拒绝槽位栏");
                    ctx.True(RootNames.TryResolve("柜台", out string name) && name == "counter", "柜台");
                    ctx.True(RootNames.TryResolve("垃圾桶", out name) && name == "trashbin", "垃圾桶");
                    ctx.False(RootNames.TryResolve("trashcan", out name), "废弃根");
                    ctx.False(RootNames.Redact("backpack_slot").Contains("_slot"), "隐藏");
                }),
                Case("C2-01", "test 事件任意时机都只绑定一个 test 钩子",
                    "before test do\n take from back\nend\nafter test do\n take from back\nend\non test do\n take from back\nend",
                    (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(3, result.Blocks.Count, "块数");
                    for (int i = 0; i < result.Blocks.Count; i++)
                    {
                        Block block = result.Blocks[i];
                        ctx.Equal(1, block.Hooks.Count, "钩子数");
                        ctx.Equal("test", block.Hooks.Hooks[0], "钩子名");
                    }
                }),

                Case("C2-02", "未知事件报错并列出候选",
                    "on no_such_event do\n take from back\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.unknown_event"), "提示未知事件");
                }),

                Case("C2-03", "事件没有该时机时列出可用时机",
                    "before new_game_started do\n take from back\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.timing_unsupported"), "提示时机不支持");
                }),

                Case("C2-04", "钩子全名只能配 on",
                    "on shutter_closed_late do\n take from front\nend\nbefore shutter_closed_late do\n take from front\nend",
                    (ctx, result) =>
                {
                    ctx.False(result.Success, "整体有错误");
                    ctx.True(result.Blocks[0].IsValid, "第一个块有效");
                    ctx.False(result.Blocks[1].IsValid, "第二个块无效");
                    ctx.Equal("OnShutterClosedLate", result.Blocks[0].Hooks.Hooks[0], "全名钩子");
                }),

                Case("C2-05", "根容器不能写栏",
                    "on test do\n take from front 0\nend", (ctx, result) =>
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
                    "on test do\n take from faucet\nend\non test do\n pour drain into 瓶 from back\nend\non test do\n pour faucet into drain\nend",
                    (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.faucet_special"), "faucet 位置");
                    ctx.True(HasCode(result, "compile.drain_target_only"), "drain 位置");
                    ctx.True(HasCode(result, "compile.faucet_drain_forbidden"), "禁止组合");
                }),

                Case("C2-09", "cell auto/keep 只能写在目标地址",
                    "on test do\n take from back cell auto\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "有错误");
                    ctx.True(HasCode(result, "compile.cell_source_only"), "提示来源 cell");
                }),

                Case("C2-10", "中文根名规范化成内部名",
                    "on test do\n take from 后台 to 展示柜\nend", (ctx, result) =>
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
                    "after shutter_closed when day >= 10 do\n take 5 max by value contraband from front where value >= 200 to hidden cell 2 3\nend\non waking_up do\n within back do\n take 5 per from #BACKPACK_TAG with free >= 4\n put to showcase\n end\nend",
                    (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(2, result.ValidBlocks().Count, "两个有效块");
                }),

                Case("C2-13", "坏块损坏自身但不影响好块",
                    "after shutter_closed do\n take 1 from inv\nend\nafter shutter_closed do\n totally bogus tokens\nend", (ctx, result) =>
                {
                    ctx.False(result.Success, "整体有错误");
                    ctx.Equal(1, result.ValidBlocks().Count, "有效块数");
                }),

                Case("C2-14", "test 事件的物品选择器可保留中文名",
                    "-- lang: zh\n\non test do\n    take 食物 from showcase to 柜台\nend\n", (ctx, result) =>
                {
                    ctx.True(result.Success, "无错误");
                    ctx.Equal(1, result.ValidBlocks().Count, "一个有效块");
                    var take = (Take)result.ValidBlocks()[0].Statements[0];
                    ctx.True(take.Source.What != null && take.Source.What.Items.Length == 1, "解析出选择器");
                    ctx.Equal("食物", take.Source.What.Items[0].Text, "选择器文本");
                }),

                Case("C2-15", "附录 A 全部事件的时机与精确钩子", "on test do\n forget\nend", (ctx, result) =>
                {
                    ctx.True(result.Success, "测试块可编译");
                    var compiler = new Compiler();
                    var names = new HashSet<string>();
                    string[] words = { "init", "very_before", "before", "on", "after", "very_after" };
                    string[] suffixes = { "init", "very_early", "early", "normal", "late", "very_late" };
                    CompileResult Bind(string trigger) => compiler.Compile(trigger + " do\n forget\nend", "events.pssh");
                    ctx.Equal(16, compiler.Events.Definitions.Count, "15 组游戏事件和 test");
                    foreach (var def in compiler.Events.Definitions)
                    {
                        var all = new HashSet<string>();
                        for (int slot = 0; slot < words.Length; slot++)
                        {
                            string hook = def.HookAt((HookSlot)slot);
                            if (string.IsNullOrEmpty(hook)) continue;
                            all.Add(hook);
                            if (def.BaseName == "test") continue;
                            ctx.True(names.Add(hook), hook);
                            string alias = def.BaseName + "_" + suffixes[slot];
                            bool single = slot == (int)HookSlot.Normal && !hook.EndsWith("Normal", StringComparison.Ordinal);
                            foreach (string exact in single ? new[] { hook } : new[] { hook, alias })
                            {
                                var bound = Bind("on " + exact);
                                ctx.True(bound.Success && bound.Blocks[0].Hooks.Count == 1 &&
                                         bound.Blocks[0].Hooks.Contains(hook), exact);
                                ctx.False(Bind("before " + exact).Success, exact);
                            }
                        }
                        for (int slot = 0; slot < words.Length; slot++)
                        {
                            string trigger = words[slot] + " " + def.BaseName;
                            var bound = Bind(trigger);
                            string target = def.HookAt((HookSlot)slot);
                            if (words[slot] == "on" || def.BaseName == "test")
                            {
                                ctx.True(bound.Success && bound.Blocks[0].Hooks.Count == all.Count &&
                                         all.SetEquals(bound.Blocks[0].Hooks.Hooks), trigger);
                            }
                            else if (string.IsNullOrEmpty(target))
                                ctx.True(HasCode(bound, "compile.timing_unsupported"), trigger);
                            else
                                ctx.True(bound.Success && bound.Blocks[0].Hooks.Count == 1 &&
                                         bound.Blocks[0].Hooks.Contains(target), trigger);
                        }
                    }
                    ctx.Equal(32, names.Count, "原生钩子数");
                })
            };
        }

        private static bool HasCode(CompileResult result, string code)
        {
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                if (string.Equals(result.Diagnostics[i].Code, code, StringComparison.Ordinal)) return true;
            }
            return false;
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
