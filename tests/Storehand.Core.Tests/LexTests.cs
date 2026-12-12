using System;
using System.Collections.Generic;
using System.Text;

using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Tests
{
    /// <summary>P01–P03, P13: lexer level cases (spec section 5).</summary>
    internal static class LexTests
    {
        public static List<TestCase> Cases()
        {
            var cases = new List<TestCase>();

            // ---------------------------------------------------------------- P01 词法

            const string commentSource =
                "-- 顶部注释\n" +
                "before waking_up do -- 行尾注释\n" +
                "    take 5 \"a -- b\" from front\n" +
                "end\n";

            cases.Add(new TestCase
            {
                Id = "P01a",
                Description = "词法：-- 注释被跳过，字符串里的 -- 不是注释",
                Input = commentSource,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(commentSource, H.FilePath);
                    ctx.Equal(0, lex.Diagnostics.Count, "词法诊断数");
                    ctx.Equal(2, lex.Tokens[0].Line, "第一个 token 的行号");
                    ctx.Equal(1, lex.Tokens[0].Column, "第一个 token 的列号");

                    foreach (Token token in lex.Tokens)
                    {
                        ctx.NotContains(token.Text, "顶部注释", "注释内容不应进入 token 流");
                        ctx.NotContains(token.Text, "行尾注释", "注释内容不应进入 token 流");
                    }

                    ScriptFile file = H.Parse(commentSource);
                    ctx.Equal(0, file.Diagnostics.Count, "解析诊断数：" + H.Errors(file));
                    Block block = H.OnlyBlock(file);
                    ctx.Equal(2, block.Line, "块行号");
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal(5, take.Count.HasValue ? take.Count.Value : -1, "数量");
                    ctx.Equal(NameKind.Quoted, take.What.Items[0].Kind, "选择器核心类型");
                    ctx.Equal("a -- b", take.What.Items[0].Text, "字符串内容保留 --");
                }
            });

            const string escapeSource = "\"a\\\"b\\\\c\\nd\" 'x\\'y'";

            cases.Add(new TestCase
            {
                Id = "P01b",
                Description = "词法：单双引号等价、转义解码",
                Input = escapeSource,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(escapeSource, H.FilePath);
                    ctx.Equal(0, lex.Diagnostics.Count, "词法诊断数");
                    ctx.Equal(3, lex.Tokens.Count, "token 数（两个字符串 + EOF）");
                    ctx.Equal(TokenKind.String, lex.Tokens[0].Kind, "第一个 token 类型");
                    ctx.Equal("a\"b\\c\nd", lex.Tokens[0].Text, "双引号字符串解码");
                    ctx.Equal(TokenKind.String, lex.Tokens[1].Kind, "第二个 token 类型");
                    ctx.Equal("x'y", lex.Tokens[1].Text, "单引号字符串解码");
                }
            });

            const string brokenString = "take \"oops from front";

            cases.Add(new TestCase
            {
                Id = "P01c",
                Description = "词法：字符串缺少结束引号报错并带行列",
                Input = brokenString,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(brokenString, H.FilePath);
                    ctx.Equal(1, lex.Diagnostics.Count, "词法诊断数");
                    ctx.Contains(lex.Diagnostics[0].Message, "结束引号", "诊断内容");
                    ctx.Equal(1, lex.Diagnostics[0].Line, "诊断行号");
                    ctx.Equal(6, lex.Diagnostics[0].Column, "诊断列号");
                }
            });

            // ---------------------------------------------------------------- P02 中文

            const string chineseSource = "before 关店 do take 违禁品 from 前台 end";

            cases.Add(new TestCase
            {
                Id = "P02",
                Description = "词法/语法：中文标识符与中文名裸写",
                Input = chineseSource,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(chineseSource, H.FilePath);
                    ctx.Equal(0, lex.Diagnostics.Count, "词法诊断数");

                    var names = new StringBuilder();
                    foreach (Token token in lex.Tokens)
                    {
                        if (token.Kind == TokenKind.Identifier) names.Append(token.Text).Append(',');
                    }
                    ctx.Contains(names.ToString(), "关店", "中文事件名是 NAME token");
                    ctx.Contains(names.ToString(), "违禁品", "中文物品名是 NAME token");
                    ctx.Contains(names.ToString(), "前台", "中文地址名是 NAME token");

                    ScriptFile file = H.Parse(chineseSource);
                    ctx.Equal(0, file.Diagnostics.Count, "解析诊断数：" + H.Errors(file));
                    Block block = H.OnlyBlock(file);
                    ctx.Equal("关店", block.Trigger.Events[0].Name, "事件名");
                    TakeStatement take = H.Statement<TakeStatement>(file, 0);
                    ctx.Equal("违禁品", take.What.Items[0].Text, "物品名");
                    ctx.Equal("前台", take.From[0].Name.Text, "地址名");
                }
            });

            // ---------------------------------------------------------------- P03 紧贴切割

            const string tightSource = "fridge#FRIDGE_TAG *.食物";

            cases.Add(new TestCase
            {
                Id = "P03",
                Description = "词法：#/@/. 直接切断标识符（不需要空格）",
                Input = tightSource,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(tightSource, H.FilePath);
                    ctx.Equal(0, lex.Diagnostics.Count, "词法诊断数");
                    ctx.Equal(7, lex.Tokens.Count, "token 数");

                    TokenKind[] expectedKinds =
                    {
                        TokenKind.Identifier, TokenKind.Hash, TokenKind.Identifier,
                        TokenKind.Star, TokenKind.Dot, TokenKind.Identifier,
                        TokenKind.EndOfFile
                    };
                    string[] expectedTexts = { "fridge", "#", "FRIDGE_TAG", "*", ".", "食物", "" };
                    for (int i = 0; i < expectedKinds.Length; i++)
                    {
                        ctx.Equal(expectedKinds[i], lex.Tokens[i].Kind, "第 " + i + " 个 token 类型");
                        ctx.Equal(expectedTexts[i], lex.Tokens[i].Text, "第 " + i + " 个 token 文本");
                    }

                    ctx.Equal(0, lex.Tokens[1].Start - lex.Tokens[0].End, "# 紧贴 fridge");
                    ctx.Equal(0, lex.Tokens[4].Start - lex.Tokens[3].End, ". 紧贴 *");
                }
            });

            const string spacedModifier = "before waking_up do\n    take from fridge #FRIDGE_TAG\nend";

            cases.Add(new TestCase
            {
                Id = "P03b",
                Description = "语法：修饰词与核心词之间有空格时报错",
                Input = spacedModifier,
                Body = ctx =>
                {
                    ScriptFile file = H.Parse(spacedModifier);
                    ctx.Equal(1, file.Diagnostics.Count, "诊断数：" + H.Errors(file));
                    ctx.Contains(file.Diagnostics[0].Message, "紧贴", "诊断内容");
                    ctx.Equal(0, file.Blocks.Count, "坏块不应产出");
                }
            });

            // ---------------------------------------------------------------- P13 字面量

            const string literalSource = "10 1.2 1.2L 120ml 5ul 10% 99.9% true false FRIDGE_TAG";

            cases.Add(new TestCase
            {
                Id = "P13",
                Description = "词法：整数/小数/容量/百分比/布尔/裸标识符归类",
                Input = literalSource,
                Body = ctx =>
                {
                    LexResult lex = Lexer.Tokenize(literalSource, H.FilePath);
                    ctx.Equal(0, lex.Diagnostics.Count, "词法诊断数");
                    ctx.Equal(11, lex.Tokens.Count, "token 数（10 个字面量 + EOF）");

                    ctx.Equal(TokenKind.Integer, lex.Tokens[0].Kind, "10 类型");
                    ctx.Equal(10L, lex.Tokens[0].IntegerValue, "10 数值");

                    ctx.Equal(TokenKind.Decimal, lex.Tokens[1].Kind, "1.2 类型");
                    ctx.Near(1.2, lex.Tokens[1].NumericValue, 1e-9, "1.2 数值");

                    ctx.Equal(TokenKind.Volume, lex.Tokens[2].Kind, "1.2L 类型");
                    ctx.Equal(VolumeUnit.Liter, lex.Tokens[2].Unit, "1.2L 单位");
                    ctx.Near(1.2, lex.Tokens[2].NumericValue, 1e-9, "1.2L 数值");

                    ctx.Equal(TokenKind.Volume, lex.Tokens[3].Kind, "120ml 类型");
                    ctx.Equal(VolumeUnit.Milliliter, lex.Tokens[3].Unit, "120ml 单位");
                    ctx.Near(120, lex.Tokens[3].NumericValue, 1e-9, "120ml 数值");

                    ctx.Equal(TokenKind.Volume, lex.Tokens[4].Kind, "5ul 类型");
                    ctx.Equal(VolumeUnit.Microliter, lex.Tokens[4].Unit, "5ul 单位");

                    ctx.Equal(TokenKind.Percent, lex.Tokens[5].Kind, "10% 类型");
                    ctx.Near(10, lex.Tokens[5].NumericValue, 1e-9, "10% 数值");

                    ctx.Equal(TokenKind.Percent, lex.Tokens[6].Kind, "99.9% 类型");
                    ctx.Near(99.9, lex.Tokens[6].NumericValue, 1e-9, "99.9% 数值");

                    ctx.Equal(TokenKind.Identifier, lex.Tokens[7].Kind, "true 是标识符 token");
                    ctx.True(lex.Tokens[7].IsKeyword("TRUE"), "关键字比较大小写不敏感（TRUE）");

                    ctx.Equal(TokenKind.Identifier, lex.Tokens[8].Kind, "false 是标识符 token");
                    ctx.True(lex.Tokens[8].IsKeyword("False"), "关键字比较大小写不敏感（False）");

                    ctx.Equal(TokenKind.Identifier, lex.Tokens[9].Kind, "末尾标识符");
                    ctx.Equal("FRIDGE_TAG", lex.Tokens[9].Text, "末尾标识符文本");
                }
            });

            return cases;
        }
    }
}
