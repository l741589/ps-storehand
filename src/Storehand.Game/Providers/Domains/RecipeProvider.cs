using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class RecipeProvider : ItemGroupProvider
    {
        public override string ProviderId => "recipe";
        protected override string[] SupportedTags { get; } = new[] { "PRINTER_CHIP_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("ingredients", "ingredients", item => FieldValue.Reference("ingredients", item)),
            Read("required_machines", FieldKind.Set, ReadRequiredMachines));

        private static FieldValue? ReadRequiredMachines(GameItem item)
        {
            var ids = MachineProgressHelper.GetRequiredMachineTags(item)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToArray();
            return SetProvider.Create(ids);
        }

        internal static Provider CreateMapProvider() =>
            new LookupMapProvider<GameItem, IngredientEntry>("ingredients", "item", IngredientEntryProvider.KindId, Ingredient);

        private static IngredientEntry Ingredient(GameItem item, string key)
        {
            if (!Enabled(item, "PROGRESS_ITEM_USE_ADDITIONAL_ITEMS")) return null;
            IngredientEntry result = null;
            int n = TagCount(item, "REQUIRED_ITEM_TYPE_COUNT_TAG");
            for (int i = 0; i < n; i++)
            {
                var id = Lookup(item, "REQUIRED_ITEM_ID_" + i);
                if (id?.valueEnabled != true || id.valueString != key) continue;
                var count = Lookup(item, "REQUIRED_ITEM_COUNT_" + i);
                if (count?.valueEnabled != true || count.valueInt <= 0) continue;
                bool uses = Enabled(item, "REQUIRED_ITEM_IN_USES_" + i);
                if (result == null) result = new IngredientEntry { Count = 0, InUses = uses };
                if (result.InUses != uses) return new IngredientEntry();
                if (result.Count is int prior)
                    result.Count = prior > int.MaxValue - count.valueInt ? (int?)null : prior + count.valueInt;
            }
            return result;
        }
    }
}
