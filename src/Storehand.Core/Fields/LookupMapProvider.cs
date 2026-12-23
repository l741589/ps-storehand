using System;

namespace Storehand.Core.Fields
{
    // A map keeps its receiver. Both membership and keyed reads query the current state.
    public sealed class LookupMapProvider<TSource, TEntry> : Provider<TSource>, IMembership
        where TSource : class where TEntry : class
    {
        public override string Kind { get; }
        public override string KeyCatalog { get; }
        public Func<FieldValue, string, bool> Has { get; }
        private readonly string entryKind;
        private readonly Func<TSource, string, TEntry> find;

        public LookupMapProvider(string kind, string catalog, string entryKind, Func<TSource, string, TEntry> find)
        {
            Kind = kind;
            KeyCatalog = catalog;
            this.entryKind = entryKind;
            this.find = find ?? throw new ArgumentNullException(nameof(find));
            Has = (value, key) => find((TSource)value.Receiver, key) != null;
        }

        public override BoundMember Get(string key)
        {
            // Bound readers outlive the registry. Capture only the delegate and result kind.
            var lookup = find;
            string result = entryKind;
            return new BoundMember(result, (value, _) => lookup((TSource)value.Receiver, key) is TEntry entry
                ? FieldValue.Reference(result, entry) : (FieldValue?)null);
        }
    }
}
