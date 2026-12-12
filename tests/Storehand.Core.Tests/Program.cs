using System;
using System.Collections.Generic;
using System.Text;

using Storehand.Core.Lang;

namespace Storehand.Core.Tests
{
    /// <summary>Raised by the tiny assertion helper; the runner reports input/expected/actual.</summary>
    internal sealed class AssertFailed : Exception
    {
        public AssertFailed(string message)
            : base(message)
        {
        }
    }

    internal sealed class TestCase
    {
        public string Id;
        public string Description;
        public string Input;
        public Action<Ctx> Body;
    }

    /// <summary>Minimal assertion helper: no NuGet, one exception type, readable messages.</summary>
    internal sealed class Ctx
    {
        public void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new AssertFailed(what + "：期望 " + Fmt(expected) + "，实际 " + Fmt(actual));
            }
        }

        public void Near(double expected, double actual, double tolerance, string what)
        {
            if (Math.Abs(expected - actual) > tolerance)
            {
                throw new AssertFailed(what + "：期望约 " + expected + "，实际 " + actual);
            }
        }

        public void True(bool value, string what)
        {
            if (!value) throw new AssertFailed(what + "：期望 true，实际 false");
        }

        public void False(bool value, string what)
        {
            if (value) throw new AssertFailed(what + "：期望 false，实际 true");
        }

        public void Null(object value, string what)
        {
            if (value != null) throw new AssertFailed(what + "：期望 <null>，实际 " + Fmt(value));
        }

        public void NotNull(object value, string what)
        {
            if (value == null) throw new AssertFailed(what + "：期望非 null，实际 <null>");
        }

        public void Contains(string haystack, string needle, string what)
        {
            string text = haystack ?? string.Empty;
            if (text.IndexOf(needle, StringComparison.Ordinal) < 0)
            {
                throw new AssertFailed(what + "：期望包含 " + Fmt(needle) + "，实际 " + Fmt(text));
            }
        }

        public void NotContains(string haystack, string needle, string what)
        {
            string text = haystack ?? string.Empty;
            if (text.IndexOf(needle, StringComparison.Ordinal) >= 0)
            {
                throw new AssertFailed(what + "：期望不包含 " + Fmt(needle) + "，实际 " + Fmt(text));
            }
        }

        public void SameSet(string[] expected, IEnumerable<string> actual, string what)
        {
            var actualList = new List<string>();
            if (actual != null)
            {
                foreach (string item in actual) actualList.Add(item);
            }
            if (expected.Length != actualList.Count)
            {
                throw new AssertFailed(what + "：期望 " + expected.Length + " 项 " + Fmt(expected) +
                                       "，实际 " + actualList.Count + " 项 " + Fmt(actualList.ToArray()));
            }
            for (int i = 0; i < expected.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < actualList.Count; j++)
                {
                    if (string.Equals(expected[i], actualList[j], StringComparison.Ordinal)) found = true;
                }
                if (!found)
                {
                    throw new AssertFailed(what + "：缺少 " + Fmt(expected[i]) + "，实际 " + Fmt(actualList.ToArray()));
                }
            }
        }

        internal static string Fmt(object value)
        {
            if (value == null) return "<null>";
            string text = value as string;
            if (text != null) return "\"" + text + "\"";
            var array = value as Array;
            if (array != null)
            {
                var parts = new string[array.Length];
                for (int i = 0; i < array.Length; i++) parts[i] = Fmt(array.GetValue(i));
                return "[" + string.Join(", ", parts) + "]";
            }
            return value.ToString();
        }
    }

    internal static class Check
    {
        public static T Type<T>(object value, string what) where T : class
        {
            T typed = value as T;
            if (typed == null)
            {
                throw new AssertFailed(what + "：期望类型 " + typeof(T).Name + "，实际 " +
                                       (value == null ? "<null>" : value.GetType().Name));
            }
            return typed;
        }
    }

    /// <summary>Shared helpers for building and asserting scripts.</summary>
    internal static class H
    {
        public const string FilePath = "test.pssh";

        public static ScriptFile Parse(string source)
        {
            return Parser.Parse(source, FilePath);
        }

        public static CompileResult Compile(string source)
        {
            return new Compiler().Compile(source, FilePath);
        }

        public static string Errors(ScriptFile file)
        {
            var parts = new List<string>();
            for (int i = 0; i < file.Diagnostics.Count; i++)
            {
                if (file.Diagnostics[i].Severity == DiagnosticSeverity.Error)
                {
                    parts.Add(file.Diagnostics[i].ToString());
                }
            }
            return string.Join(" | ", parts.ToArray());
        }

        public static string Errors(CompileResult result)
        {
            var parts = new List<string>();
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                if (result.Diagnostics[i].Severity == DiagnosticSeverity.Error)
                {
                    parts.Add(result.Diagnostics[i].ToString());
                }
            }
            return string.Join(" | ", parts.ToArray());
        }

        public static ScriptFile ParseOk(string source)
        {
            ScriptFile file = Parse(source);
            if (file.Diagnostics.Count != 0)
            {
                throw new AssertFailed("期望 0 条诊断，实际：" + Errors(file));
            }
            return file;
        }

        public static CompileResult CompileOk(string source)
        {
            CompileResult result = Compile(source);
            if (!result.Success)
            {
                throw new AssertFailed("期望编译成功，实际：" + Errors(result));
            }
            return result;
        }

        public static Block OnlyBlock(ScriptFile file)
        {
            if (file.Blocks.Count != 1)
            {
                throw new AssertFailed("期望 1 个块，实际 " + file.Blocks.Count +
                                       "；诊断：" + Errors(file));
            }
            return file.Blocks[0];
        }

        public static T Statement<T>(ScriptFile file, int index) where T : Statement
        {
            Block block = OnlyBlock(file);
            if (index < 0 || index >= block.Statements.Count)
            {
                throw new AssertFailed("语句数不足：期望至少 " + (index + 1) + " 条，实际 " +
                                       block.Statements.Count);
            }
            Statement statement = block.Statements[index];
            T typed = statement as T;
            if (typed == null)
            {
                throw new AssertFailed("第 " + index + " 条语句：期望类型 " + typeof(T).Name +
                                       "，实际 " + statement.GetType().Name);
            }
            return typed;
        }

        public static string InBlock(string body)
        {
            return "before waking_up do\n" + body + "\nend";
        }

        public static string InBlock(string trigger, string body)
        {
            return trigger + " do\n" + body + "\nend";
        }

        public static CondCompare Comparison(Cond cond, string fieldName)
        {
            foreach (CondCompare comparison in ConditionShape.Comparisons(cond))
            {
                if (string.Equals(comparison.Path.Name, fieldName, StringComparison.Ordinal))
                {
                    return comparison;
                }
            }
            throw new AssertFailed("条件里找不到字段 " + fieldName + " 的比较");
        }
    }

    internal static class ConditionShape
    {
        public static List<CondCompare> Comparisons(Cond cond)
        {
            var result = new List<CondCompare>();
            Walk(cond, result);
            return result;
        }

        private static void Walk(Cond cond, List<CondCompare> result)
        {
            if (cond == null) return;
            var and = cond as CondAnd;
            if (and != null)
            {
                Walk(and.Left, result);
                Walk(and.Right, result);
                return;
            }
            var or = cond as CondOr;
            if (or != null)
            {
                Walk(or.Left, result);
                Walk(or.Right, result);
                return;
            }
            var not = cond as CondNot;
            if (not != null)
            {
                Walk(not.Inner, result);
                return;
            }
            var comparison = cond as CondCompare;
            if (comparison != null) result.Add(comparison);
        }
    }

    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (Exception)
            {
                // Console code page not settable in some hosts; the exit code still decides.
            }

            var cases = new List<TestCase>();
            cases.AddRange(LexTests.Cases());
            cases.AddRange(ParserTests.Cases());
            cases.AddRange(CompilerTests.Cases());
            cases.AddRange(ExecutorTests.Cases());

            int passed = 0;
            var failed = new List<string>();

            foreach (TestCase test in cases)
            {
                try
                {
                    test.Body(new Ctx());
                    passed++;
                    Console.WriteLine("PASS  " + test.Id + "  " + test.Description);
                }
                catch (AssertFailed failure)
                {
                    failed.Add(test.Id);
                    Console.WriteLine("FAIL  " + test.Id + "  " + test.Description);
                    Console.WriteLine("      输入: " + Escape(test.Input));
                    Console.WriteLine("      断言: " + failure.Message);
                }
                catch (Exception error)
                {
                    failed.Add(test.Id);
                    Console.WriteLine("ERROR " + test.Id + "  " + test.Description);
                    Console.WriteLine("      输入: " + Escape(test.Input));
                    Console.WriteLine("      异常: " + error.GetType().Name + ": " + error.Message);
                    Console.WriteLine(error.StackTrace);
                }
            }

            Console.WriteLine();
            Console.WriteLine("用例总数: " + cases.Count + "，通过: " + passed + "，失败: " + failed.Count);
            if (failed.Count > 0)
            {
                Console.WriteLine("失败用例: " + string.Join(", ", failed.ToArray()));
                return 1;
            }
            return 0;
        }

        private static string Escape(string input)
        {
            if (input == null) return "<null>";
            return input.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        }
    }
}
