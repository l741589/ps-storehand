using System;
using System.Collections.Generic;
using System.Text;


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
            cases.AddRange(AliasTests.Cases());
            Storehand.Core.Lang.AliasConfig.Load(new[] {
                System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "aliases.properties"))
            }, message => throw new Exception(message));
            cases.AddRange(CompilerTests.Cases());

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
