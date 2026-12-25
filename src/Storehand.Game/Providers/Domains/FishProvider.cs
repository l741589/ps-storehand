using System.Collections.Generic;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    internal sealed class FishProvider : ItemGroupProvider
    {
        public override string ProviderId => "fish";
        protected override string[] SupportedTags { get; } = new[] { "FISH_ITEM_TAG", "FISH_ROE_TAG", "FISH_FRY_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("stage", FieldKind.String, ReadStage, "enums/fish/stage"),
            Read("weight", FieldKind.Int, ReadWeight));

        private static FieldValue? ReadStage(GameItem item)
        {
            if (AquacultureHelper.GetSpecies(item) == null) return null;
            return FieldValue.String(AquacultureHelper.GetStage(item).ToString());
        }

        private static FieldValue? ReadWeight(GameItem item)
        {
            if (AquacultureHelper.GetSpecies(item) == null) return null;
            return FieldValue.Int(AquacultureHelper.GetWeightGrams(item));
        }
    }
}
