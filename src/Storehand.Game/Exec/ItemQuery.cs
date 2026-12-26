using System;
using System.Linq;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Scripts;
using Storehand.Providers;

namespace Storehand.Game
{
    internal static class ItemQuery
    {
        // Each entry retains its receiver until the terminal projection. A feature
        // category can expose several conditions, so selecting the first would lose data.
        internal static IEnumerable<Provider> Kinds()
        {
            yield return new TagMapProvider();
            yield return new FeatureMapProvider();
            yield return new TagEntryProvider();
            yield return new TagSlotProvider();
            yield return new FeatureEntryProvider();
            yield return new ConditionProvider();
        }

        private abstract class MapProvider : Provider, IMembership, ISequenceProvider
        {
            public string ElementKind => FieldKind.String;
            public abstract Func<FieldValue, IEnumerable<FieldValue>> Enumerate { get; }
            public abstract Func<FieldValue, string, bool> Has { get; }
            public abstract override BoundMember Get(string key);
        }

        internal static TagState Lookup(GameItem item, string key)
        {
            var state = item.modifiedState ?? item.state;
            return state?.dict != null && state.dict.TryGetValue(key, out var tag) ? tag : null;
        }

        internal static bool Enabled(GameItem item, string key) => Lookup(item, key)?.valueEnabled == true;

        internal static bool Exposed(GameItem item, string id) =>
            item.itemFeatures?.Any(f => f != null && f.identifier == id && Visible(item, f) && f.IsExposed()) == true;

        internal static int TagCount(GameItem item, string tag)
        {
            var state = item.modifiedState ?? item.state;
            return Enabled(item, tag) ? Math.Min(state.dict.Count, Lookup(item, tag).valueInt) : 0;
        }

        private sealed class TagMapProvider : MapProvider
        {
            public override string Kind => FieldKind.TagMap;
            public override string KeyCatalog => "items/tag";
            public override Func<FieldValue, IEnumerable<FieldValue>> Enumerate => Tags;
            private static IEnumerable<FieldValue> Tags(FieldValue value)
            {
                var item = (GameItem)value.Receiver;
                var state = item.modifiedState ?? item.state;
                if (state?.dict == null) yield break;
                foreach (var key in state.dict.Keys)
                    if (Enabled(item, key)) yield return FieldValue.String(key);
            }

            public override Func<FieldValue, string, bool> Has => (root, key) =>
                Enabled((GameItem)root.Receiver, key);

            public override BoundMember Get(string key) =>
                new BoundMember(TagEntry, (root, _) =>
                {
                    var tag = Lookup((GameItem)root.Receiver, key);
                    if (tag == null) return null;
                    return FieldValue.Reference(TagEntry, tag);
                });
        }

        private sealed class FeatureMapProvider : MapProvider, IProjection
        {
            public override string Kind => FieldKind.FeatureMap;
            public override string KeyCatalog => "items/featureCategory";
            public override Func<FieldValue, IEnumerable<FieldValue>> Enumerate => Categories;
            private static IEnumerable<FieldValue> Categories(FieldValue value)
            {
                var item = (GameItem)value.Receiver;
                if (item.itemFeatures == null) yield break;
                var seen = new HashSet<string>();
                foreach (var feature in item.itemFeatures)
                    if (Visible(item, feature) && seen.Add(feature.category)) yield return FieldValue.String(feature.category);
            }

            public override Func<FieldValue, string, bool> Has => HasFeature;

            private static bool HasFeature(FieldValue root, string key)
            {
                var item = (GameItem)root.Receiver;
                if (item.itemFeatures == null) return false;
                foreach (var f in item.itemFeatures)
                    if (f != null && f.category == key && Visible(item, f)) return true;
                return false;
            }

            public override BoundMember Get(string key) => Forward(FeatureEntry);
            public Func<FieldValue, ProjectionKey, IEnumerable<FieldValue>> Project => Features;
        }

        private const string TagEntry = "tag_entry", FeatureEntry = "feature_entry";
        private const string TagSlot = "tag_slot", Condition = "feature_condition";

        // The terminal projection uses the resolved key and member stored on the path.
        private static BoundMember Forward(string kind) =>
            new BoundMember(kind, (value, _) => FieldValue.Reference(kind, value.Receiver));

        private class TagSlotProvider : Provider, IProjection
        {
            public override string Kind => TagSlot;
            public Func<FieldValue, ProjectionKey, IEnumerable<FieldValue>> Project => (value, path) =>
                TagValues((TagState)value.Receiver, path.Member);
        }

        private sealed class TagEntryProvider : TagSlotProvider
        {
            public override string Kind => TagEntry;
            public override BoundMember Get(string member)
            {
                switch (member)
                {
                    case "valueBool": case "valueEnabled": case "valueString":
                    case "valueInt": case "valueLong": case "valueFloat": case "valueDouble":
                        return Forward(TagSlot);
                    default: return null;
                }
            }
        }

