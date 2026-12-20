using System;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Providers;

namespace Storehand.Scripts
{
    // Bind before normal validation so translated paths receive the same checks as canonical paths.
    internal sealed class ScriptBinder
    {
        private readonly FieldRegistry fields;
        private readonly ScriptTranslations translations;
        private readonly Compiler compiler = new Compiler();
        private ScriptLanguage language;
        private ScriptFile file;

        public ScriptBinder(FieldRegistry fields)
        {
            this.fields = fields;
            translations = new ScriptTranslations(fields);
        }

        public CompileResult Compile(string source, string path)
        {
            file = Parser.Parse(source, path);
            if (file.Blocks.Count == 0 || file.HasErrors) return compiler.Compile(file);
            language = translations.For(file);
            foreach (var block in file.Blocks)
            {
                block.Language = language;
                foreach (var evt in block.Trigger.Events)
                    if (!compiler.Events.TryResolve(evt.Name, out _, out _, false))
                        evt.Name = language.Resolve("alias/event", evt.Name);
                Condition(block.When, true);
                Statements(block.Statements);
            }
            return compiler.Compile(file);
        }

        private void Statements(IEnumerable<Statement> body)
        {
            foreach (var s in body)
            {
                if (s is Take take) { Sort(take.Sort); Reference(take.Source); Addresses(take.To); }
                else if (s is Put put) { Sort(put.Sort); Selection(put.What); Condition(put.Where); Addresses(put.To); }
                else if (s is Within within) { Addresses(within.Scope); Statements(within.Body); }
                else if (s is UseOn use) { Reference(use.Source); Reference(use.Target); }
                else if (s is Verb verb) Reference(verb.Target);
                else if (s is Pin pin) Reference(pin.Target);
                else if (s is Pour pour) { Reference(pour.From?.Ref); Reference(pour.To?.Ref); }
            }
        }

        private void Reference(ItemRef item)
        {
            if (item == null) return;
            Selection(item.What);
            Condition(item.Where);
            Addresses(item.From);
        }

        private void Addresses(Addr[] addresses)
        {
            if (addresses == null) return;
            foreach (var a in addresses)
            {
                Path(a.Name);
                a.Pane = language.Resolve("pane", a.Pane);
                Condition(a.With);
                Selection(a.Has?.What, false);
            }
        }

        private void Selection(SelectorSpec selection, bool roots = true)
        {
            if (selection == null) return;
            foreach (var path in selection.Items) Path(path, roots);
        }

        private void Path(NameSpec head, bool roots = true)
        {
            for (var n = head; n != null; n = n.Next)
            {
                n.LanguageBound = true;
                n.Pane = language.Resolve("pane", n.Pane);
                if (roots && n == head && n.Link == Relation.Inherit && n.Kind == NameKind.Bare &&
                    !RootNames.TryResolve(n.Text, out _, false))
                    n.Text = language.Resolve("alias/root", n.Text);
                Condition(n.Filter);
                Path(n.BeforePane, false);
                Selection(n.Has?.What, false);
                Selection(n.Exclude, false);
            }
        }

        private string ResolveKey(string key, string providerId, FieldScope scope)
        {
            string qualified = providerId == null ? key : providerId + ":" + key;
            if (fields.Has(scope, qualified)) return qualified;
            string domain = "field/" + scope + (providerId == null ? "" : "/" + providerId);
            string canonical = language.Resolve(domain, key);
            return providerId == null ? canonical : providerId + ":" + canonical;
        }

        private void Sort(SortKeySpec sort)
        {
            if (sort == null || !sort.Specified) return;
            string[] parts = sort.Path.Split(':');
            string key = parts[parts.Length - 1];
            if (key.Equals("basevalue", StringComparison.OrdinalIgnoreCase)) key = "base_value";
            string providerId = parts.Length == 2 ? parts[0] : null;
            string resolved = ResolveKey(key, providerId, FieldScope.Item);
            if (!fields.Has(FieldScope.Item, resolved))
                resolved = ResolveKey(key.ToLowerInvariant(), providerId, FieldScope.Item);
            if (fields.Definition(FieldScope.Item, resolved)?.Sortable != true)
                file.Diagnostics.Add(Diagnostic.Error(file.Path, sort.Line, sort.Column, "compile.unsortable", sort.Path));
            else sort.Path = resolved;
        }

