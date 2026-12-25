using System.Linq;
using Storehand.Providers;
using Storehand.Scripts;

namespace Storehand.Game
{
    internal static partial class FieldRegistryFactory
    {
        // A published generation retains configuration text only. Menu lookups
        // recreate the same definitions without keeping the compiler alive.
        internal sealed class Snapshot
        {
            internal readonly System.Collections.Generic.Dictionary<string, string> Files =
                new System.Collections.Generic.Dictionary<string, string>();
            internal bool Rejected;
        }

        internal static FieldRegistry Build(Snapshot snapshot = null, System.Action<System.Exception> report = null)
        {
            var registry = Builtins();
            if (snapshot?.Rejected == true) return registry;
            var files = snapshot?.Files;
            try
            {
                ScriptTranslations.Resources.RegisterEnums(registry.RegisterCatalog, source =>
                    source == "plantTraits" ? PlantTraitRegistry.All.Select(t => t.id) : null);
                // Registration order breaks ties between applicable bare names.
                registry.Register(new FishProvider());
                registry.Register(new WineProvider());
                registry.Register(new FoodProvider());
                registry.Register(new ChemProvider());
                registry.Register(new DocumentProvider());
                registry.Register(new IngotProvider());
                registry.RegisterKind(PlantProvider.CreateMapProvider());
                registry.RegisterKind(RecipeProvider.CreateMapProvider());
                registry.RegisterKind(new TraitEntryProvider());
                registry.RegisterKind(new IngredientEntryProvider());
                registry.Register(new PlantProvider());
                registry.Register(new RecipeProvider());
                bool replay = files?.Count > 0;
                JsonProviderFactory.Load(registry, name =>
                {
                    if (replay) return files[name];
                    var text = ModHelper.ReadModFileText("storehand", "config/" + name + ".json");
                    files?.Add(name, text);
                    return text;
                });
                return registry;
            }
            catch (System.Exception ex)
            {
                if (snapshot != null) snapshot.Rejected = true;
                if (report == null) ShLog.Error("Item providers rejected", ex);
                else report(ex);
                return Builtins();
            }
        }

        private static FieldRegistry Builtins()
        {
            var registry = new FieldRegistry();
            registry.RegisterKind(new WorldFieldProvider());
            registry.RegisterKind(new ItemFieldProvider());
            registry.RegisterKind(new InventoryFieldProvider());
            registry.Register(new PartFieldProvider());
            return registry;
        }
    }
}
