namespace Storehand.Core.Fields
{
    public static class FieldKind
    {
        public const string Item = "Item", Inventory = "Inventory", World = "World", Event = "Event";
        public const string Int = "int", Long = "long", Float = "float", Bool = "bool", String = "string";
        public const string Number = "number", Set = "set", Percent = "percent", GeneNumber = "gene_number",
            TagMap = "tag_map", FeatureMap = "feature_map";
    }

    public readonly struct Number : System.IComparable<Number>
    {
        public readonly long Integer;
        public readonly double Real;
        public readonly bool Floating;
        public Number(long n) { Integer = n; Real = n; Floating = false; }
        public Number(double n) { Integer = 0; Real = n; Floating = true; }
        public static implicit operator Number(long n) => new Number(n);
        public static implicit operator Number(double n) => new Number(n);
        public int CompareTo(Number b)
        {
            if (!Floating && !b.Floating) return Integer.CompareTo(b.Integer);
            if (Floating && b.Floating) return Real.CompareTo(b.Real);
            if (Floating) return -b.CompareTo(this);
            if (double.IsNaN(b.Real) || b.Real < long.MinValue) return 1;
            if (b.Real >= 9223372036854775808d) return -1;
            int result = Integer.CompareTo((long)b.Real);
            return result != 0 ? result : Real.CompareTo(b.Real);
        }
    }

    // Only numeric values (including booleans) need inline storage.
    public readonly struct FieldValue
    {
        public readonly string Kind;
        public readonly Number NumberValue;
        public readonly object Receiver;

        private FieldValue(string kind, Number number, object receiver = null)
        {
            Kind = kind;
            NumberValue = number;
            Receiver = receiver;
        }

        public static FieldValue Int(long value) => new FieldValue(FieldKind.Int, value);
        public static FieldValue Long(long value) => new FieldValue(FieldKind.Long, value);
        public static FieldValue Float(double value) => new FieldValue(FieldKind.Float, value);
        public static FieldValue Numeric(Number value) => new FieldValue(FieldKind.Number, value);
        public static FieldValue GeneNumber(Number value, GeneRule rule) =>
            new FieldValue(FieldKind.GeneNumber, value, rule);
        public static FieldValue Bool(bool value) => new FieldValue(FieldKind.Bool, value ? 1L : 0L);
        public static FieldValue String(string value) => Reference(FieldKind.String, value ?? "");
        public static FieldValue Reference(string kind, object receiver) => new FieldValue(kind, default, receiver);
    }
}
