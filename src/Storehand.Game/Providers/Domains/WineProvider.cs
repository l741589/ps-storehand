using System;
using System.Collections.Generic;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class WineProvider : ItemGroupProvider
    {
        public override string ProviderId => "wine";
        protected override string[] SupportedTags { get; } = new[] { "WINE_CONTAINER_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("fermentation_remaining", FieldKind.Int, Remaining),
            Read("finished", FieldKind.Bool, item => FieldValue.Bool(WineHelper.IsFinishedWine(item))),
            Read("quality_tier", FieldKind.Int, ReadQualityTier),
            Identified("counterfeit", FieldKind.Bool, item => FieldValue.Bool(Enabled(item, "WINE_COUNTERFEIT_TAG"))),
            Identified("extract_per_mille", FieldKind.Int, item => FieldValue.Int(WineHelper.GetWineExtractPerMille(item))),
            Identified("contaminant_per_mille", FieldKind.Int, item => FieldValue.Int(WineHelper.GetWineContaminantPerMille(item))));

        private static FieldDefinition Identified(string key, string kind, Func<GameItem, FieldValue> read) =>
            Read(key, kind, item => WineKnown(item) ? read(item) : (FieldValue?)null);

        private static FieldValue? ReadQualityTier(GameItem item)
        {
            if (!Enabled(item, "WINE_SCORE_INT")) return null;
            return FieldValue.Int(WineHelper.GetWineQualityTier(item));
        }

        private static bool WineKnown(GameItem item) => WineHelper.IsFinishedWine(item) &&
            (Exposed(item, "CATEGORY_WINE_QUALITY") ||
                (!GeneralHelper.HasCustomName(item) && Enabled(item, "ENDANGERMENT_ITEM_TAG") &&
                    item.GetDisplayName(true) == LocHelper.GetLocalizedItem("item_wine_gloomberry_name")));

        private static FieldValue? Remaining(GameItem item)
        {
            if (!Enabled(item, "WINE_CONTAINER_STATE") || Lookup(item, "WINE_CONTAINER_STATE").valueInt != 1 ||
                !Enabled(item, "FERMENTATION_TIME_REMAINING_INT")) return null;
            long days = Lookup(item, "FERMENTATION_TIME_REMAINING_INT").valueInt;
            int power = Enabled(item, "WINE_YEAST_POWER_INT") ? Math.Max(1, Lookup(item, "WINE_YEAST_POWER_INT").valueInt) : 1;
            return FieldValue.Int((days + power - 1) / power);
        }
    }
}
