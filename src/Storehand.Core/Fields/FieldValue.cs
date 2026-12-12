using System.Collections.Generic;

namespace Storehand.Core.Fields
{
    public enum FieldScope
    {
        World = 0,
        Item = 1,
        Container = 2,
        Liquid = 3,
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
        Object = 6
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

        private FieldValue(FieldKind kind, long l, double f, bool b, string s, IReadOnlyCollection<string> set)
        {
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
            get { return Kind == FieldKind.Int || Kind == FieldKind.Long || Kind == FieldKind.Float; }
        }

        public double AsDouble()
        {
            if (Kind == FieldKind.Float) return FloatValue;
            if (Kind == FieldKind.Int || Kind == FieldKind.Long) return LongValue;
            return 0d;
        }

        public long AsLong()
        {
            if (Kind == FieldKind.Float) return (long)FloatValue;
            if (Kind == FieldKind.Int || Kind == FieldKind.Long) return LongValue;
            return 0L;
        }
    }
}
