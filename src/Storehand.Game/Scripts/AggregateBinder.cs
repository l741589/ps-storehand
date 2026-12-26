using System;
using System.Linq;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Game;

namespace Storehand.Scripts
{
    internal sealed partial class ScriptBinder
    {
        private bool inTrigger;

        private BoundMember Member(string element, string key, string catalog)
        {
            if (key == "it") return new BoundMember(element, (v, _) => v, catalog);
            return fields.Bind(element, key);
        }

        private void BindOperands(CondCompare cmp, bool world, string element, string catalog)
        {
            // A bare literal becomes a field once at binding, never based on a particular item's value.
            if (cmp.Value?.Kind == ValueKind.Identifier)
            {
                var token = cmp.Value;
                ResolveKey(token.Text, null, world || element != null, token.Line, token.Column, out var scope, out _);
                if (scope != null || (element != null && Member(element, token.Text, catalog) != null))
                {
                    cmp.RightField = new CondCompare { Path = new FieldPath { Name = token.Text,
                        Line = token.Line, Column = token.Column }, Line = token.Line, Column = token.Column };
                    cmp.Value = null;
                }
            }
            if (cmp.RightField != null && cmp.RightField.Path.BoundKind == null && cmp.RightField.Alternatives == null)
                Condition(cmp.RightField, world, element, catalog);
            if (cmp.RightAggregate != null && cmp.RightAggregate.ResultKinds == null)
                Aggregate(cmp.RightAggregate, world, element);
        }

        private void ValidateComparison(CondCompare cmp)
        {
            IEnumerable<string> Kinds(CondCompare operand)
            {
                if (operand.Alternatives != null)
                    return operand.Alternatives.SelectMany(a => Kinds((CondCompare)a.Test));
                if (operand.Aggregate != null) return operand.Aggregate.ResultKinds;
                if (operand.Path.Projection != null) return Array.Empty<string>(); // dynamic scalar projection
                return new[] { operand.Path.IsEventField ? FieldKind.String : operand.Path.Steps.Last().Kind };
            }

            var right = cmp.RightAggregate?.ResultKinds ?? Kinds(cmp.RightField);
            foreach (var a in Kinds(cmp))
            foreach (var b in right)
            {
                var x = fields.Kind(a);
                var y = fields.Kind(b);
                if (a == b && x is IOrdered) continue;
                if ((x.AsNumber != null || x.AsString != null) && (y.AsNumber != null || y.AsString != null)) continue;
                file.Diagnostics.Add(Diagnostic.Error(file.Path, cmp.Line, cmp.Column, "compile.compare_types", a, b));
                return;
            }
        }

        private void Error(AggregateCall call, string code) =>
            file.Diagnostics.Add(Diagnostic.Error(file.Path, call.Line, call.Column, code, call.Name));

        private void Aggregate(AggregateCall call, bool world, string element)
        {
            var definition = fields.Aggregates.Find(call.Name);
            if (call.ResultKinds != null) return;
            if (definition == null) { Error(call, "compile.aggregate_unknown"); return; }
            if ((call.Memory && inTrigger) || (call.Relative && (world || element != null)))
            { Error(call, "compile.aggregate_scope"); return; }

            Addresses(call.From);
            var kinds = new HashSet<string>();
            foreach (var branch in call.Branches)
            {
                Path(branch.Selector, !call.Relative);
                if (!BindBranch(branch, definition, world, element))
                { Error(call, "compile.aggregate_source"); return; }
                kinds.UnionWith(branch.ResultKinds);
            }
            bool needsNumbers = definition.Numeric || (definition.Ordered && kinds.Count > 1);
            if ((needsNumbers && kinds.Any(k => fields.Kind(k).AsNumber == null)) ||
                definition.Ordered && kinds.Any(k => !(fields.Kind(k) is IOrdered)))
            { Error(call, "compile.aggregate_type"); return; }
            call.ResultKinds = definition.ResultKind == null ? kinds.ToArray() : new[] { definition.ResultKind };
        }

        private bool BindBranch(SequenceBranch branch, AggregateDefinition definition, bool world, string element)
        {
            bool sequence = branch.Selector != null;
            if (branch.Steps.Count == 0)
            {
                branch.ResultKinds = new[] { FieldKind.Item };
                return true;
            }
            var first = branch.Steps[0];
            var head = first.Field;
            if (sequence) { world = false; element = null; }
            string catalog;
            string[] kinds;
            if (element != null && head.Namespace == null && Member(element, head.Name, null) is BoundMember member)
            {
                first.Reader = member;
                kinds = new[] { member.Kind };
                catalog = member.ValueCatalog;
            }
            else
            {
                var key = ResolveKey(head.Name, head.Namespace, world || element != null, head.Line, head.Column,
                    out var receiver, out var alternatives);
                if (key == null || receiver == null) { InvalidQuery(head); return false; }
                branch.Sources = alternatives ?? new[] { (receiver, key) };
                var definitions = branch.Sources.Select(a => fields.Definition(a.Receiver, a.Key)).ToArray();
                if (definitions.Any(d => d == null)) return false;
                if (sequence && definition.Ordered && branch.Steps.Count == 1 && definitions.Any(d => !fields.Sortable(d)))
                    return false;
                kinds = definitions.Select(d => d.Kind).Distinct().ToArray();
                catalog = definitions.Select(d => d.ValueCatalog).Distinct().Count() == 1 ? definitions[0].ValueCatalog : null;
            }

            // Only a single collection at the aggregate boundary gets an implicit [].
            for (int i = 1; i < branch.Steps.Count || !sequence; i++)
            {
                if (kinds.Length != 1) return false;
                var kind = fields.Kind(kinds[0]);
                if (i == branch.Steps.Count)
                    branch.Steps.Add(new SequenceStep { Line = head.Line, Column = head.Column });
                var step = branch.Steps[i];
                if (step.Field == null)
                {
                    if (!(kind is ISequenceProvider collection)) return false;
                    sequence = true;
                    step.Enumerate = collection.Enumerate;
                    step.ElementKind = collection.ElementKind;
                    catalog = kind.KeyCatalog ?? catalog;
                    Condition(step.Filter, false, step.ElementKind, catalog);
                    kinds = new[] { step.ElementKind };
                }
                else
                {
                    var name = step.Field.Name;
                    if (step.Field.Namespace != null) return false;
                    if (kind.KeyCatalog != null) name = language.Resolve(kind.KeyCatalog, name);
                    step.Reader = fields.Bind(kind.Kind, name);
                    if (step.Reader == null) { InvalidQuery(step.Field); return false; }
                    catalog = step.Reader.ValueCatalog;
                    kinds = new[] { step.Reader.Kind };
                }
            }
            branch.TerminalKinds = kinds;
            branch.ValueCatalog = catalog;
            branch.ResultKinds = kinds.Select(k => fields.Kind(k) is CompositeProvider c && c.DefaultKey != null
                ? c.Get(c.DefaultKey).Kind : k).Distinct().ToArray();
            return true;
        }
    }
}
