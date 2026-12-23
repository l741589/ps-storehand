using Storehand.Providers;

namespace Storehand.Game
{
    internal static partial class FieldRegistryFactory
    {
        // Shared fixture for tests that construct a binder and an executor separately.
        internal static FieldRegistry Registry => Fixture.Instance;
        private static class Fixture
        {
            internal static readonly FieldRegistry Instance = Build();
        }
    }
}
