using System;
using System.Collections.Generic;
using Storehand.Core.Lang;

namespace Storehand.Core.Tests
{
    /// <summary>Reusable layered alias parsing/domain tests for future alias namespaces.</summary>
    internal static class AliasTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            return new[]
            {
                new TestCase
                {
                    Id = "I18N-04",
                    Description = "跨表引用、默认表、原名与直接覆盖",
                    Input = "pane=Mechanic:chill",
                    Body = ctx =>
                    {
                        var labels = TranslationIndex.MergeLabels(
                            new Dictionary<string, string> { ["custom"] = "覆盖" },
                            new Dictionary<string, string> { ["custom"] = "ignored", ["pane"] = "chill",
                                ["place"] = "UI:title", ["power"] = "-" },
                            (table, key) => table + "/" + key);
                        ctx.Equal("覆盖", labels["custom"], "direct");
                        ctx.Equal("Mechanic/chill", labels["pane"], "default table");
                        ctx.Equal("UI/title", labels["place"], "explicit table");
                        ctx.Equal(true, labels["power"] == null, "raw ID");
                    }
                },
                new TestCase
                {
                    Id = "I18N-01",
                    Description = "properties 只读单个译名，重复键保留首行",
                    Input = "cost=价格,金额=钱",
                    Body = ctx =>
                    {
                        var warnings = new List<string>();
                        var labels = TranslationIndex.Properties("item", "\uFEFF!note\n# test\ncost=价格,金额=钱\ncost=冲突\nbad", warnings.Add);
                        ctx.Equal("价格,金额=钱", labels["cost"], "仅切第一个等号");
                        ctx.Equal(2, warnings.Count, "重复与格式错误");
                    }
                },
                new TestCase
                {
                    Id = "I18N-02",
                    Description = "语言优先，重名按声明顺序，正向译名保留",
                    Input = "a=同名 b=同名",
                    Body = ctx =>
                    {
                        var warnings = new List<string>();
                        var zh = new LocaleNames("zh", warnings.Add);
                        var en = new LocaleNames("en", warnings.Add);
                        var index = zh.Index("feature");
                        index.Add("b", "同名");
                        index.Add("a", "同名");
                        index.Add("c", "同名");
                        en.Index("feature").Add("x", "同名");
                        en.Index("feature").Add("y", "Only");
                        var lang = new ScriptLanguage(new[] { zh, en });
                        ctx.Equal("b", lang.Resolve("feature", "同名"), "首定义");
                        ctx.Equal("x", new ScriptLanguage(new[] { en, zh }).Resolve("feature", "同名"), "语言顺序");
                        ctx.Equal("同名", lang.Display("feature", "a"), "保留次项译名");
                        ctx.Equal("a", lang.Resolve("feature", "a"), "ID");
                        ctx.Equal("y", lang.Resolve("feature", "Only"), "次语言");
                        ctx.Equal("y", lang.Display("feature", "y"), "排序只查首语言");
                        ctx.Equal("同名", lang.Resolve("tag", "同名"), "词表隔离");
                        ctx.Equal(1, warnings.Count, "冲突只警告一次");
                    }
                },
                new TestCase
                {
                    Id = "I18N-03",
                    Description = "普通注释和语言标头边界",
                    Input = "--lang:zh",
                    Body = ctx =>
                    {
                        foreach (string header in new[] { "--lang zh", "--lang：zh", "-- author: example", "--lang" })
                        {
                            var f = Parser.Parse(header + "\non test do forget end", "test");
                            ctx.True(!f.LanguageDeclared && !f.HasErrors, header);
                        }
                        foreach (string header in new[] { "-- lang:", "-- lang: zh -- comment", "--lang: xx", "--lang: en\n--lang: zh" })
                            ctx.True(Parser.Parse(header + "\non test do forget end", "test").HasErrors, header);
                        var ordered = Parser.Parse("-- LANG : ZH, en\non test do forget end", "test");
                        ctx.True(ordered.LanguageDeclared && string.Join(",", ordered.Languages) == "zh,en", "有序声明");
                    }
                },
                new TestCase
                {
                    Id = "A01",
                    Description = "共享解析器读取任意命名空间、跳过注释与坏行并拆分多别名",
                    Input = "future.alpha=first, second\n# future.alpha=commented\nbroken line\nunknown.x=y\nfuture.=empty\n",
                    Body = ctx =>
                    {
                        List<AliasEntry> entries = AliasConfig.ParseEntries(new[]
                        {
                            "future.alpha=first, second\n# future.alpha=commented\nbroken line\nunknown.x=y\nfuture.=empty\n"
                        });
                        ctx.Equal(3, entries.Count, "保留所有命名空间的有效别名项");
                        ctx.Equal("future", entries[0].Namespace, "命名空间");
                        ctx.Equal("alpha", entries[0].Canonical, "标准名");
                        ctx.Equal("first", entries[0].Alias, "首个别名");
                        ctx.Equal("second", entries[1].Alias, "裁掉空白后的第二个别名");
                        ctx.Equal("unknown", entries[2].Namespace, "解析器不限定命名空间");
                    }
                },
                new TestCase
                {
                    Id = "A02",
                    Description = "AliasDomain 可直接复用于其他命名空间：层叠、保留名、非法别名与冲突",
                    Input = "future.alpha=first\nfuture.alpha=second\nfuture.beta=reserved\nfuture.beta=bad-alias\nfuture.beta=first\n",
                    Body = ctx =>
                    {
                        List<AliasEntry> entries = AliasConfig.ParseEntries(new[]
                        {
                            "future.alpha=first\nother.x=ignored\n",
                            "future.alpha=second\nfuture.beta=reserved\nfuture.beta=bad-alias\nfuture.beta=first\nmissing.x=y\n"
                        });
                        var domain = new AliasDomain("future", "Future", new[] { "alpha", "beta" },
                            new[] { "reserved" }, text => text.IndexOf('-') < 0);
                        var warnings = new List<string>();
                        domain.Reload(entries, warnings.Add);
                        ctx.True(domain.TryResolve("first", out string canonical) && canonical == "alpha", "首文件别名");
                        ctx.True(domain.TryResolve("second", out canonical) && canonical == "alpha", "后续文件叠加别名");
                        ctx.False(domain.TryResolve("reserved", out _), "保留别名不能占用");
                        ctx.False(domain.TryResolve("bad-alias", out _), "校验失败的别名不能占用");
                        ctx.False(domain.TryResolve("x", out _), "其他命名空间不进入本域");
                        bool badAlias = false, reserved = false, conflict = false;
                        foreach (string warning in warnings)
                        {
                            if (warning.Contains("Future alias is invalid: bad-alias")) badAlias = true;
                            if (warning.Contains("Future alias conflict: reserved")) reserved = true;
                            if (warning.Contains("Future alias conflict: first")) conflict = true;
                        }
                        ctx.True(badAlias && reserved && conflict, "三类告警各出现");
                        var next = new AliasDomain("future", "Future", new[] { "alpha", "beta" });
                        next.Reload(new[] { new AliasEntry("future", "beta", "first") }, null);
                        ctx.True(next.TryResolve("first", out canonical) && canonical == "beta", "独立实例互不影响");
                        ctx.True(domain.TryResolve("first", out canonical) && canonical == "alpha", "原实例仍指向 alpha");
                    }
                }
            };
        }
    }
}
