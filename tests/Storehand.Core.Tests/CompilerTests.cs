using System;
using System.Collections.Generic;

using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Tests
{
    /// <summary>C01–C02 (required), plus C03/C06/C07 style checks that the compiler can do.</summary>
    internal static class CompilerTests
    {
        public static List<TestCase> Cases()
        {
            var cases = new List<TestCase>();

            // ---------------------------------------------------------------- C01 时机展开

            cases.Add(new TestCase
            {
                Id = "C01a",
                Description = "before/after/very_* 展开成单个具体钩子",
                Input = "before waking_up do forget end …",
                Body = ctx =>
                {
                    ExpectHooks(ctx, "before waking_up do forget end", new[] { "OnWakingUpEarly" });
                    ExpectHooks(ctx, "after waking_up do forget end", new[] { "OnWakingUpLate" });
                    ExpectHooks(ctx, "very_before customer_generate do forget end",
                        new[] { "OnGenerateCustomerVeryEarly" });
                    ExpectHooks(ctx, "very_after customer_generate do forget end",
                        new[] { "OnGenerateCustomerVeryLate" });
                }
            });

            cases.Add(new TestCase
            {
                Id = "C01b",
                Description = "on 绑定该事件的全部时机（不同事件档数不同）",
                Input = "on customer_generate do forget end …",
                Body = ctx =>
                {
                    ExpectHooks(ctx, "on customer_generate do forget end", new[]
                    {
                        "OnGenerateCustomerVeryEarly", "OnGenerateCustomerEarly",
                        "OnGenerateCustomerNormal", "OnGenerateCustomerLate",
                        "OnGenerateCustomerVeryLate"
                    });
                    ExpectHooks(ctx, "on shutter_closed do forget end", new[]
                    {
                        "OnShutterClosedEarly", "OnShutterClosedLate"
                    });
                    ExpectHooks(ctx, "on game_loaded do forget end", new[]
                    {
                        "OnGameLoadedInit", "OnGameLoadedEarly",
                        "OnGameLoadedNormal", "OnGameLoadedLate"
                    });
                    ExpectHooks(ctx, "on new_game_started do forget end",
                        new[] { "OnNewGameStarted" });
                    ExpectHooks(ctx, "on afterhour_event_started do forget end",
                        new[] { "OnAfterhourEventStarted" });
                }
            });

            cases.Add(new TestCase
            {
                Id = "C01c",
                Description = "init 只绑 game_loaded 的 Init 档",
                Input = "init game_loaded do forget end",
                Body = ctx =>
                {
                    ExpectHooks(ctx, "init game_loaded do forget end", new[] { "OnGameLoadedInit" });
                    ExpectHooks(ctx, "before game_loaded do forget end", new[] { "OnGameLoadedEarly" });
                    ExpectHooks(ctx, "after game_loaded do forget end", new[] { "OnGameLoadedLate" });
                }
            });

            cases.Add(new TestCase
            {
                Id = "C01d",
                Description = "on + 钩子全名精确绑定单个钩子",
                Input = "on shutter_closed_late do forget end",
                Body = ctx =>
                {
                    ExpectHooks(ctx, "on shutter_closed_late do forget end",
                        new[] { "OnShutterClosedLate" });
                    ExpectHooks(ctx, "on game_loaded_init do forget end",
                        new[] { "OnGameLoadedInit" });
                    ExpectHooks(ctx, "on inventor_place_item_late do forget end",
                        new[] { "OnPlaceInventorInventoryItemLate" });
                }
            });

            cases.Add(new TestCase
            {
                Id = "C01e",
                Description = "中文事件名按附录 F 解析成基名",
                Input = "before 关店 do forget end",
                Body = ctx =>
                {
                    ExpectHooks(ctx, "before 关店 do forget end", new[] { "OnShutterClosedEarly" });
                    ExpectHooks(ctx, "after 起床 do forget end", new[] { "OnWakingUpLate" });
                }
            });

            // ---------------------------------------------------------------- C02 时机不合法

            cases.Add(new TestCase
            {
                Id = "C02a",
                Description = "事件没有该时机：init shutter_closed 报错并列出可用档",
                Input = "init shutter_closed do forget end",
                Body = ctx =>
                {
                    CompileResult result = H.Compile("init shutter_closed do forget end");
                    ctx.False(result.Success, "应编译失败");
                    ctx.Equal(1, result.Diagnostics.Count, "诊断数：" + H.Errors(result));
                    string text = result.Diagnostics[0].Message;
                    ctx.Contains(text, "没有", "诊断内容");
                    ctx.Contains(text, "'init'", "诊断内容");
                    ctx.Contains(text, "可用时机", "诊断内容");
                    ctx.Contains(text, "before", "候选档");
                    ctx.Contains(text, "after", "候选档");
                    ctx.False(result.File.Blocks[0].IsValid, "块应被标记为无效");
                }
            });

            cases.Add(new TestCase
            {
                Id = "C02b",
                Description = "game_loaded 没有 very_after；new_game_started 只有 on",
                Input = "very_after game_loaded do forget end",
                Body = ctx =>
                {
                    CompileResult result = H.Compile("very_after game_loaded do forget end");
                    ctx.False(result.Success, "应编译失败");
                    ctx.Contains(result.Diagnostics[0].Message, "可用时机", "诊断内容");
                    ctx.Contains(result.Diagnostics[0].Message, "init", "候选档");

                    CompileResult onlyOn = H.Compile("before new_game_started do forget end");
                    ctx.False(onlyOn.Success, "应编译失败");
                    ctx.Contains(onlyOn.Diagnostics[0].Message, "可用时机", "诊断内容");
                }
            });

            cases.Add(new TestCase
            {
                Id = "C02c",
                Description = "未知事件报错并列出候选",
                Input = "on shutter_close do forget end",
                Body = ctx =>
                {
                    CompileResult result = H.Compile("on shutter_close do forget end");
                    ctx.False(result.Success, "应编译失败");
                    ctx.Contains(result.Diagnostics[0].Message, "未知事件", "诊断内容");
                    ctx.Contains(result.Diagnostics[0].Message, "shutter_closed", "候选列表");
                    ctx.Contains(result.Diagnostics[0].Message, "customer_generate", "候选列表");
                    ctx.Contains(result.Diagnostics[0].Message, "shutter_closed_late", "全名提示");
                }
            });

            // ---------------------------------------------------------------- C03 根写栏

            cases.Add(new TestCase
            {
                Id = "C03",
                Description = "根容器写栏后缀报错（含中文根名）",
                Input = "before waking_up do take from front chill end",
                Body = ctx =>
                {
                    CompileResult result = H.Compile("before waking_up do take from front chill end");
                    ctx.False(result.Success, "应编译失败");
                    ctx.Contains(result.Diagnostics[0].Message, "没有栏", "诊断内容");
                    ctx.Contains(result.Diagnostics[0].Message, "chill", "诊断内容");
                    ctx.False(result.File.Blocks[0].IsValid, "块应被标记为无效");

                    CompileResult chinese = H.Compile("before waking_up do take from 前台 chill end");
                    ctx.False(chinese.Success, "中文根名也应报错");
                    ctx.Contains(chinese.Diagnostics[0].Message, "没有栏", "中文根诊断内容");

                    CompileResult container = H.CompileOk("before waking_up do take from fridge chill end");
                    ctx.True(container.File.Blocks[0].IsValid, "非根容器写栏应合法");
                }
            });

            // ---------------------------------------------------------------- C06 反引号分类

            cases.Add(new TestCase
            {
                Id = "C06",
                Description = "反引号纯数字 = uid，非数字 = 内部 id（解析期分类）",
                Input = "before waking_up do take `2865`, `kids_backpack` from front end",
                Body = ctx =>
                {
                    CompileResult result = H.CompileOk(
                        "before waking_up do take `2865`, `kids_backpack` from front end");
                    TakeStatement take = (TakeStatement)result.File.Blocks[0].Statements[0];
                    ctx.True(take.What.Items[0].IsUid, "纯数字按 uid");
                    ctx.Equal(NameKind.Backtick, take.What.Items[0].Kind, "uid 仍走内部身份档");
                    ctx.False(take.What.Items[1].IsUid, "非数字按内部 id");
                }
            });

            // ---------------------------------------------------------------- C07 pour 非法组合

            cases.Add(new TestCase
            {
                Id = "C07",
                Description = "pour 非法组合与缺少 to",
                Input = "before waking_up do pour from faucet to drain end",
                Body = ctx =>
                {
                    CompileResult cross = H.Compile("before waking_up do pour from faucet to drain end");
                    ctx.False(cross.Success, "from faucet to drain 应报错");
                    ctx.Contains(cross.Diagnostics[0].Message, "禁止", "诊断内容");
                    ctx.Contains(cross.Diagnostics[0].Message, "drain", "诊断内容");

                    CompileResult toFaucet = H.Compile("before waking_up do pour from #BOTTLE_TAG to faucet end");
                    ctx.False(toFaucet.Success, "to faucet 应报错");
                    ctx.Contains(toFaucet.Diagnostics[0].Message, "目标不能是 faucet", "诊断内容");

                    CompileResult fromDrain = H.Compile("before waking_up do pour from drain to #BOTTLE_TAG end");
                    ctx.False(fromDrain.Success, "from drain 应报错");
                    ctx.Contains(fromDrain.Diagnostics[0].Message, "源不能是 drain", "诊断内容");

                    CompileResult same = H.Compile("before waking_up do pour from front to front end");
                    ctx.False(same.Success, "源与目标相同应报错");
                    ctx.Contains(same.Diagnostics[0].Message, "同一个容器", "诊断内容");

                    CompileResult missing = H.Compile("before waking_up do pour from front end");
                    ctx.False(missing.Success, "缺少 to 应报错");
                    ctx.Contains(missing.Diagnostics[0].Message, "缺少 'to'", "诊断内容");

                    CompileResult legal = H.CompileOk("before waking_up do pour from faucet to #BOTTLE_TAG end");
                    ctx.True(legal.File.Blocks[0].IsValid, "faucet 作为源合法");
                }
            });

            return cases;
        }

        private static void ExpectHooks(Ctx ctx, string source, string[] expected)
        {
            CompileResult result = H.CompileOk(source);
            ctx.Equal(1, result.File.Blocks.Count, "块数（" + source + "）");
            ctx.SameSet(expected, result.File.Blocks[0].Hooks.Hooks, "钩子集合（" + source + "）");
        }
    }
}
