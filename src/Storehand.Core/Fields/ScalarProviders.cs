using System.Collections.Generic;
using Storehand.Core.Lang;

namespace Storehand.Core.Fields
{
    internal sealed class NumberProvider : Provider, IOrdered
    {
        public override string Kind { get; }
        public NumberProvider(string kind) => Kind = kind;
        public override Number? AsNumber(FieldValue value) => value.NumberValue;
        public override bool AsBool(FieldValue value) => value.NumberValue.Real != 0;
        public int CompareSame(FieldValue a, FieldValue b) => a.NumberValue.CompareTo(b.NumberValue);
    }

    internal sealed class BoolProvider : Provider
    {
        public override string Kind => FieldKind.Bool;
        public override Number? AsNumber(FieldValue value) => value.NumberValue;
        public override bool AsBool(FieldValue value) => value.NumberValue.Integer != 0;
    }

    internal sealed class StringProvider : OrderedProvider<string>
    {
        public override string Kind => FieldKind.String;
        protected override string AsString(string value) => value;
        protected override bool AsBool(string value) => !string.IsNullOrEmpty(value);
        protected override int CompareSame(string a, string b) => string.CompareOrdinal(a, b);
    }

    public sealed class SetProvider : Provider<IReadOnlyCollection<string>>, IMembership
    {
        public override string Kind => FieldKind.Set;
        public static FieldValue Create(IReadOnlyCollection<string> values) =>
            FieldValue.Reference(FieldKind.Set, values ?? System.Array.Empty<string>());

        protected override bool AsBool(IReadOnlyCollection<string> values) => values.Count != 0;

        public bool Has(FieldValue value, string key)
        {
            foreach (var entry in (IReadOnlyCollection<string>)value.Receiver)
                if (entry == key) return true;
            return false;
        }
    }
}
