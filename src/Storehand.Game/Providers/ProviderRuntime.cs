using Storehand.Providers;

namespace Storehand.Game
{
    internal static class ProviderRuntime
    {
        public static readonly FieldRegistry Registry = Build();

        private static FieldRegistry Build()
        {
            var registry = new FieldRegistry();
            registry.Register(new WorldFieldProvider());
            registry.Register(new ItemFieldProvider());
            registry.Register(new InventoryFieldProvider());
            registry.Register("part", new PartFieldProvider());
            return registry;
        }
    }
}
