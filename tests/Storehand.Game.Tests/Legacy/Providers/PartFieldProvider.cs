using System;
using System.Collections.Generic;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    // Owned by a single candidate collection and its sort. Never retained across actions.
    internal sealed class LegacyPartTotals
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

    internal sealed class LegacyPartFieldProvider : LegacyProvider<GameItem>
    {
        private const string Prefix = "CURRENT_PART_";
        private readonly Dictionary<string, string> tags = new Dictionary<string, string>();
        public override string ProviderId => "part";
        public override string Kind => FieldKind.Item;
        public override IReadOnlyList<FieldDefinition> Fields { get; }

        public LegacyPartFieldProvider()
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
                fields.Add(new FieldDefinition(key, FieldKind.Percent, sortable: true));
            }
            Fields = fields.AsReadOnly();
        }

        protected override System.Func<GameItem, FieldContext, bool> SupportsReceiver => (item, context) =>
            item.modifiedState?.dict != null && (item.IsTag("CHEM_ITEM_TAG") || item.IsTag("LIQUID_CONTAINER_TAG"));

        protected override bool TryGet(GameItem item, in FieldContext ctx, string field, out FieldValue value)
        {
            value = default;
            if (!tags.TryGetValue(field, out var tag)) return false;
            value = PercentProvider.Create(item.ReadTagInt(tag), (ctx.Cache as LegacyPartTotals)?.Get(item) ?? WaterHelper.GetTotalVolume(item));
            return true;
        }
    }
}
