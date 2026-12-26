using System;
using System.Collections.Generic;

namespace Storehand.Core.Fields
{
    public interface IKeyEnumerable
    {
        IEnumerable<string> Keys(FieldValue value);
    }

    public interface IEntryMembers
    {
        IReadOnlyList<string> AdditionalMembers { get; }
    }

    // A map keeps its receiver. Both membership and keyed reads query the current state.
    public sealed class LookupMapProvider<TSource, TEntry> : Provider<TSource>, IMembership, IKeyEnumerable, ISequenceProvider
        where TSource : class where TEntry : class
    {
        public override string Kind { get; }
        public override string KeyCatalog { get; }
        public Func<FieldValue, string, bool> Has { get; }
        private readonly string entryKind;
        private readonly Func<TSource, string, TEntry> find;
        private readonly Func<TSource, IEnumerable<string>> keys;

        public LookupMapProvider(string kind, string catalog, string entryKind, Func<TSource, string, TEntry> find,
            Func<TSource, IEnumerable<string>> keys)
        {
            Kind = kind;
            KeyCatalog = catalog;
            this.entryKind = entryKind;
            this.find = find ?? throw new ArgumentNullException(nameof(find));
            this.keys = keys ?? throw new ArgumentNullException(nameof(keys));
            Has = (value, key) => find((TSource)value.Receiver, key) != null;
        }

        public string ElementKind => entryKind;
        public Func<FieldValue, IEnumerable<FieldValue>> Enumerate
        {
            get
            {
                var all = keys;
                var lookup = find;
                string result = entryKind;
                IEnumerable<FieldValue> Entries(FieldValue value)
                {
                    var source = (TSource)value.Receiver;
                    foreach (var key in all(source))
                        if (lookup(source, key) is TEntry entry)
                            yield return FieldValue.Reference(result, entry);
                }
                return Entries;
            }
        }

        public IEnumerable<string> Keys(FieldValue value) => keys((TSource)value.Receiver);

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
