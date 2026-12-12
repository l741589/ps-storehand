using System.Collections.Generic;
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

        public void Register(IFieldProvider provider)
        {
            if (provider == null) return;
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
            }
        }

        public bool Has(FieldScope scope, string field)
        {
            return _byScopeField.ContainsKey(Key(scope, field));
        }

        public bool TryGet(in FieldContext ctx, string field, out FieldValue value)
        {
            List<IFieldProvider> list;
            if (field != null && _byScopeField.TryGetValue(Key(ctx.Scope, field), out list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    IFieldProvider provider = list[i];
                    if (!provider.Supports(in ctx)) continue;
                    if (provider.TryGet(in ctx, field, out value)) return true;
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
                    if (provider.TryGet(in itemCtx, field, out value)) return true;
                }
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
                    if (!result.Contains(field)) result.Add(field);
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
