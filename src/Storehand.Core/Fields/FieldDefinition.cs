using System;

namespace Storehand.Core.Fields
{
    public sealed class FieldDefinition
    {
        public BoundMember Reader { get; }
        public string Key { get; }
        public string Kind { get; }
        public bool? Sortable { get; }
        public string ValueCatalog { get; }
        public string LabelTable { get; }
        public string LabelKey { get; }
        public bool Translate { get; }

        public FieldDefinition(string key, string kind, bool? sortable = null,
            string valueCatalog = null, bool translate = true, string labelTable = null, string labelKey = null, Func<FieldValue, FieldContext, FieldValue?> read = null)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException(nameof(key));
            if ((labelTable == null) != (labelKey == null) || (!translate && labelKey != null))
                throw new ArgumentException(nameof(labelTable));
            Reader = read == null ? null : new BoundMember(kind, read);
            Key = key;
            Kind = kind;
            Sortable = sortable;
            ValueCatalog = valueCatalog;
            Translate = translate;
            LabelTable = labelTable;
            LabelKey = labelKey;
        }
    }
}
