using Storehand.Providers;

namespace Storehand.Game
{
    internal static class LegacyFieldRegistryFactory
    {
        public static readonly LegacyFieldRegistry Registry = Build();

        private static LegacyFieldRegistry Build()
        {
            var registry = new LegacyFieldRegistry();
            registry.RegisterKind(new LegacyWorldFieldProvider());
            registry.RegisterKind(new LegacyItemFieldProvider());
            registry.RegisterKind(new LegacyInventoryFieldProvider());
            registry.Register(new LegacyPartFieldProvider());
            return registry;
        }
    }
}
