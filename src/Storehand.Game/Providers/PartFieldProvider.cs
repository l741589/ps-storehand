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

    internal sealed class PartFieldProvider : Provider<GameItem>
    {
        private const string Prefix = "CURRENT_PART_";
        public override string ProviderId => "part";
        public override string Kind => FieldKind.Item;
        public override IReadOnlyList<FieldDefinition> Fields { get; }

        public PartFieldProvider()
        {
            var keys = new HashSet<string>();
            var fields = new List<FieldDefinition>();
            foreach (var liquid in Liquid.Liquids)
            {
                var tag = liquid.currentPart;
                if (tag == null || !tag.StartsWith(Prefix, StringComparison.Ordinal) || tag.Length == Prefix.Length)
                    continue;
                var key = tag.Substring(Prefix.Length);
                if (!keys.Add(key)) continue;
                fields.Add(Field(key, FieldKind.Percent, (item, ctx) =>
                    PercentProvider.Create(item.ReadTagInt(tag),
                        (ctx.Cache as PartTotals)?.Get(item) ?? WaterHelper.GetTotalVolume(item))));
            }
            Fields = fields.AsReadOnly();
        }

        protected override System.Func<GameItem, FieldContext, bool> SupportsReceiver => (item, context) =>
            item.modifiedState?.dict != null && (item.IsTag("CHEM_ITEM_TAG") || item.IsTag("LIQUID_CONTAINER_TAG"));
    }
}
