using System.Collections.Generic;
using System;

namespace Storehand.Core.Fields
{
    internal sealed class NumberProvider : Provider, IOrdered
    {
        public override string Kind { get; }
        public NumberProvider(string kind) => Kind = kind;
        public override Func<FieldValue, Number?> AsNumber => value => value.NumberValue;
        public override Func<FieldValue, bool> AsBool => value => value.NumberValue.Real != 0;
        public Comparison<FieldValue> CompareSame => (a, b) => a.NumberValue.CompareTo(b.NumberValue);
    }

    internal sealed class BoolProvider : Provider
    {
        public override string Kind => FieldKind.Bool;
        public override Func<FieldValue, Number?> AsNumber => value => value.NumberValue;
        public override Func<FieldValue, bool> AsBool => value => value.NumberValue.Integer != 0;
    }

    internal sealed class StringProvider : OrderedProvider<string>
    {
        public override string Kind => FieldKind.String;
        protected override Func<string, string> ReadString => value => value;
        protected override Func<string, bool> ReadBool => value => !string.IsNullOrEmpty(value);
        protected override Comparison<string> CompareReceivers => string.CompareOrdinal;
    }

    public sealed class SetProvider : Provider<IReadOnlyCollection<string>>, IMembership, ISequenceProvider
    {
        public override string Kind => FieldKind.Set;
        public string ElementKind => FieldKind.String;
        public Func<FieldValue, IEnumerable<FieldValue>> Enumerate => Entries;
        private static IEnumerable<FieldValue> Entries(FieldValue value)
        {
            foreach (var key in (IReadOnlyCollection<string>)value.Receiver) yield return FieldValue.String(key);
        }
        public static FieldValue Create(IReadOnlyCollection<string> values) =>
            FieldValue.Reference(FieldKind.Set, values ?? System.Array.Empty<string>());

        protected override Func<IReadOnlyCollection<string>, bool> ReadBool => values => values.Count != 0;

        public Func<FieldValue, string, bool> Has => Contains;

        private static bool Contains(FieldValue value, string key)
        {
            foreach (var entry in (IReadOnlyCollection<string>)value.Receiver)
                if (entry == key) return true;
            return false;
        }
    }
}
