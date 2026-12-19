using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    /// <summary>
    /// Dispatch table: (scope, field) -> providers, first successful TryGet wins.
    /// Registration is load-time only; evaluation is read-only and allocation free.
    /// </summary>
    public sealed class FieldRegistry
    {
        private readonly List<IFieldProvider> _providers = new List<IFieldProvider>();
        private readonly Dictionary<string, List<IFieldProvider>> _byScopeField =
            new Dictionary<string, List<IFieldProvider>>();

        public IReadOnlyList<IFieldProvider> Providers
        {
            get { return _providers; }
        }

        private readonly Dictionary<string, FieldDefinition> definitions = new Dictionary<string, FieldDefinition>();
        private readonly Dictionary<IFieldProvider, string> owners = new Dictionary<IFieldProvider, string>();
        private readonly Dictionary<string, string[]> catalogs = new Dictionary<string, string[]>();
        internal IReadOnlyDictionary<string, string[]> Catalogs => catalogs;
        internal string Owner(IFieldProvider provider) => owners[provider];

        public void RegisterCatalog(string owner, string id, IEnumerable<string> keys)
        {
            CheckId(owner);
            CheckId(id);
            string name = owner + "/" + id;
            var ids = keys.ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Length || BuiltinCatalog(name))
                throw new System.ArgumentException("Invalid or duplicate catalog: " + name);
            catalogs.Add(name, ids);
        }

        private static bool BuiltinCatalog(string name) =>
            name == "storehand/itemType" || name == "storehand/itemTag" ||
            name == "storehand/itemFeature" || name == "storehand/contrabandLevel";

        private static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Contains("..") ||
                !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[a-zA-Z0-9_.-]+$"))
                throw new System.ArgumentException(nameof(id));
        }

        public FieldDefinition Definition(FieldScope scope, string name)
        {
            definitions.TryGetValue(Key(scope, name), out var field);
            return field;
        }

        public void Register(IFieldProvider provider) => Register("storehand", provider);

        public void Register(string owner, IFieldProvider provider)
        {
            if (provider == null) return;
            CheckId(owner);
            if (owners.ContainsKey(provider)) throw new System.ArgumentException("Provider already registered");
            if (provider is IFieldProviderV2 typed)
            {
                CheckId(typed.ProviderId);
                var unique = new HashSet<string>();
                foreach (var d in typed.Fields)
                {
                    if (d.ValueCatalog != null && !BuiltinCatalog(d.ValueCatalog) && !catalogs.ContainsKey(d.ValueCatalog))
                        throw new System.ArgumentException("Register catalog first: " + d.ValueCatalog);
                    if (!unique.Add(d.Key) || Has(provider.Scope, owner + ":" + d.Key))
                        throw new System.ArgumentException("Duplicate field " + d.Key);
                }
                if (!unique.SetEquals(provider.Fields))
                    throw new System.ArgumentException("V1 and V2 field keys differ");
                foreach (var d in typed.Fields)
                {
                    if (!Has(provider.Scope, d.Key)) definitions.Add(Key(provider.Scope, d.Key), d);
                    definitions.Add(Key(provider.Scope, owner + ":" + d.Key), d);
                }
            }
            owners.Add(provider, owner);
            _providers.Add(provider);

            foreach (string field in provider.Fields)
            {
                string key = Key(provider.Scope, field);
                List<IFieldProvider> list;
                if (!_byScopeField.TryGetValue(key, out list))
                {
                    list = new List<IFieldProvider>();
                    _byScopeField[key] = list;
                }
                if (!list.Contains(provider)) list.Add(provider);
                string qualified = Key(provider.Scope, owner + ":" + field);
                if (!_byScopeField.TryGetValue(qualified, out var scoped))
                    _byScopeField.Add(qualified, scoped = new List<IFieldProvider>());
                scoped.Add(provider);
            }
        }

        public bool Has(FieldScope scope, string field)
        {
            return _byScopeField.ContainsKey(Key(scope, field));
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            string raw = field == null ? null : field.Substring(field.IndexOf(':') + 1);
            List<IFieldProvider> list;
            if (field != null && _byScopeField.TryGetValue(Key(ctx.Scope, field), out list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    IFieldProvider provider = list[i];
                    if (!provider.Supports(in ctx)) continue;
                    if (Read(provider, in ctx, raw, out value)) return true;
                }
            }

            // Container scope falls back to the item scope: a container is an item too.
            if (ctx.Scope == FieldScope.Container && field != null &&
                _byScopeField.TryGetValue(Key(FieldScope.Item, field), out list))
            {
                FieldContext itemCtx = FieldContext.ForItem(ctx.Container, ctx.Depth);
                for (int i = 0; i < list.Count; i++)
                {
                    IFieldProvider provider = list[i];
                    if (!provider.Supports(in itemCtx)) continue;
                    if (Read(provider, in itemCtx, raw, out value)) return true;
                }
            }

            value = default(FieldValue);
            return false;
        }

        private bool Read(IFieldProvider provider, in FieldContext ctx, string field, out FieldValue value)
        {
            if (!provider.TryGet(in ctx, field, out value)) return false;
            if (provider is IFieldProviderV2)
            {
                var definition = Definition(provider.Scope, owners[provider] + ":" + field);
                if (definition == null || definition.Kind != value.Kind)
                    throw new System.InvalidOperationException("Field kind mismatch: " + field);
            }
            return true;
        }

        public List<string> Candidates(FieldScope scope)
        {
            var result = new List<string>();
            foreach (var pair in _byScopeField)
            {
                if (pair.Key.StartsWith(((int)scope).ToString() + "|"))
                {
                    string field = pair.Key.Substring(pair.Key.IndexOf('|') + 1);
                    if (!field.Contains(":") && !result.Contains(field)) result.Add(field);
                }
            }
            result.Sort(System.StringComparer.Ordinal);
            return result;
        }

        private static string Key(FieldScope scope, string field)
        {
            return ((int)scope).ToString() + "|" + field;
        }
    }
}