        private static IEnumerable<FieldValue> Features(FieldValue value, ProjectionKey path)
        {
            var item = (GameItem)value.Receiver;
            return FeatureValues(item, path, item.itemFeatures);
        }

        private class ConditionProvider : Provider, IProjection
        {
            public override string Kind => Condition;
            public Func<FieldValue, ProjectionKey, IEnumerable<FieldValue>> Project => Features;
        }

        private sealed class FeatureEntryProvider : ConditionProvider
        {
            public override string Kind => FeatureEntry;
            public override BoundMember Get(string member)
            {
                switch (member)
                {
                    case "identifier": case "display": case "modValue": case "modValueDisplay":
                    case "customValue": case "compareValue":
                        return Forward(Condition);
                    default: return null;
                }
            }
        }

        internal static bool Visible(GameItem item, ItemFeature f)
        {
            if (f == null || f.isDisabled || string.IsNullOrEmpty(f.category)) return false;
            if (f.category == "CATEGORY_WATER_PURITY" && item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.IsEmpty(item))
                return false;
            if (f.useCondition && f.GetCurrentItemCondition() == null) return false;
            return f.IsExposed() || !f.GetPublicHidden();
        }

        internal static IEnumerable<FieldValue> TagValues(TagState t, string member)
        {
            if (t == null) yield break;
            string text = t.valueString ?? "";
            switch (member)
            {
                case "valueEnabled": yield return FieldValue.Bool(t.valueEnabled); yield break;
                case "valueInt": yield return FieldValue.Int(t.valueInt); yield break;
                case "valueLong": yield return FieldValue.Long(t.valueLong); yield break;
                case "valueFloat": yield return FieldValue.Float(t.valueFloat); yield break;
                case "valueDouble": yield return FieldValue.Float(t.valueDouble); yield break;
                case "valueBool": yield return FieldValue.Bool(t.valueBool); yield break;
                case "valueString": yield return FieldValue.String(text); yield break;
            }
            if (!t.valueEnabled || member != null) yield break;
            // Decide defaults across all six slots before filtering by literal type.
            bool empty = t.valueInt == 0 && t.valueLong == 0 && t.valueDouble == 0 && t.valueFloat == 0 &&
                !t.valueBool && text.Length == 0;
            if (empty || t.valueInt != 0) yield return FieldValue.Int(t.valueInt);
            if (t.valueLong != 0) yield return FieldValue.Long(t.valueLong);
            if (t.valueFloat != 0) yield return FieldValue.Float(t.valueFloat);
            if (t.valueDouble != 0) yield return FieldValue.Float(t.valueDouble);
            if (empty || t.valueBool) yield return FieldValue.Bool(t.valueBool);
            if (empty || text.Length != 0) yield return FieldValue.String(text);
        }

        internal static string ConditionId(ScriptLanguage language, ItemCondition condition)
        {
            if (condition.category != "CATEGORY_WATER_PURITY") return condition.identifier;
            string value = condition.customValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Storehand.Scripts.ScriptTranslations.WaterIds.TryGetValue(value, out var id) ? id : condition.identifier;
        }

        internal static IEnumerable<FieldValue> FeatureValues(GameItem item, ProjectionKey path, IEnumerable<ItemFeature> features)
        {
            if (features == null) yield break;
            foreach (var f in features)
            {
                if (!Visible(item, f)) continue;
                if (path.Key == null ? !LabelerHelper.IsEditableLabelFeature(f) : path.Key != f.category) continue;
                if (!f.useCondition)
                {
                    if (path.Member == null)
                        yield return FieldValue.String(f.GetBaseCurrentDisplay());
                    continue;
                }
                var c = f.GetCurrentItemCondition();
                string id = ConditionId(path.Language, c);
                string domain = "items/condition/" + f.category;
                switch (path.Member)
                {
                    case "modValue": yield return FieldValue.Int(c.modValue); break;
                    case "modValueDisplay": yield return FieldValue.Int(c.modValueDisplay); break;
                    case "customValue": yield return FieldValue.Int(c.customValue); break;
                    case "compareValue": yield return FieldValue.Int(c.compareValue); break;
                    case "identifier": yield return FieldValue.String(c.identifier); break;
                    default:
                        if (path.Member == null)
                        {
                            yield return FieldValue.String(id);
                            if (id != c.identifier) yield return FieldValue.String(c.identifier);
                        }
                        foreach (string label in path.Language.Labels(domain, id))
                            yield return FieldValue.String(label);
                        yield return FieldValue.String(c.display);
                        break;
                }
            }
        }
    }

}
