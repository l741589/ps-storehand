using Storehand.Providers;

namespace Storehand.Game
{
    internal static partial class ProviderRuntime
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
                DomainFields.Register(registry);
                bool replay = files?.Count > 0;
                JsonProviders.Load(registry, name =>
                {
                    if (replay) return files[name];
                    var text = ModHelper.ReadModFileText("storehand", "config/providers/" + name + ".json");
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
