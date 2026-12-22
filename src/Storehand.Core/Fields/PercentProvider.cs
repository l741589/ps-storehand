using Storehand.Core.Lang;

namespace Storehand.Core.Fields
{
    public sealed class PercentValue : System.IComparable<PercentValue>
    {
        public readonly Number Amount, Total;
        public PercentValue(Number amount, Number total) { Amount = amount; Total = total; }
        public bool HasPercentage => Total.Real > 0 && !double.IsInfinity(Total.Real)
            && !double.IsInfinity(Ratio) && !double.IsNaN(Ratio);
        private double Ratio => Amount.Real * 100d / Total.Real;
        public double Percentage => HasPercentage ? Ratio : double.NaN;

        public int CompareTo(PercentValue other)
        {
            if (other == null) return 1;
            int amount = Amount.CompareTo(other.Amount);
            if (amount != 0) return amount;
            if (!HasPercentage || !other.HasPercentage)
                return HasPercentage.CompareTo(other.HasPercentage);
            return Percentage.CompareTo(other.Percentage);
        }
    }

    public sealed class PercentProvider : OrderedProvider<PercentValue>
    {
        public override string Kind => FieldKind.Percent;
        public static FieldValue Create(Number amount, Number total) =>
            FieldValue.Reference(FieldKind.Percent, new PercentValue(amount, total));

        protected override System.Func<PercentValue, Number?> ReadNumber => value => value.Amount;
        protected override System.Func<PercentValue, bool> ReadBool => value => value.Amount.Real != 0;
        protected override System.Comparison<PercentValue> CompareReceivers => (a, b) => a.CompareTo(b);

        protected override System.Func<PercentValue, bool> CompileTypedCompare(CompareOp op, ValueLiteral right)
        {
            if (right.Kind != ValueKind.Percent) return null;
            var threshold = right.Number;
            var test = CompileOperator(op);
            return value => value.HasPercentage && test(value.Percentage.CompareTo(threshold));
        }

        public override BoundMember Get(string key)
        {
            switch (key)
            {
                case "amount": return Member(FieldKind.Number, v => FieldValue.Numeric(v.Amount));
                case "total": return Member(FieldKind.Number, v => FieldValue.Numeric(v.Total));
                case "percentage": return Member(FieldKind.Float, v =>
                    v.HasPercentage ? FieldValue.Float(v.Percentage) : (FieldValue?)null);
                default: return null;
            }
        }
    }
}
