using System;

namespace Storehand.Core.Fields
{
    public sealed class FieldDefinition
    {
        public string Key { get; }
        public FieldKind Kind { get; }
        public bool Sortable { get; }
        public string ValueCatalog { get; }
        public string LabelTable { get; }
        public string LabelKey { get; }
        public bool Translate { get; }

        public FieldDefinition(string key, FieldKind kind, bool sortable = false,
            string valueCatalog = null, bool translate = true, string labelTable = null, string labelKey = null)
        {
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException(nameof(key));
            if ((labelTable == null) != (labelKey == null) || (!translate && labelKey != null))
                throw new ArgumentException(nameof(labelTable));
            if (sortable && kind != FieldKind.Int && kind != FieldKind.Long &&
                kind != FieldKind.Float && kind != FieldKind.String && kind != FieldKind.Part)
                throw new ArgumentException(nameof(sortable));
            if (valueCatalog != null && kind != FieldKind.Int && kind != FieldKind.String && kind != FieldKind.Set)
                throw new ArgumentException(nameof(valueCatalog));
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
