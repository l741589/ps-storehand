using Storehand.Core.Fields;
using Storehand.Game;

namespace Storehand.Providers
{
    internal static class GeneNumberReader
    {
        internal static System.Func<GameItem, FieldValue?> Create(string tagKey, string geneID)
        {
            return item =>
            {
                var tag = ItemQuery.Lookup(item, tagKey);
                if (tag?.valueEnabled != true) return null;
                double raw = tag.valueFloat;
                if (double.IsNaN(raw) || double.IsInfinity(raw)) return null;

                GeneRule rule = null;
                var speciesTag = ItemQuery.Lookup(item, "ANIMAL_SPECIES_TAG");
                AnimalSpecies species;
                string speciesID = speciesTag?.valueEnabled == true ? speciesTag.valueString : null;
                float baseValue;
                bool higherIsBetter;
                if (!string.IsNullOrEmpty(speciesID) &&
                    AnimalSpecies.All != null &&
                    AnimalSpecies.All.TryGetValue(speciesID, out species) &&
                    species?.geneticBaseValues != null &&
                    species.geneticBaseValues.TryGetValue(geneID, out baseValue) &&
                    !float.IsNaN(baseValue) && !float.IsInfinity(baseValue) && baseValue > 0 &&
                    HusbandryHelper.StatHigherIsBetter != null &&
                    HusbandryHelper.StatHigherIsBetter.TryGetValue(geneID, out higherIsBetter))
                {
                    rule = new GeneRule(baseValue, higherIsBetter);
                }
                return FieldValue.GeneNumber(raw, rule);
            };
        }
    }
}
