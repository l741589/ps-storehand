using System.Collections.Generic;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class DocumentProvider : ItemGroupProvider
    {
        public override string ProviderId => "document";
        protected override string[] SupportedTags { get; } = new[] { "PERMIT_ITEM_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("permit_tags", FieldKind.Set, Permits));

        private static FieldValue? Permits(GameItem item)
        {
            var ids = new HashSet<string>();
            int n = TagCount(item, "PERMIT_ITEM_COUNT");
            for (int i = 1; i <= n; i++)
            {
                var tag = Lookup(item, "PERMIT_ITEM_TAG" + i);
                if (tag?.valueEnabled == true && !string.IsNullOrWhiteSpace(tag.valueString)) ids.Add(tag.valueString);
            }
            return SetProvider.Create(ids);
        }
    }
}
