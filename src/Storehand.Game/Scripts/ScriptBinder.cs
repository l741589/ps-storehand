using System;
using System.Linq;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Providers;

namespace Storehand.Scripts
{
    // Bind before normal validation so translated paths receive the same checks as canonical paths.
    internal sealed partial class ScriptBinder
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

        public CompileResult Compile(string source, string path, ScriptLanguage locale = null)
        {
            file = Parser.Parse(source, path);
            if (file.Blocks.Count == 0 || file.HasErrors) return compiler.Compile(file);
            language = locale ?? translations.For(file);
            foreach (var block in file.Blocks)
            {
                block.Language = language;
                foreach (var evt in block.Trigger.Events)
                    if (evt.KeyText == null && !compiler.Events.TryResolve(evt.Name, out _, out _, false))
                        evt.Name = language.Resolve("script/event", evt.Name);
                inTrigger = true;
                Condition(block.When, true);
                inTrigger = false;
                Statements(block.Statements);
            }
            return compiler.Compile(file);
        }

        private void Statements(IEnumerable<Statement> body)
        {
            foreach (var s in body)
            {
                if (s is IfStatement choice)
                {
                    foreach (var branch in choice.Branches)
                    {
                        Condition(branch.Test, true);
                        Statements(branch.Body);
                    }
                }
                else if (s is Take take) { Sort(take.ToOptions.Sort); Reference(take.Source); Addresses(take.To); }
                else if (s is Put put) { Sort(put.Options.Sort); Sort(put.ToOptions.Sort); Selection(put.What); Condition(put.Where); Addresses(put.To); }
                else if (s is Within within) { Sort(within.ScopeOptions.Sort); Addresses(within.Scope); Statements(within.Body); }
                else if (s is UseOn use) { Reference(use.Source); Reference(use.Target); }
                else if (s is Verb verb) Reference(verb.Target);
                else if (s is Pin pin) Reference(pin.Target);
                else if (s is Pour pour) { Reference(pour.From?.Ref); Reference(pour.To?.Ref); }
            }
        }

