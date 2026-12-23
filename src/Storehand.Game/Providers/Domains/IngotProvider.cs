using System.Collections.Generic;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class IngotProvider : ItemGroupProvider
    {
        public override string ProviderId => "ingot";
        protected override string[] SupportedTags { get; } = new[] { "INGOT_PURITY_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("purity", FieldKind.String, ReadPurity),
            Read("purity_tier", FieldKind.Int, ReadPurityTier),
            Read("inconclusive", FieldKind.Bool, ReadInconclusive));

        private static FieldValue? ReadPurity(GameItem item)
        {
            var id = Purity(item);
            if (id == null) return null;
            return FieldValue.String(id);
        }

        private static FieldValue? ReadPurityTier(GameItem item)
        {
            var id = Purity(item);
            if (id == null || !IngotPurityHelper.ingotPurities.TryGetValue(id, out var data)) return null;
            return FieldValue.Int(data.PurityLevel);
        }

        private static FieldValue? ReadInconclusive(GameItem item)
        {
            if (Exposed(item, "INGOT_PURITY_INCONCLUSIVE")) return FieldValue.Bool(true);
            if (Purity(item) == null) return null;
            return FieldValue.Bool(false);
        }

        private static string Purity(GameItem item) => Exposed(item, "INGOT_PURITY_TAG")
            && !Exposed(item, "INGOT_PURITY_INCONCLUSIVE") ? IngotPurityHelper.GetPurity(item) : null;
    }
}
