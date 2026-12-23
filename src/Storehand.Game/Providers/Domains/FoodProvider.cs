using System.Collections.Generic;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class FoodProvider : ItemGroupProvider
    {
        public override string ProviderId => "food";
        protected override string[] SupportedTags { get; } = new[] { "amenities_type" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Amenity("nutrition", "amenities_nutrition"),
            Amenity("hygiene", "amenities_hygene"),
            Amenity("wellbeing", "amenities_wellbeing"));

        private static FieldDefinition Amenity(string name, string category) =>
            Read(name, FieldKind.Int, i => Lookup(i, "amenities_type")?.valueString == category &&
                Enabled(i, "amenities") && Enabled(i, "amenities_use")
                ? FieldValue.Int(AmenitiesManager.GetAmenitiesItemValue(i)) : (FieldValue?)null);
    }
}
