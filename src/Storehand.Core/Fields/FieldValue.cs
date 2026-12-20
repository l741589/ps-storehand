using System.Collections.Generic;

namespace Storehand.Core.Fields
{
    public enum FieldScope
    {
        World = 0,
        Item = 1,
        Inventory = 2,
        Event = 4
    }

    public enum FieldKind
    {
        Int = 0,
        Long = 1,
        Float = 2,
        Bool = 3,
        String = 4,
        Set = 5,
        Object = 6,
        Part = 7
    }

    public readonly struct PartValue : System.IComparable<PartValue>
    {
        public readonly long Amount;
        public readonly long Total;
        public PartValue(long amount, long total) { Amount = amount; Total = total; }
        public bool HasPercentage => Total > 0;
        // Scale the integer first so 1981/2000 compares equal to the literal 99.05%.
        public double Percentage => HasPercentage ? Amount * 100d / Total : double.NaN;

        public int CompareTo(PartValue other)
        {
            int amount = Amount.CompareTo(other.Amount);
            if (amount != 0) return amount;
            if (!HasPercentage || !other.HasPercentage)
                return HasPercentage.CompareTo(other.HasPercentage);
            return Percentage.CompareTo(other.Percentage);
        }
    }

    /// <summary>
    /// Closed value type shared by the pure core and the game layer. Keeps predicate
    /// evaluation free of object boxing and makes illegal comparisons detectable at load time.
    /// </summary>
    public readonly struct FieldValue
    {
        public readonly FieldKind Kind;
        public readonly long LongValue;
        public readonly double FloatValue;
        public readonly bool BoolValue;
        public readonly string StringValue;
        public readonly IReadOnlyCollection<string> SetValue;

        private readonly long partTotal;
        public PartValue PartValue => new PartValue(LongValue, partTotal);
        public static FieldValue Part(long amount, long total) =>
            new FieldValue(FieldKind.Part, amount, amount, false, null, null, total);

        private FieldValue(FieldKind kind, long l, double f, bool b, string s, IReadOnlyCollection<string> set, long total = 0)
        {
            partTotal = total;
            Kind = kind;
            LongValue = l;
            FloatValue = f;
            BoolValue = b;
            StringValue = s;
            SetValue = set;
        }

        public static FieldValue Int(long v)
        {
            return new FieldValue(FieldKind.Int, v, v, false, null, null);
        }

        public static FieldValue Long(long v)
        {
            return new FieldValue(FieldKind.Long, v, v, false, null, null);
        }

        public static FieldValue Float(double v)
        {
            return new FieldValue(FieldKind.Float, 0L, v, false, null, null);
        }

        public static FieldValue Bool(bool v)
        {
            return new FieldValue(FieldKind.Bool, 0L, 0d, v, null, null);
        }

        public static FieldValue String(string v)
        {
            return new FieldValue(FieldKind.String, 0L, 0d, false, v ?? "", null);
        }

        public static FieldValue Set(IReadOnlyCollection<string> v)
        {
            return new FieldValue(FieldKind.Set, 0L, 0d, false, null, v ?? EmptySet);
        }

        private static readonly string[] EmptySet = new string[0];

        public bool IsNumeric
        {
            get { return Kind == FieldKind.Int || Kind == FieldKind.Long || Kind == FieldKind.Float || Kind == FieldKind.Part; }
        }

        public double AsDouble()
        {
            if (Kind == FieldKind.Float) return FloatValue;
            if (IsNumeric) return LongValue;
            return 0d;
        }

        public long AsLong()
        {
            if (Kind == FieldKind.Float) return (long)FloatValue;
            if (IsNumeric) return LongValue;
            return 0L;
        }
    }
}
