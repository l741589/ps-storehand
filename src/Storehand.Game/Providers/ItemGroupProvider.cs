using System;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Game;

namespace Storehand.Providers
{
    internal abstract class ItemGroupProvider : Provider<GameItem>
    {
        public sealed override string Kind => FieldKind.Item;
        public abstract override string ProviderId { get; }
        protected abstract string[] SupportedTags { get; }
        public abstract override IReadOnlyList<FieldDefinition> Fields { get; }

        // Capture the tags only. Compiled readers must not retain the provider.
        protected sealed override Func<GameItem, FieldContext, bool> SupportsReceiver
        {
            get
            {
                var tags = SupportedTags;
                return (item, _) =>
                {
                    var state = item.modifiedState ?? item.state;
                    if (state?.dict == null) return false;
                    if (tags == null) return true;
                    foreach (var tag in tags)
                        if (ItemQuery.Enabled(item, tag)) return true;
                    return false;
                };
            }
        }

        protected static IReadOnlyList<FieldDefinition> DefineFields(params FieldDefinition[] fields) =>
            Array.AsReadOnly(fields);

        protected static FieldDefinition Read(string name, string kind, Func<GameItem, FieldValue?> read,
            string catalog = null) => Field(name, kind, (item, _) => read(item), valueCatalog: catalog);
    }
}
