using Storehand.Providers;

namespace Storehand.Game
{
    internal static class ProviderRuntime
    {
        public static readonly FieldRegistry Registry = Build();

        private static FieldRegistry Build()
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