        private void Condition(Cond cond, bool world = false)
        {
            if (cond == null) return;
            if (cond is CondAnd andCond) { Condition(andCond.Left, world); Condition(andCond.Right, world); return; }
            if (cond is CondOr orCond) { Condition(orCond.Left, world); Condition(orCond.Right, world); return; }
            if (cond is CondNot notCond) { Condition(notCond.Inner, world); return; }
            var path = (cond as CondCompare)?.Path ?? (cond as CondIn)?.Path ??
                (cond as CondLike)?.Path ?? (cond as CondRegexp)?.Path;
            if (path == null) return;
            string catalog;
            bool numeric = false;
            bool membership = cond is CondIn set && set.Mode != Membership.In;
            if (path.IsEventField)
            {
                if (membership) { InvalidQuery(path); return; }
                path.Name = language.Resolve("eventField", path.Name);
                if (path.Name != "location") return;
                catalog = "location";
            }
            else
            {
                FieldScope scope = world ? FieldScope.World : FieldScope.Item;
                var key = ResolveKey(path.Name, path.Scope, scope);
                if (!world && !fields.Has(scope, key))
                {
                    scope = FieldScope.Inventory;
                    key = ResolveKey(path.Name, path.Scope, scope);
                }
                if (!fields.Has(scope, key))
                {
                    file.Diagnostics.Add(Diagnostic.Error(file.Path, path.Line, path.Column, "compile.selector_field", path.Text));
                    return;
                }
                path.BoundScope = scope;
                var definition = fields.Definition(scope, key);
                catalog = definition?.ValueCatalog;
                numeric = definition?.Kind == FieldKind.Int;
                path.Name = key.Substring(key.IndexOf(':') + 1);
                bool feature = catalog == "item/feature";
                bool tag = catalog == "item/tag";
                if (membership)
                {
                    if (definition?.Kind != FieldKind.Set || path.Key != null ||
                        Array.Exists(((CondIn)cond).Values, v => v.Kind != ValueKind.String && v.Kind != ValueKind.Identifier))
                    {
                        InvalidQuery(path);
                        return;
                    }
                    if (feature) catalog = "featureCategory";
                }
                else if (feature || (tag && path.Key != null))
                {
                    if (!Storehand.Game.ItemQuery.Valid(path)) { InvalidQuery(path); return; }
                    path.Language = language;
                    if (path.Key != null)
                        path.Key = language.Resolve(feature ? "featureCategory" : catalog, path.Key);
                    return;
                }
                else if (path.Key != null || tag || catalog == "item/type")
                {
                    InvalidQuery(path);
                    return;
                }
            }
            if (catalog == null) return;
            if (cond is CondCompare compare)
                compare.Value = Literal(compare.Value, catalog, numeric);
            if (cond is CondIn list)
                for (int i = 0; i < list.Values.Length; i++) list.Values[i] = Literal(list.Values[i], catalog, numeric);
        }

        private void InvalidQuery(FieldPath path) =>
            file.Diagnostics.Add(Diagnostic.Error(file.Path, path.Line, path.Column, "compile.item_query", path.Text));

        private ValueLiteral Literal(ValueLiteral v, string catalog, bool numeric)
        {
            if (v == null || (v.Kind != ValueKind.String && v.Kind != ValueKind.Identifier)) return v;
            string id = language.Resolve(catalog, v.Text);
            if (numeric && long.TryParse(id, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var level))
                return ValueLiteral.Int(level, id, v.Line, v.Column);
            v.Text = id;
            return v;
        }
    }
}
