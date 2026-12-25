using System;
using System.Collections.Generic;
using System.Text;
using Storehand.Core.Fields;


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
            cases.Add(new TestCase
            {
                Id = "LookupMap", Description = "绑定时不缓存条目，缺键与零值分开", Input = "map.key",
                Body = t =>
                {
                    var entries = new Dictionary<string, int[]>();
                    var map = new LookupMapProvider<Dictionary<string, int[]>, int[]>(
                        "test_map", "test/keys", "test_entry",
                        (source, key) => source.TryGetValue(key, out var entry) ? entry : null, source => source.Keys);
                    var target = FieldValue.Reference(map.Kind, entries);
                    var read = map.Get("key");
                    t.Equal("test/keys", map.KeyCatalog, "键目录");
                    t.Equal("test_entry", read.Kind, "结果类型");
                    t.Equal(false, map.Has(target, "key"), "缺键");
                    t.Equal(false, read.Read(target).HasValue, "无条目");
                    entries["key"] = new[] { 0 };
                    t.Equal("key", string.Join(",", map.Keys(target)), "枚举当前键");
                    t.Equal(true, map.Has(target, "key"), "零值键存在");
                    t.Equal(0, ((int[])read.Read(target).Value.Receiver)[0], "读取零值");
                    entries["key"] = new[] { 3 };
                    t.Equal(3, ((int[])read.Read(target).Value.Receiver)[0], "重新读取同一键");
                    entries.Remove("key");
                    t.Equal("", string.Join(",", map.Keys(target)), "不缓存已删除的键");
                    t.Equal(false, read.Read(target).HasValue, "删除后缺失");
                }
            });
            cases.AddRange(ParserTests.Cases());
            cases.AddRange(AliasTests.Cases());
            cases.AddRange(GeneNumberTests.Cases());
            Storehand.Core.Lang.AliasConfig.Load(new[] {
                System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "aliases.properties"))
            }, message => throw new Exception(message));
            cases.AddRange(CompilerTests.Cases());
            cases.Add(new TestCase
            {
                Id = "Composite01", Description = "默认成员能力和独立缺值", Input = "value=0,flag=false,text=empty",
                Body = t =>
                {
                    var kinds = System.Linq.Enumerable.ToDictionary(Provider.Builtins(), k => k.Kind);
                    var members = new Dictionary<string, Provider> {
                        ["value"] = kinds["int"], ["flag"] = kinds["bool"], ["text"] = kinds["string"] };
                    var reads = new Dictionary<string, Func<object, FieldValue?>> {
                        ["value"] = _ => FieldValue.Int(0), ["flag"] = _ => FieldValue.Bool(false),
                        ["text"] = _ => FieldValue.String("") };
                    var v = FieldValue.Reference("sample", new CompositeValue(null, reads));
                    CompositeProvider Make(string key) => CompositeProvider.Create("sample", members, key);
                    var n = Make("value");
                    t.Equal(true, n.Sortable && n.AsNumber(v).Value.Integer == 0 && !n.AsBool(v) && n.AsString == null, "int");
                    t.Equal(true, n.Has(v, "flag") && n.Has(v, "text") && n.Has(v, "value"), "presence");
                    t.Equal(true, Make("text").AsString(v) == "" && !Make("flag").Sortable, "scalar types");
                    var none = Make(null);
                    t.Equal(true, !none.Sortable && none.AsNumber == null && none.AsString == null && none.AsBool == null, "no default");
                    reads.Remove("value");
                    t.Equal(true, !n.Has(v, "value") && n.AsNumber(v) == null && n.Has(v, "flag"), "missing");
                }
            });
            cases.Add(new TestCase
            {
                Id = "Part01", Description = "成分百分比与零分母", Input = "1981/2000, 0/0, 0/1",
                Body = t =>
                {
                    var dust = PercentProvider.Create(1981, 2000);
                    Provider provider = new PercentProvider();
                    t.Equal(1981L, provider.AsNumber(dust).Value.Integer, "裸数字");
                    t.Equal(99.05d, ((PercentValue)dust.Receiver).Percentage, "梦尘");
                    t.Equal(99.26d, new PercentValue(4963, 5000).Percentage, "咖啡因药片");
                    t.Equal(true, new PercentValue(1, 3).Percentage > 33.33d, "保留精度");
                    t.Equal(false, new PercentValue(0, 0).HasPercentage, "空容器");
                    t.Equal(0d, new PercentValue(0, 1).Percentage, "无此成分");
                }
            });
            cases.Add(new TestCase
            {
                Id = "Kind01", Description = "类型排序能力与百分数", Input = "kind",
                Body = t =>
                {
                    var kinds = System.Linq.Enumerable.ToDictionary(Provider.Builtins(), k => k.Kind);
                    foreach (var id in new[] { FieldKind.Int, FieldKind.Set })
                    {
                        var kind = kinds[id];
                        t.Equal(id == FieldKind.Int, kind.ResolveSortable(new FieldDefinition("a", id)), "继承");
                        t.Equal(false, kind.ResolveSortable(new FieldDefinition("b", id, false)), "禁用");
                        bool allowed = false;
                        try { allowed = kind.ResolveSortable(new FieldDefinition("c", id, true)); }
                        catch (ArgumentException) { }
                        t.Equal(id == FieldKind.Int, allowed, "强制开启");
                    }
                    var percent = kinds[FieldKind.Percent];
                    var value = PercentProvider.Create(1.5, 3L);
                    t.Equal(50d, ((PercentValue)value.Receiver).Percentage, "混合数值");
                    t.Equal(1.5, percent.Get("amount").Read(value).Value.NumberValue.Real, "保留小数");
                    t.Equal(false, percent.Get("percentage").Read(PercentProvider.Create(1, 0)).HasValue, "零分母");
                    t.Equal(true, ((IOrdered)percent).CompareSame(PercentProvider.Create(60,120), PercentProvider.Create(50,50)) > 0, "原量优先");
                    t.Equal(true, new Number(9007199254740993L).CompareTo(new Number(9007199254740992d)) > 0, "精确整数");
                }
            });
            cases.Add(new TestCase
            {
                Id = "Part02", Description = "成分排序", Input = "10/20, 8/8, 8/10, 0/1, 0/0",
                Body = t =>
                {
                    t.Equal(true, new FieldDefinition("WATER", FieldKind.Percent, true).Sortable.Value, "允许排序");
                    var parts = new[] { new PercentValue(10,20), new PercentValue(8,8), new PercentValue(8,10),
                        new PercentValue(0,1), new PercentValue(0,0) };
                    for (int i = 0; i < parts.Length; i++)
                        for (int j = 0; j < parts.Length; j++)
                            t.Equal(Math.Sign(j-i), Math.Sign(parts[i].CompareTo(parts[j])), "排序");
                    t.Equal(0, new PercentValue(0, 5).CompareTo(new PercentValue(0, 7)), "稳定平局");
                }
            });

            cases.Add(new TestCase
            {
                Id = "Storage01", Description = "引用载荷和内联数值", Input = "set, string, bool, number",
                Body = t =>
                {
                    var kinds = System.Linq.Enumerable.ToDictionary(Provider.Builtins(), k => k.Kind);
                    var entries = new[] { "a", "b" };
                    var set = SetProvider.Create(entries);
                    t.Equal(true, ReferenceEquals(entries, set.Receiver), "集合不复制");
                    t.Equal(true, ((IMembership)kinds[set.Kind]).Has(set, "b"), "集合查询");
                    t.Equal(false, kinds[set.Kind].AsBool(SetProvider.Create(null)), "空集合");
                    t.Equal("", kinds[FieldKind.String].AsString(FieldValue.String(null)), "空字符串");
                    t.Equal(1L, kinds[FieldKind.Bool].AsNumber(FieldValue.Bool(true)).Value.Integer, "布尔数值");
                    var large = FieldValue.Numeric(9007199254740993L);
                    t.Equal(true, large.Receiver == null, "数值无引用");
                    t.Equal(9007199254740993L, kinds[large.Kind].AsNumber(large).Value.Integer, "整数精度");
                }
            });

            cases.Add(new TestCase
            {
                Id = "CompileOps", Description = "比较语义在编译时绑定", Input = "operators, percent",
                Body = t =>
                {
                    foreach (var op in (Lang.CompareOp[])Enum.GetValues(typeof(Lang.CompareOp)))
                    {
                        var test = Provider.CompileOperator(op);
                        foreach (int sign in new[] { int.MinValue, 0, int.MaxValue })
                        {
                            bool expected = op switch
                            {
                                Lang.CompareOp.Equal => sign == 0,
                                Lang.CompareOp.NotEqual => sign != 0,
                                Lang.CompareOp.Less => sign < 0,
                                Lang.CompareOp.LessEqual => sign <= 0,
                                Lang.CompareOp.Greater => sign > 0,
                                Lang.CompareOp.GreaterEqual => sign >= 0,
                                _ => throw new ArgumentOutOfRangeException()
                            };
                            t.Equal(expected, test(sign), op.ToString());
                        }
                    }
                    var percent = new PercentProvider();
                    var right = new Lang.ValueLiteral { Kind = Lang.ValueKind.Percent, Number = 50 };
                    var greater = percent.CompileCompare(Lang.CompareOp.Greater, right);
                    right.Number = 100;
                    t.Equal(true, greater(PercentProvider.Create(3, 4)), "快照阈值");
                    t.Equal(false, greater(PercentProvider.Create(3, 0)), "无效分母");
                    right.Kind = Lang.ValueKind.Int;
                    t.Equal(true, percent.CompileCompare(Lang.CompareOp.Greater, right) == null, "回退到含量");
                    t.Equal(true, percent.AsString == null, "不存在的转换");
                }
            });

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
