using Storehand.Providers;

namespace Storehand.Game
{
    internal static class ProviderRuntime
    {
#if STOREHAND_DEV_BUILD
        // Shared fixture for tests that construct a binder and an executor separately.
        internal static FieldRegistry Registry => Fixture.Instance;
        private static class Fixture
        {
            internal static readonly FieldRegistry Instance = Build();
        }
#endif
        internal static FieldRegistry Build()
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
