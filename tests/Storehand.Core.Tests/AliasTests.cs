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
