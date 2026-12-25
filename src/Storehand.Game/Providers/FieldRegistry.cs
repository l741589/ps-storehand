using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    /// <summary>
    /// Dispatch table: (scope, field) -> provider. Only unique declarations own a bare name.
    /// Registration is load-time only; evaluation is read-only and allocation free.
    /// </summary>
    public sealed class FieldRegistry
    {
        private readonly List<Provider> _providers = new List<Provider>();

        public IReadOnlyList<Provider> Providers
        {
            get { return _providers; }
        }

        private readonly Dictionary<string, FieldDefinition> definitions = new Dictionary<string, FieldDefinition>();
        private readonly Dictionary<string, Provider> kinds = new Dictionary<string, Provider>();
        private readonly HashSet<FieldDefinition> sortable = new HashSet<FieldDefinition>();
        private readonly Dictionary<string, List<string>> candidates = new Dictionary<string, List<string>>();
        private readonly Dictionary<string, string> namespaces = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        public FieldRegistry()
        {
            foreach (var kind in Provider.Builtins()) RegisterKind(kind);
            foreach (var kind in Game.ItemQuery.Kinds()) RegisterKind(kind);
        }

        public void RegisterKind(Provider provider)
        {
            CheckId(provider.Kind);
            kinds.Add(provider.Kind, provider);
            try
            {
                if (provider.Fields.Count > 0) Register(provider);
            }
            catch
            {
                kinds.Remove(provider.Kind);
                throw;
            }
        }

        private readonly Dictionary<string, BoundMember> readers = new Dictionary<string, BoundMember>();

        public BoundMember Bind(string kind, string key)
        {
            if (readers.TryGetValue(Key(kind, key), out var reader)) return reader;
            if (Matches(kind, key).Count > 1) return null;
            var primary = Kind(kind);
            var member = primary.Get(key);
            return member == null ? null : Guard(primary, member);
        }

        private static BoundMember Guard(Provider provider, BoundMember member)
        {
            var supports = provider.Supports;
            return new BoundMember(member.Kind, (target, context) =>
                supports(target, context) ? member.Read(target, context) : null, member.ValueCatalog);
        }

        internal IEnumerable<Provider> Kinds => kinds.Values;
        public Provider Kind(string id) => kinds[id];
        public bool Sortable(FieldDefinition d) => d != null && sortable.Contains(d);
        public IReadOnlyList<string> Matches(string scope, string field) =>
            candidates.TryGetValue(Key(scope, field), out var list) ? (IReadOnlyList<string>)list : System.Array.Empty<string>();
        private readonly Dictionary<string, string[]> catalogs = new Dictionary<string, string[]>();
        internal IReadOnlyDictionary<string, string[]> Catalogs => catalogs;

        public void RegisterCatalog(string providerId, string id, IEnumerable<string> keys)
        {
            CheckId(providerId);
            CheckId(id);
            RegisterCatalog((providerId == "item" ? "items" : "enums/" + providerId) + "/" + id, keys);
        }

        public void RegisterCatalog(string name, IEnumerable<string> keys)
        {
            var ids = keys.ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Length || BuiltinCatalog(name))
                throw new System.ArgumentException("Invalid or duplicate catalog: " + name);
            catalogs.Add(name, ids);
        }

        private static bool BuiltinCatalog(string name) =>
            name == "items/name" || name == "items/type" || name == "items/tag" ||
            name == "items/feature" || name == "items/contrabandLevel";

        private static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "fields" ||
                !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[a-zA-Z_][a-zA-Z0-9_]*$"))
                throw new System.ArgumentException(nameof(id));
        }

        public FieldDefinition Definition(string scope, string name)
        {
            definitions.TryGetValue(Key(scope, name), out var field);
            return field;
        }

        public void Register(Provider provider)
        {
            if (provider == null) throw new System.ArgumentNullException(nameof(provider));
            if (!kinds.ContainsKey(provider.Kind)) throw new System.ArgumentException("Unknown receiver " + provider.Kind);
            var getters = new Dictionary<string, BoundMember>();
            string providerId = provider.ProviderId;
            CheckId(providerId);
            if (namespaces.TryGetValue(providerId, out var prior) && prior != Key(provider.Kind, providerId)) throw new System.ArgumentException("Duplicate provider " + providerId);
            var unique = new HashSet<string>();
            foreach (var d in provider.Fields)
            {
                if (!kinds.TryGetValue(d.Kind, out var kind)) throw new System.ArgumentException("Unknown kind " + d.Kind);
                kind.ResolveSortable(d);
                if (d.ValueCatalog != null && !(kind is IMembership) && d.Kind != FieldKind.Int && d.Kind != FieldKind.String)
                    throw new System.ArgumentException("Invalid catalog type " + d.Kind);
                if (d.ValueCatalog != null && !BuiltinCatalog(d.ValueCatalog) && !catalogs.ContainsKey(d.ValueCatalog))
                    Storehand.Scripts.ScriptTranslations.Resources.Require(d.ValueCatalog);
                if (d.Key.Contains(":") || !unique.Add(d.Key) || Has(provider.Kind, providerId + ":" + d.Key))
                    throw new System.ArgumentException("Duplicate field " + d.Key);
                var reader = d.Reader;
                if (reader == null || reader.Kind != d.Kind)
                    throw new System.ArgumentException("Invalid getter " + d.Key);
                getters.Add(d.Key, Guard(provider, reader));
            }
            namespaces[providerId] = Key(provider.Kind, providerId);
            _providers.Add(provider);

            foreach (var definition in provider.Fields)
            {
                if (Kind(definition.Kind).ResolveSortable(definition)) sortable.Add(definition);
                string field = definition.Key;
                string key = Key(provider.Kind, field);
                string qualified = Key(provider.Kind, providerId + ":" + field);
                if (!candidates.TryGetValue(key, out var names)) candidates.Add(key, names = new List<string>());
                names.Add(providerId + ":" + field);
                if (names.Count > 1)
                {
                    definitions.Remove(key);
                    readers.Remove(key);
                }
                else
                {
                    definitions.Add(key, definition);
                    readers.Add(key, getters[field]);
                }
                definitions.Add(qualified, definition);
                readers.Add(qualified, getters[field]);
            }
        }

        // Keep Supports separate from the nullable read result for overloaded names.
        internal (string Receiver, string Key)[] Ordered(IEnumerable<string> keys)
        {
            var selected = new HashSet<string>(keys);
            return _providers.SelectMany(p => p.Fields.Select(f => (p.Kind, Key: p.ProviderId + ":" + f.Key)))
                .Where(x => selected.Contains(x.Key)).ToArray();
        }

        internal System.Func<QueryTarget, bool> Applicable(string receiver, string key)
        {
            var supports = _providers.First(p => p.Kind == receiver &&
                p.Fields.Any(f => p.ProviderId + ":" + f.Key == key)).Supports;
            return target => target.TryResolve(receiver, out var value) && supports(value, target.Context);
        }

        public bool Has(string scope, string field)
        {
            return readers.ContainsKey(Key(scope, field));
        }

        public bool TryGet(in QueryTarget target, string field, out FieldValue value, string boundKind = null)
        {
            value = default;
            if (boundKind == null)
            {
                foreach (var kind in kinds.Keys)
                {
                    if (!target.TryResolve(kind, out _) || !Has(kind, field)) continue;
                    if (boundKind != null) return false;
                    boundKind = kind;
                }
            }
            if (boundKind == null || !target.TryResolve(boundKind, out var receiver) ||
                !readers.TryGetValue(Key(boundKind, field), out var reader)) return false;
            var result = reader.Read(receiver, target.Context);
            value = result.GetValueOrDefault();
            return result.HasValue;
        }

        public List<string> Candidates(string scope)
        {
            var result = new List<string>();
            foreach (var pair in readers)
            {
                if (pair.Key.StartsWith(scope + "|"))
                {
                    string field = pair.Key.Substring(pair.Key.IndexOf('|') + 1);
                    if (!field.Contains(":") && !result.Contains(field)) result.Add(field);
                }
            }
            result.Sort(System.StringComparer.Ordinal);
            return result;
        }

        private static string Key(string scope, string field)
        {
            return scope + "|" + field;
        }
    }
}
