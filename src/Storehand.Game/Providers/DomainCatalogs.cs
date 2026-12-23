using System.Linq;
using Storehand.Scripts;

namespace Storehand.Providers
{
    internal static class DomainCatalogs
    {
        internal static void Register(FieldRegistry registry)
        {
            registry.RegisterCatalog("animal", "species", ScriptTranslations.CatalogIds("animal.species"));
            registry.RegisterCatalog("fish", "species", ScriptTranslations.CatalogIds("fish.species"));
            registry.RegisterCatalog("item", "manufacturer", ScriptTranslations.CatalogIds("item.manufacturer"));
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
        }
    }
}
