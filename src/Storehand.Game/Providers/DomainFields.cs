using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Game;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal static class DomainFields
    {
        private static FieldDefinition Read(string name, string kind, Func<GameItem, FieldValue?> read,
            string catalog = null) => new FieldDefinition(name, kind, valueCatalog: catalog,
                read: (v, _) => read((GameItem)v.Receiver));

        internal static void Register(FieldRegistry registry)
        {
            registry.RegisterCatalog("animal", "status", new[] { "dead", "diseased", "pregnant" });
            registry.RegisterCatalog("animal", "sex", new[] { "MALE", "FEMALE" });
            registry.RegisterCatalog("gunmod", "slot", new[] { "rail", "underbarrel", "barrel", "magazine", "stock", "special" });
            registry.RegisterCatalog("module", "effect", new[] {
                "MODULE_EFFECT_PREMIUM", "MODULE_EFFECT_INFERIOR", "MODULE_EFFECT_RECEIVER",
                "MODULE_EFFECT_TOP_MOUNT", "MODULE_EFFECT_SIDE_MOUNT", "MODULE_EFFECT_OVERVOLTED",
                "MODULE_EFFECT_DEGRADING", "MODULE_EFFECT_LEARNING_ALGORITHM",
                "MODULE_EFFECT_NEGATIVE_FEEDBACK", "NODE_EFFECT_SUPPORT" });
            registry.RegisterCatalog("plant", "trait", PlantTraitRegistry.All.Select(t => t.id));
            registry.RegisterCatalog("fish", "stage", new[] { "Roe", "Fry", "Juvenile", "Adolescent", "Adult", "Elder" });
            registry.Register(new ItemGroup("fish", new[] { "FISH_ITEM_TAG", "FISH_ROE_TAG", "FISH_FRY_TAG" },
                Read("stage", FieldKind.String, i => AquacultureHelper.GetSpecies(i) == null ? (FieldValue?)null
                    : FieldValue.String(AquacultureHelper.GetStage(i).ToString()), "fish/stage"),
                Read("weight", FieldKind.Int, i => AquacultureHelper.GetSpecies(i) == null ? (FieldValue?)null
                    : FieldValue.Int(AquacultureHelper.GetWeightGrams(i)))));
            registry.Register(new ItemGroup("wine", new[] { "WINE_CONTAINER_TAG" },
                Read("fermentation_remaining", FieldKind.Int, Remaining),
                Read("finished", FieldKind.Bool, i => FieldValue.Bool(WineHelper.IsFinishedWine(i))),
                Read("quality_tier", FieldKind.Int, i => Enabled(i, "WINE_SCORE_INT")
                    ? FieldValue.Int(WineHelper.GetWineQualityTier(i)) : (FieldValue?)null),
                Read("counterfeit", FieldKind.Bool, i => WineKnown(i)
                    ? FieldValue.Bool(Enabled(i, "WINE_COUNTERFEIT_TAG")) : (FieldValue?)null),
                Read("extract_per_mille", FieldKind.Int, i => WineKnown(i)
                    ? FieldValue.Int(WineHelper.GetWineExtractPerMille(i)) : (FieldValue?)null),
                Read("contaminant_per_mille", FieldKind.Int, i => WineKnown(i)
                    ? FieldValue.Int(WineHelper.GetWineContaminantPerMille(i)) : (FieldValue?)null)));
            registry.Register(new ItemGroup("food", new[] { "amenities_type" },
                Amenity("nutrition", "amenities_nutrition"), Amenity("hygiene", "amenities_hygene"),
                Amenity("wellbeing", "amenities_wellbeing")));
            // The injector UI shows six appearance slots directly. The label is
            // available only after discovery of the authenticity feature.
            registry.Register(new ItemGroup("chem", new[] { "INS_INJECTOR_TAG" },
                Read("injector_label", FieldKind.Int, i => Exposed(i, "CATEGORY_GENUINE_INJECTOR") &&
                    Enabled(i, "INJECTOR_LABEL") ? FieldValue.Int(Lookup(i, "INJECTOR_LABEL").valueInt) : (FieldValue?)null)));
            registry.Register(new ItemGroup("document", new[] { "PERMIT_ITEM_TAG" },
                Read("permit_tags", FieldKind.Set, Permits)));
            registry.Register(new ItemGroup("ingot", new[] { "INGOT_PURITY_TAG" },
                Read("purity", FieldKind.String, i => Purity(i) is string id ? FieldValue.String(id) : (FieldValue?)null),
                Read("purity_tier", FieldKind.Int, i => Purity(i) is string id &&
                    IngotPurityHelper.ingotPurities.TryGetValue(id, out var data)
                    ? FieldValue.Int(data.PurityLevel) : (FieldValue?)null),
                Read("inconclusive", FieldKind.Bool, i => Exposed(i, "INGOT_PURITY_INCONCLUSIVE")
                    ? FieldValue.Bool(true) : Purity(i) != null ? FieldValue.Bool(false) : (FieldValue?)null)));

            registry.RegisterKind(new DomainMap("traits", "plant/trait", Trait));
            registry.RegisterKind(new DomainMap("ingredients", "item", Ingredient));
            registry.RegisterKind(new EntryProvider("traits", "rank"));
            registry.RegisterKind(new EntryProvider("ingredients", "count"));
            registry.Register(new ItemGroup("plant", new[] { "SEED_ITEM_TAG", "PLANT_ID_STRING", "GROWING_TAG" },
                Read("traits", "traits", i => FieldValue.Reference("traits", i))));
            registry.Register(new ItemGroup("recipe", new[] { "PRINTER_CHIP_TAG" },
                Read("ingredients", "ingredients", i => FieldValue.Reference("ingredients", i)),
                Read("required_machines", FieldKind.Set, i => SetProvider.Create(
                    MachineProgressHelper.GetRequiredMachineTags(i).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToArray()))));
        }

        private static bool Exposed(GameItem item, string id) =>
            item.itemFeatures?.Any(f => f != null && f.identifier == id && Visible(item, f) && f.IsExposed()) == true;

        private static string Purity(GameItem item) => Exposed(item, "INGOT_PURITY_TAG")
            && !Exposed(item, "INGOT_PURITY_INCONCLUSIVE") ? IngotPurityHelper.GetPurity(item) : null;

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

        private static FieldDefinition Amenity(string name, string category) =>
            Read(name, FieldKind.Int, i => Lookup(i, "amenities_type")?.valueString == category &&
                Enabled(i, "amenities") && Enabled(i, "amenities_use")
                ? FieldValue.Int(AmenitiesManager.GetAmenitiesItemValue(i)) : (FieldValue?)null);

        private static int Count(GameItem item, string tag)
        {
            var state = item.modifiedState ?? item.state;
            return Enabled(item, tag) ? Math.Min(state.dict.Count, Lookup(item, tag).valueInt) : 0;
        }

        private static FieldValue? Permits(GameItem item)
        {
            var ids = new HashSet<string>();
            int n = Count(item, "PERMIT_ITEM_COUNT");
            for (int i = 1; i <= n; i++)
            {
                var tag = Lookup(item, "PERMIT_ITEM_TAG" + i);
                if (tag?.valueEnabled == true && !string.IsNullOrWhiteSpace(tag.valueString)) ids.Add(tag.valueString);
            }
            return SetProvider.Create(ids);
        }

        private sealed class Entry
        {
            public int? Value;
            public bool? Uses;
        }

        private static Entry Trait(GameItem item, string key)
        {
            foreach (var pair in PlantGeneticsHelper.GetTraits(item))
                if (pair.Item1.id == key) return new Entry { Value = pair.Item2 };
            return null;
        }

        private static Entry Ingredient(GameItem item, string key)
        {
            if (!Enabled(item, "PROGRESS_ITEM_USE_ADDITIONAL_ITEMS")) return null;
            Entry result = null;
            int n = Count(item, "REQUIRED_ITEM_TYPE_COUNT_TAG");
            for (int i = 0; i < n; i++)
            {
                var id = Lookup(item, "REQUIRED_ITEM_ID_" + i);
                if (id?.valueEnabled != true || id.valueString != key) continue;
                var count = Lookup(item, "REQUIRED_ITEM_COUNT_" + i);
                if (count?.valueEnabled != true || count.valueInt <= 0) continue;
                bool uses = Enabled(item, "REQUIRED_ITEM_IN_USES_" + i);
                if (result == null) result = new Entry { Value = 0, Uses = uses };
                if (result.Uses != uses) return new Entry();
                if (result.Value is int prior)
                    result.Value = prior > int.MaxValue - count.valueInt ? (int?)null : prior + count.valueInt;
            }
            return result;
        }

        private sealed class DomainMap : Provider, IMembership
        {
            public override string Kind { get; }
            public override string KeyCatalog { get; }
            private readonly Func<GameItem, string, Entry> find;
            public DomainMap(string kind, string catalog, Func<GameItem, string, Entry> find)
            {
                Kind = kind;
                KeyCatalog = catalog;
                this.find = find;
            }

            public Func<FieldValue, string, bool> Has
            {
                get
                {
                    var lookup = find;
                    return (v, key) => lookup((GameItem)v.Receiver, key) != null;
                }
            }

            public override BoundMember Get(string key)
            {
                var lookup = find;
                string entry = Kind + "_entry";
                return new BoundMember(entry, (v, _) => lookup((GameItem)v.Receiver, key) is Entry e
                    ? FieldValue.Reference(entry, e) : (FieldValue?)null);
            }
        }

        private sealed class EntryProvider : Provider<Entry>
        {
            public override string Kind { get; }
            private readonly string member;
            public EntryProvider(string map, string member)
            {
                Kind = map + "_entry";
                this.member = member;
            }
            protected override Func<Entry, Number?> ReadNumber => e => e.Value is int n ? new Number(n) : (Number?)null;
            public override BoundMember Get(string key)
            {
                if (key == member) return Member(FieldKind.Int, e => e.Value is int n ? FieldValue.Int(n) : (FieldValue?)null);
                if (member == "count" && key == "in_uses")
                    return Member(FieldKind.Bool, e => e.Uses is bool uses ? FieldValue.Bool(uses) : (FieldValue?)null);
                return null;
            }
        }
    }
}
