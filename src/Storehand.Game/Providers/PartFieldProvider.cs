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
                fields.Add(new FieldDefinition(key, FieldKind.Part, sortable: true,
                    labelTable: "Mechanic", labelKey: LabelKey(key)));
            }
            Fields = fields.AsReadOnly();
        }

        // Liquid.InitLiquid uses these Mechanic keys instead of the identifier.
        private static string LabelKey(string key)
        {
            switch (key)
            {
                case "MICROBE": return "liquid_microbes";
                case "FAT": return "liquid_fat_oil";
                case "COFFEE_MUSH": return "liquid_coffee_bean_mush";
                case "CONTRACEPTIVE": return "liquid_contraceptive_hormones";
                case "METHYLOL": return "liquid_n_methylol_base";
                case "DEBRIS": return "liquid_insoluble_debris";
                case "BLACK_POWDER": return "liquid_gunpowder";
                default: return "liquid_" + key.ToLowerInvariant();
            }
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
