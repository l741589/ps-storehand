using System;
using System.Collections.Generic;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    // Owned by a single candidate collection and its sort. Never retained across actions.
    internal sealed class PartTotals
    {
        private Dictionary<GameItem, int> totals;
        public int Get(GameItem item)
        {
            totals ??= new Dictionary<GameItem, int>();
            if (!totals.TryGetValue(item, out int total))
                totals[item] = total = WaterHelper.GetTotalVolume(item);
            return total;
        }
    }

    internal sealed class PartFieldProvider : IFieldProvider
    {
        private const string Prefix = "CURRENT_PART_";
        private readonly Dictionary<string, string> tags = new Dictionary<string, string>();
        public string ProviderId => "part";
        public FieldScope Scope => FieldScope.Item;
        public IReadOnlyList<FieldDefinition> Fields { get; }

        public PartFieldProvider()
        {
            var fields = new List<FieldDefinition>();
            foreach (var liquid in Liquid.Liquids)
            {
                var tag = liquid.currentPart;
                if (tag == null || !tag.StartsWith(Prefix, StringComparison.Ordinal) || tag.Length == Prefix.Length)
                    continue;
                var key = tag.Substring(Prefix.Length);
                if (tags.ContainsKey(key)) continue;
                tags.Add(key, tag);
                fields.Add(new FieldDefinition(key, FieldKind.Part, sortable: true));
            }
            Fields = fields.AsReadOnly();
        }

        public bool Supports(in FieldContext ctx) => ctx.Item != null;

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            value = default;
            var item = ctx.Item;
            if (item == null || item.modifiedState?.dict == null ||
                (!item.IsTag("CHEM_ITEM_TAG") && !item.IsTag("LIQUID_CONTAINER_TAG")) ||
                !tags.TryGetValue(field, out var tag)) return false;
            value = FieldValue.Part(item.ReadTagInt(tag), ctx.Totals?.Get(item) ?? WaterHelper.GetTotalVolume(item));
            return true;
        }
    }
}
