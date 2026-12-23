using System.Collections.Generic;
using Storehand.Core.Fields;
using static Storehand.Game.ItemQuery;

namespace Storehand.Providers
{
    internal sealed class ChemProvider : ItemGroupProvider
    {
        public override string ProviderId => "chem";
        protected override string[] SupportedTags { get; } = new[] { "INS_INJECTOR_TAG" };

        public override IReadOnlyList<FieldDefinition> Fields { get; } = DefineFields(
            Read("injector_label", FieldKind.Int, ReadInjectorLabel));

        private static FieldValue? ReadInjectorLabel(GameItem item)
        {
            if (!Exposed(item, "CATEGORY_GENUINE_INJECTOR")) return null;
            var label = Lookup(item, "INJECTOR_LABEL");
            if (label?.valueEnabled != true) return null;
            return FieldValue.Int(label.valueInt);
        }
    }
}
