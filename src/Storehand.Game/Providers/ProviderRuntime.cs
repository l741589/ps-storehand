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
            registry.Register(new ContainerFieldProvider());
            registry.Register(new LiquidFieldProvider());
            registry.Register(new ItemLiquidFieldProvider());
            return registry;
        }
    }
}
