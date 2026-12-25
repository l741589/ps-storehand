using System;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;

namespace Storehand.Core.Tests
{
    internal static class GeneNumberTests
    {
        public static IEnumerable<TestCase> Cases()
        {
            yield return new TestCase
            {
                Id = "GeneRank01", Description = "基因按等级比较，字母大小写不敏感，非法字符串恒假",
                Input = "fertility base=50; 47,48,56,70",
                Body = t =>
                {
                    var provider = new GeneNumberProvider();
                    Func<double, Func<CompareOp, string, bool>> make = raw =>
                    {
                        FieldValue value = Value(raw, 50, true);
                        return (op, rank) => provider.CompileCompare(op, ValueLiteral.String(rank, 0, 0))(value);
                    };
                    var c = make(47);
                    t.True(c(CompareOp.Equal, "C"), "最低档");
                    var b = make(48);
                    t.True(b(CompareOp.Equal, "B") && b(CompareOp.Greater, "C") && b(CompareOp.GreaterEqual, "B"), "B 档");
                    var a = make(56);
                    t.True(a(CompareOp.Equal, "A") && a(CompareOp.Equal, "a"), "A 档和大小写");
                    t.False(a(CompareOp.Greater, "A"), "同档不满足严格大于");
                    t.True(a(CompareOp.GreaterEqual, "A") && a(CompareOp.LessEqual, "A"), "A 档包含等号");
                    t.True(a(CompareOp.Greater, "B") && a(CompareOp.Greater, "b"), "A 优于 B");
                    var s = make(70);
                    t.True(s(CompareOp.Equal, "s") && s(CompareOp.Greater, "A") && s(CompareOp.GreaterEqual, "S"), "S 档");
                    t.False(s(CompareOp.Less, "S") || s(CompareOp.Greater, "S"), "S 档不大于也不小于 S");
                    FieldValue identifier = Value(56, 50, true);
                    t.True(provider.CompileCompare(CompareOp.Equal, ValueLiteral.IdentifierValue("A", 0, 0))(identifier),
                        "裸标识符同义");

                    foreach (string invalid in new[] { "", "D", "AA", " A ", "Ａ", "s\u0000", "56" })
                    {
                        foreach (CompareOp op in new[]
                        {
                            CompareOp.Equal, CompareOp.NotEqual, CompareOp.Greater, CompareOp.GreaterEqual,
                            CompareOp.Less, CompareOp.LessEqual
                        })
                        {
                            t.False(provider.CompileCompare(op, ValueLiteral.String(invalid, 0, 0))(Value(70, 50, true)),
                                "非法字符串 " + invalid + " / " + op);
                        }
                    }
                }
            };
            yield return new TestCase
            {
                Id = "GeneBoundary01", Description = "等级边界包含下界，饥饿速度按有利方向归一化",
                Input = "three cutoffs; hunger 45/70",
                Body = t =>
                {
                    t.Equal(GeneGrades.C, GeneGrades.ClassifyQuality(-0.06), "C 上侧");
                    t.Equal(GeneGrades.B, GeneGrades.ClassifyQuality(GeneGrades.BThreshold), "B 下界");
                    t.Equal(GeneGrades.B, GeneGrades.ClassifyQuality(0), "基础值为 B");
                    t.Equal(GeneGrades.A, GeneGrades.ClassifyQuality(GeneGrades.AThreshold), "A 下界");
                    t.Equal(GeneGrades.S, GeneGrades.ClassifyQuality(GeneGrades.SThreshold), "S 下界");
                    t.True(GeneGrades.ClassifyQuality(GeneGrades.SThreshold - 1e-12) == GeneGrades.A, "S 下界以下");
                    var higher = new GeneRule(50, true);
                    t.Equal(GeneGrades.A, GeneGrades.Classify(56, higher), "繁殖力 56");
                    t.Equal(GeneGrades.S, GeneGrades.Classify(70, higher), "繁殖力 70");

                    var hungryRule = new GeneRule(65, false);
                    t.Equal(GeneGrades.S, GeneGrades.Classify(45, hungryRule), "低饥饿速度是 S");
                    t.Equal(GeneGrades.C, GeneGrades.Classify(70, hungryRule), "高饥饿速度是 C");
                    var rawRule = new GeneRule(65, true);
                    t.Equal(GeneGrades.C, GeneGrades.Classify(45, rawRule), "同值反向用于验证归一化");

                    var provider = new GeneNumberProvider();
                    FieldValue hungry = Value(45, 65, false);
                    t.True(provider.CompileCompare(CompareOp.GreaterEqual, ValueLiteral.String("A", 0, 0))(hungry), "低饥饿速度达到好等级");
                    t.False(provider.CompileCompare(CompareOp.LessEqual, ValueLiteral.String("A", 0, 0))(hungry), "S 不低于 A");
                    t.False(provider.CompileCompare(CompareOp.GreaterEqual, ValueLiteral.String("A", 0, 0))(Value(70, 65, false)),
                        "高饥饿速度不是好等级");
                    t.True(provider.CompileCompare(CompareOp.Less, ValueLiteral.String("B", 0, 0))(Value(70, 65, false)),
                        "高饥饿速度低于 B");
                }
            };
            yield return new TestCase
            {
                Id = "GenePercent01", Description = "基因百分比按基础值换算阈值，不按方向反转或取整",
                Input = "fertility 120%, hunger 90%",
                Body = t =>
                {
                    var provider = new GeneNumberProvider();
                    var fertility = new ValueLiteral[] { ValueLiteral.Percent(120, "120%", 0, 0) };
                    Func<FieldValue, CompareOp, bool> test = (value, op) =>
                        provider.CompileCompare(op, fertility[0])(value);
                    t.False(test(Value(56, 50, true), CompareOp.GreaterEqual), "56 未到 60");
                    t.True(test(Value(60, 50, true), CompareOp.GreaterEqual), "60 等于阈值");
                    t.True(test(Value(60, 50, true), CompareOp.Equal), "百分比可用于等值");
                    t.False(test(Value(70, 50, true), CompareOp.Equal), "70 不等于阈值");
                    t.True(test(Value(56, 50, true), CompareOp.Less), "小于阈值");

                    FieldValue hungerHigh = Value(60, 65, false);
                    var ninety = ValueLiteral.Percent(90, "90%", 0, 0);
                    t.False(provider.CompileCompare(CompareOp.LessEqual, ninety)(hungerHigh), "低方向不反转百分比");
                    t.True(provider.CompileCompare(CompareOp.Greater, ninety)(hungerHigh), "60 大于 58.5");
                    t.True(provider.CompileCompare(CompareOp.LessEqual, ninety)(Value(58.5, 65, false)),
                        "58.5 恰在阈值");
                }
            };
            yield return new TestCase
            {
                Id = "GeneValue01", Description = "gene_number 保持原始数值能力，缺规则时仅停用等级和百分比",
                Input = "raw numeric, sort, missing rule",
                Body = t =>
                {
                    var provider = new GeneNumberProvider();
                    t.Equal(56d, provider.AsNumber(Value(56, 50, true)).Value.Real, "原始数字");
                    t.True(provider.AsBool(Value(56, 50, true)) && !provider.AsBool(Value(0, 50, true)), "真假判断");
                    FieldValue a = Value(40, 50, true), b = Value(60, 50, true);
                    t.True(provider.CompareSame(a, b) < 0, "排序使用原始数值");
                    t.Null(provider.CompileCompare(CompareOp.Greater, ValueLiteral.Int(50, "50", 0, 50)), "数字交回通用比较");

                    FieldValue noRule = FieldValue.GeneNumber(60, null);
                    t.Equal(60d, provider.AsNumber(noRule).Value.Real, "缺规则仍可读数字");
                    t.False(provider.CompileCompare(CompareOp.Greater, ValueLiteral.String("A", 0, 0))(noRule), "缺规则等级比较为假");
                    t.False(provider.CompileCompare(CompareOp.LessEqual,
                        ValueLiteral.Percent(100, "100%", 0, 0))(noRule), "缺规则百分比为假");
                    var builtins = new Dictionary<string, Provider>();
                    foreach (var kind in Provider.Builtins()) builtins.Add(kind.Kind, kind);
                    t.True(builtins.ContainsKey(FieldKind.GeneNumber), "内置注册 gene_number");
                    t.False(new GeneNumberProvider().CompileCompare(CompareOp.Equal,
                        ValueLiteral.String("Z", 0, 0))(Value(50, 50, true)), "Z 非法");
                }
            };
        }

        private static FieldValue Value(double raw, double @base, bool higherIsBetter) =>
            FieldValue.GeneNumber(raw, new GeneRule(@base, higherIsBetter));
    }
}
