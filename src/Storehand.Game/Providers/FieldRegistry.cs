using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    /// <summary>
    /// Dispatch table: (scope, field) -> provider. The first declaration owns the bare name.
    /// Registration is load-time only; evaluation is read-only and allocation free.
    /// </summary>
    public sealed class FieldRegistry
    {
        private readonly List<IFieldProvider> _providers = new List<IFieldProvider>();
        private readonly Dictionary<string, IFieldProvider> _byScopeField =
            new Dictionary<string, IFieldProvider>();

        public IReadOnlyList<IFieldProvider> Providers
        {
            get { return _providers; }
        }

        private readonly Dictionary<string, FieldDefinition> definitions = new Dictionary<string, FieldDefinition>();
        private readonly HashSet<string> providerIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string[]> catalogs = new Dictionary<string, string[]>();
        internal IReadOnlyDictionary<string, string[]> Catalogs => catalogs;

        public void RegisterCatalog(string providerId, string id, IEnumerable<string> keys)
        {
            CheckId(providerId);
            CheckId(id);
            string name = providerId + "/" + id;
            var ids = keys.ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Length || BuiltinCatalog(name))
                throw new System.ArgumentException("Invalid or duplicate catalog: " + name);
            catalogs.Add(name, ids);
        }

        private static bool BuiltinCatalog(string name) =>
            name == "item/type" || name == "item/tag" ||
            name == "item/feature" || name == "item/contrabandLevel";

        private static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "fields" ||
                !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[a-zA-Z_][a-zA-Z0-9_]*$"))
                throw new System.ArgumentException(nameof(id));
        }

        public FieldDefinition Definition(FieldScope scope, string name)
        {
            definitions.TryGetValue(Key(scope, name), out var field);
            return field;
        }

        public void Register(IFieldProvider provider)
        {
            if (provider == null) throw new System.ArgumentNullException(nameof(provider));
            string providerId = provider.ProviderId;
            CheckId(providerId);
            if (providerIds.Contains(providerId)) throw new System.ArgumentException("Duplicate provider " + providerId);
            var unique = new HashSet<string>();
            foreach (var d in provider.Fields)
            {
                if (d.ValueCatalog != null && !BuiltinCatalog(d.ValueCatalog) && !catalogs.ContainsKey(d.ValueCatalog))
                    throw new System.ArgumentException("Register catalog first: " + d.ValueCatalog);
                if (d.Key.Contains(":") || !unique.Add(d.Key) || Has(provider.Scope, providerId + ":" + d.Key))
                    throw new System.ArgumentException("Duplicate field " + d.Key);
            }
            providerIds.Add(providerId);
            _providers.Add(provider);

            foreach (var definition in provider.Fields)
            {
                string field = definition.Key;
                string key = Key(provider.Scope, field);
                string qualified = Key(provider.Scope, providerId + ":" + field);
                if (!_byScopeField.ContainsKey(key))
                {
                    definitions.Add(key, definition);
                    _byScopeField.Add(key, provider);
                }
                definitions.Add(qualified, definition);
                _byScopeField.Add(qualified, provider);
            }
        }

        public bool Has(FieldScope scope, string field)
        {
            return _byScopeField.ContainsKey(Key(scope, field));
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value, FieldScope? boundScope = null)
        {
            var scope = boundScope ?? (ctx.IsWorld ? FieldScope.World :
                Has(FieldScope.Item, field) ? FieldScope.Item : FieldScope.Inventory);
            string raw = field == null ? null : field.Substring(field.IndexOf(':') + 1);
            if (field != null && _byScopeField.TryGetValue(Key(scope, field), out var provider) &&
                provider.Supports(in ctx) && provider.TryGet(in ctx, raw, out value))
            {
                if (Definition(scope, field).Kind != value.Kind)
                    throw new System.InvalidOperationException("Field kind mismatch: " + field);
                return true;
            }
            value = default(FieldValue);
            return false;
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
