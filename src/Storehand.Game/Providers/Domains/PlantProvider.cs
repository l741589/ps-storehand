using System.Collections.Generic;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    internal sealed class PlantProvider : ItemGroupProvider
    {
        public override string ProviderId => "plant";
        protected override string[] SupportedTags { get; } = new[] { "SEED_ITEM_TAG", "PLANT_ID_STRING", "GROWING_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("traits", "traits", i => FieldValue.Reference("traits", i)));

        internal static Provider CreateMapProvider() =>
            new LookupMapProvider<GameItem, TraitEntry>("traits", "enums/plant/trait", TraitEntryProvider.KindId, Trait, TraitKeys);

        private static IEnumerable<string> TraitKeys(GameItem item)
        {
            foreach (var pair in PlantGeneticsHelper.GetTraits(item))
                if (pair.Item2 > 0) yield return pair.Item1.id;
        }

        private static TraitEntry Trait(GameItem item, string key)
        {
            foreach (var pair in PlantGeneticsHelper.GetTraits(item))
                if (pair.Item1.id == key) return new TraitEntry(pair.Item2);
            return null;
        }
    }
}