        private void Reference(ItemRef item)
        {
            if (item == null) return;
            Sort(item.Options.Sort);
            Sort(item.FromOptions.Sort);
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
                a.Pane = language.Resolve("script/pane", a.Pane);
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
                n.Pane = language.Resolve("script/pane", n.Pane);
                if (roots && n == head && n.Link == Relation.Inherit && n.Kind == NameKind.Bare &&
                    !RootNames.TryResolve(n.Text, out _, false))
                    n.Text = language.Resolve("script/root", n.Text);
                Condition(n.Filter);
                Path(n.BeforePane, false);
                Selection(n.Has?.What, false);
                Selection(n.Exclude, false);
            }
        }

        private string ResolveKey(string key, string providerId, bool world, int line, int column, out string kind,
            out (string Receiver, string Key)[] alternatives)
        {
            alternatives = null;
            kind = null;
            string qualified = providerId == null ? key : providerId + ":" + key;
            var matches = new List<string>();
            foreach (var candidate in world ? QueryTarget.Globals : QueryTarget.SelectionKinds)
            {
                int before = matches.Count;
                if (providerId != null && fields.Has(candidate, qualified)) matches.Add(qualified);
                else
                {
                    var names = fields.Matches(candidate, qualified);
                    if (names.Count == 0) names = language.FieldNames(candidate, providerId, key);
                    matches.AddRange(names);
                }
                if (matches.Count > before) kind = candidate;
            }
            if (matches.Count > 1 && providerId == null &&
                matches.Select(k => k.Split(':')[0]).Distinct().Count() == matches.Count)
            {
                alternatives = fields.Ordered(matches);
                kind = alternatives[0].Receiver;
                return alternatives[0].Key;
            }
            if (matches.Count > 1)
            {
                file.Diagnostics.Add(Diagnostic.Error(file.Path, line, column, "compile.ambiguous_field",
                    qualified, string.Join(", ", matches)));
                return null;
            }
            if (matches.Count == 0) return qualified;
            string canonical = matches[0];
            string raw = canonical.Substring(canonical.IndexOf(':') + 1);
            return providerId == null && fields.Has(kind, raw) ? raw : canonical;
        }

        private void Sort(SortKeySpec sort)
        {
            if (sort == null || !sort.Specified) return;
            string[] parts = sort.Path.Split(':');
            string key = parts[parts.Length - 1];
            if (key.Equals("basevalue", StringComparison.OrdinalIgnoreCase)) key = "base_value";
            string providerId = parts.Length == 2 ? parts[0] : null;
            string resolved = ResolveKey(key, providerId, false, sort.Line, sort.Column, out var kind, out sort.Alternatives);
            if (resolved == null) return;
            if (!fields.Has(kind, resolved))
                resolved = ResolveKey(key.ToLowerInvariant(), providerId, false, sort.Line, sort.Column, out kind, out sort.Alternatives);
            if (resolved == null) return;
            if (!fields.Sortable(fields.Definition(kind, resolved)) ||
                sort.Alternatives != null && !CompatibleSort(sort.Alternatives))
                file.Diagnostics.Add(Diagnostic.Error(file.Path, sort.Line, sort.Column, "compile.unsortable", sort.Path));
            else { sort.Path = resolved; sort.BoundKind = kind; }
        }

        private bool CompatibleSort((string Receiver, string Key)[] keys)
        {
            var defs = keys.Select(k => fields.Definition(k.Receiver, k.Key)).ToArray();
            return defs.All(fields.Sortable) && (defs.All(d => d.Kind == defs[0].Kind) ||
                defs.All(d => fields.Kind(d.Kind).AsNumber != null));
        }

        private static Cond Qualified(Cond cond, FieldPath original, string key)
        {
            var parts = key.Split(':');
            var path = new FieldPath { Namespace = parts[0], Name = parts[1],
                Line = original.Line, Column = original.Column };
            path.Segments.AddRange(original.Segments);
            if (cond is CondCompare c) return new CondCompare { Path = path, Op = c.Op,
                RightField = c.RightField, RightAggregate = c.RightAggregate,
                Value = c.Value?.Copy(), ImplicitTrue = c.ImplicitTrue };
            if (cond is CondIn i) return new CondIn { Path = path, Mode = i.Mode,
                Values = i.Values.Select(v => v.Copy()).ToArray() };
            if (cond is CondLike l) return new CondLike { Path = path, Pattern = l.Pattern };
            return new CondRegexp { Path = path, Pattern = ((CondRegexp)cond).Pattern };
        }

        private void Condition(Cond cond, bool world = false, string element = null, string elementCatalog = null)
        {
            BindCondition(cond, world, element, elementCatalog);
            if (cond is CondCompare cmp && (cmp.RightField != null || cmp.RightAggregate != null)
                && cmp.Alternatives == null && !file.HasErrors)
                ValidateComparison(cmp);
        }

        private void BindCondition(Cond cond, bool world, string element, string elementCatalog)
        {
            if (cond == null) return;
            if (cond is CondAnd andCond) { Condition(andCond.Left, world, element, elementCatalog); Condition(andCond.Right, world, element, elementCatalog); return; }
            if (cond is CondOr orCond) { Condition(orCond.Left, world, element, elementCatalog); Condition(orCond.Right, world, element, elementCatalog); return; }
            if (cond is CondNot notCond) { Condition(notCond.Inner, world, element, elementCatalog); return; }
            if (cond is CondCompare expression) BindOperands(expression, world, element, elementCatalog);
            if (cond.Aggregate != null)
            {
                Aggregate(cond.Aggregate, world, element);
                if (fields.Aggregates.Find(cond.Aggregate.Name)?.Ordered == true &&
                    cond.Aggregate.Branches.Select(b => b.ValueCatalog).Distinct().Count() == 1 &&
                    cond.Aggregate.Branches[0].ValueCatalog is string values)
                    BindLiterals(cond, values, cond.Aggregate.ResultKinds?.All(k => k == FieldKind.Int) == true);
                return;
            }
            var path = (cond as CondCompare)?.Path ?? (cond as CondIn)?.Path ??
                (cond as CondLike)?.Path ?? (cond as CondRegexp)?.Path;
            if (path == null) return;
            string catalog;
            bool numeric = false;
            bool membership = cond is CondIn set && set.Mode != Membership.In;
            if (element != null && path.Namespace == null && !path.IsEventField &&
                Member(element, path.Name, elementCatalog) is BoundMember entry)
            {
                path.BoundKind = element;
                path.Steps.Clear();
                path.Steps.Add(entry);
                foreach (var segment in path.Segments)
                {
                    entry = fields.Bind(entry.Kind, segment);
                    if (entry == null) { InvalidQuery(path); return; }
                    path.Steps.Add(entry);
                }
                catalog = entry.ValueCatalog;
            }
            else if (path.IsEventField)
            {
                path.Name = language.Resolve("providers/event/fields", path.Name);
                if (membership || path.Name != "location") { InvalidQuery(path); return; }
                catalog = "script/location";
            }
            else
            {
                var key = ResolveKey(path.Name, path.Namespace, world || element != null, path.Line, path.Column, out var scope, out var alternatives);
                if (alternatives != null)
                {
                    cond.Alternatives = alternatives.Select(a =>
                    {
                        var test = Qualified(cond, path, a.Key);
                        Condition(test, world);
                        return (a.Receiver, a.Key, test);
                    }).ToArray();
                    return;
                }
                if (key == null) return;
                if (scope == null || !fields.Has(scope, key))
                {
                    file.Diagnostics.Add(Diagnostic.Error(file.Path, path.Line, path.Column, "compile.selector_field", path.Text));
                    return;
                }
                path.BoundKind = scope;
                path.Steps.Clear();
                path.Steps.Add(fields.Bind(scope, key));
                var definition = fields.Definition(scope, key);
                catalog = definition?.ValueCatalog;
                numeric = definition?.Kind == FieldKind.Int;
                if (key.Contains(":")) path.Namespace = key.Substring(0, key.IndexOf(':'));
                path.Name = key.Substring(key.IndexOf(':') + 1);
                var kind = fields.Kind(definition.Kind);
                if (membership)
                {
                    if (!(kind is IMembership) || path.Key != null ||
                        Array.Exists(((CondIn)cond).Values, v => v.Kind != ValueKind.String && v.Kind != ValueKind.Identifier))
                    {
                        InvalidQuery(path);
                        return;
                    }
                    catalog = kind.KeyCatalog ?? catalog;
                    if (kind is CompositeProvider)
                    {
                        foreach (var value in ((CondIn)cond).Values)
                            if (kind.Get(language.Resolve(catalog, value.Text)) == null)
                            { InvalidQuery(path); return; }
                    }
                }
                else
                {
                    for (int i = 0; i < path.Segments.Count; i++)
                    {
                        string segment = path.Segments[i];
                        if (string.IsNullOrWhiteSpace(segment)) { InvalidQuery(path); return; }
                        if (kind.KeyCatalog != null)
                            segment = path.Segments[i] = language.Resolve(kind.KeyCatalog, segment);
                        var step = fields.Bind(kind.Kind, segment);
                        if (step == null) { InvalidQuery(path); return; }
                        path.Steps.Add(step);
                        kind = fields.Kind(step.Kind);
                        catalog = step.ValueCatalog;
                        numeric = step.Kind == FieldKind.Int;
                    }
                    if (kind is CompositeProvider composite)
                    {
                        if (composite.DefaultKey == null) { InvalidQuery(path); return; }
                        var scalar = composite.Get(composite.DefaultKey);
                        path.Steps.Add(scalar);
                        kind = fields.Kind(scalar.Kind);
                        catalog = scalar.ValueCatalog;
                        numeric = scalar.Kind == FieldKind.Int;
                    }
                    if (kind is IProjection projection)
                    {
                        path.Language = language;
                        var projectionKey = new ProjectionKey(path);
                        var project = projection.Project;
                        path.Projection = value => project(value, projectionKey);
                        return;
                    }
                    if (kind.KeyCatalog != null || catalog == "items/type") { InvalidQuery(path); return; }
                }
            }
            BindLiterals(cond, catalog, numeric);
        }

        private void BindLiterals(Cond cond, string catalog, bool numeric)
        {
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
