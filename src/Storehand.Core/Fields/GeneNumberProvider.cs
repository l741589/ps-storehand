using System;
using Storehand.Core.Lang;

namespace Storehand.Core.Fields
{
    /// <summary>Immutable game data needed to interpret one gene value.</summary>
    public sealed class GeneRule
    {
        public readonly double BaseValue;
        public readonly bool HigherIsBetter;

        public GeneRule(double baseValue, bool higherIsBetter)
        {
            if (double.IsNaN(baseValue) || double.IsInfinity(baseValue) || baseValue <= 0)
                throw new ArgumentOutOfRangeException(nameof(baseValue));
            BaseValue = baseValue;
            HigherIsBetter = higherIsBetter;
        }
    }

    public static class GeneGrades
    {
        public const int C = 0, B = 1, A = 2, S = 3;

        // Item Details 1.0.1 normalized thresholds, in the favorable direction.
        public const double BThreshold = -0.05278640450004207;
        public const double AThreshold = 0.11270166537925830;
        public const double SThreshold = 0.27639320225002106;

        public static bool TryParseRank(string text, out int rank)
        {
            rank = -1;
            if (text == null || text.Length != 1) return false;
            switch (text[0])
            {
                case 'c': case 'C': rank = C; return true;
                case 'b': case 'B': rank = B; return true;
                case 'a': case 'A': rank = A; return true;
                case 's': case 'S': rank = S; return true;
                default: return false;
            }
        }

        public static int Classify(double raw, GeneRule rule)
        {
            if (rule == null) throw new ArgumentNullException(nameof(rule));
            if (double.IsNaN(raw) || double.IsInfinity(raw))
                throw new ArgumentOutOfRangeException(nameof(raw));
            double q = (raw - rule.BaseValue) / rule.BaseValue;
            if (!rule.HigherIsBetter) q = -q;
            return ClassifyQuality(q);
        }

        public static int ClassifyQuality(double q)
        {
            if (double.IsNaN(q) || double.IsInfinity(q))
                throw new ArgumentOutOfRangeException(nameof(q));
            if (q >= SThreshold) return S;
            if (q >= AThreshold) return A;
            if (q >= BThreshold) return B;
            return C;
        }
    }

    /// <summary>
    /// A raw numeric gene value with its game rule attached. Numeric reads and sorting stay numeric;
    /// rank strings and percentage literals are interpreted only for this value kind.
    /// </summary>
    public sealed class GeneNumberProvider : Provider, IOrdered
    {
        public override string Kind => FieldKind.GeneNumber;
        public override Func<FieldValue, FieldContext, bool> Supports =>
            (value, _) => value.Kind == FieldKind.GeneNumber;
        public override Func<FieldValue, Number?> AsNumber => value => value.NumberValue;
        public override Func<FieldValue, bool> AsBool => value => value.NumberValue.Real != 0;
        public Comparison<FieldValue> CompareSame => (a, b) => a.NumberValue.CompareTo(b.NumberValue);

        public override Func<FieldValue, bool> CompileCompare(CompareOp op, ValueLiteral right)
        {
            if (right == null) return _ => false;
            if (right.Kind == ValueKind.String || right.Kind == ValueKind.Identifier)
            {
                int target;
                if (!GeneGrades.TryParseRank(right.Text, out target)) return _ => false;
                var test = CompileOperator(op);
                return value => value.Receiver is GeneRule rule && IsFinite(value.NumberValue.Real) &&
                    test(GeneGrades.Classify(value.NumberValue.Real, rule).CompareTo(target));
            }
            if (right.Kind == ValueKind.Percent)
            {
                double percent = right.Number;
                if (double.IsNaN(percent) || double.IsInfinity(percent)) return _ => false;
                var test = CompileOperator(op);
                return value =>
                {
                    if (!(value.Receiver is GeneRule rule) || !IsFinite(value.NumberValue.Real)) return false;
                    double threshold = rule.BaseValue * percent / 100d;
                    if (double.IsNaN(threshold)) return false;
                    return test(value.NumberValue.CompareTo(new Number(threshold)));
                };
            }
            return null;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
