using System;
using System.Linq;
using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Providers;
using Storehand.Select;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        private delegate IEnumerable<AggregateElement> Project(QueryTarget target, Context ctx, Hit hit);

        internal sealed partial class Compiler
        {
            private ReadValue Aggregate(AggregateCall call)
            {
                var definition = fields.Aggregates.Find(call.Name);
                var kinds = call.Branches.SelectMany(b => b.ResultKinds).Distinct().Select(fields.Kind).ToArray();
                var reduce = definition.Compile(kinds);
                bool relative = call.Relative, memory = call.Memory;
                var from = Addresses(call.From, new SelectionOptions());
                var paths = call.Branches.Select(b => (Path: Path(b.Selector),
                    Project: b.Steps.Count == 0 ? null : Projection(b, definition.Ordered))).ToArray();
                if (paths[0].Path == null)
                {
                    var project = paths[0].Project;
                    return (target, ctx, hit) =>
                    {
                        var rows = project(target, ctx, hit);
                        return rows == null ? null : reduce(rows);
                    };
                }

                IEnumerable<AggregateElement> Select(Context ctx, List<Hit> scope)
                {
                    var items = new HashSet<int>();
                    foreach (var branch in paths)
                    {
                        var seen = branch.Project == null ? items : new HashSet<int>();
                        var hits = memory ? MemoryHits(ctx, branch.Path) :
                            ctx.Executor.Query(branch.Path, scope, ctx, !relative);
                        foreach (var hit in hits)
                        {
                            if (hit.Item == null || !seen.Add(hit.Item.uniqueId)) continue;
                            if (branch.Project == null)
                            {
                                yield return new AggregateElement(FieldValue.Reference(FieldKind.Item, hit.Item));
                                continue;
                            }
                            var target = QueryTarget.ForSelection(hit.Item, hit.Spaces.Count == 1 ? hit.Spaces[0] : null,
                                hit.Depth, ctx.Event, ctx.Totals);
                            var rows = branch.Project(target, ctx, hit);
                            if (rows == null) continue;
                            foreach (var row in rows) yield return row;
                        }
                    }
                }

                return (target, ctx, hit) =>
                {
                    List<Hit> scope = null;
                    if (relative)
                    {
                        if (hit == null || hit.Spaces.Count == 0) return null;
                        scope = new List<Hit> { hit };
                    }
                    else if (!memory) scope = ctx.Executor.Expand(from, ctx.Executor.Scope(ctx), ctx);
                    return reduce(Select(ctx, scope));
                };
            }

            private static IEnumerable<Hit> MemoryHits(Context ctx, PathStep path)
            {
                var runtime = ctx.Executor;
                foreach (var item in ctx.Memory)
                {
                    if (!path.Match(runtime._selector, item)) continue;
                    var hit = new Hit { Item = item, Spaces = Selector.PanesOf(item, null) };
                    foreach (var selected in runtime.SelectPanels(hit, path, ctx)) yield return selected;
                }
            }

            private Project Projection(SequenceBranch branch, bool ordered)
            {
                var first = branch.Steps[0].Reader;
                var sources = branch.Sources?.Select(s =>
                    (s.Receiver, s.Key, Applies: branch.Sources.Length == 1 ? null : fields.Applicable(s.Receiver, s.Key),
                     Read: fields.Bind(s.Receiver, s.Key), Catalog: fields.Definition(s.Receiver, s.Key).ValueCatalog)).ToArray();
                var steps = branch.Steps.Skip(1).Select(s =>
                    (s.Reader, s.Enumerate, Filter: Filter(s.Filter))).ToArray();
                var defaults = branch.TerminalKinds.Select(fields.Kind).OfType<CompositeProvider>().Where(p => p.DefaultKey != null)
                    .ToDictionary(p => p.Kind, p => p.Get(p.DefaultKey));
                var language = bindingLanguage;
                var elementCatalog = branch.ValueCatalog;

                IEnumerable<AggregateElement> Finish(IEnumerable<FieldValue> values, FieldContext context,
                    GameItem item, string key, string catalog)
                {
                    foreach (var value in values)
                    {
                        FieldValue? scalar = defaults.TryGetValue(value.Kind, out var read) ?
                            read.Read(value, context) : value;
                        if (!scalar.HasValue) continue;
                        var raw = scalar.Value;
                        yield return new AggregateElement(raw, ordered ?
                            SortValue(raw, language, item, key, read?.ValueCatalog ?? catalog) : raw);
                    }
                }

                return (target, ctx, hit) =>
                {
                    string receiver = target.PrimaryKind, key = null, catalog = null;
                    var reader = first;
                    if (sources != null)
                    {
                        foreach (var source in sources)
                        {
                            if (source.Applies != null && !source.Applies(target)) continue;
                            receiver = source.Receiver;
                            key = source.Key;
                            reader = source.Read;
                            catalog = source.Catalog;
                            break;
                        }
                    }
                    if (reader == null || !target.TryResolve(receiver, out var root) ||
                        !(reader.Read(root, target.Context) is FieldValue head)) return null;
                    IEnumerable<FieldValue> stream = null;
                    foreach (var step in steps)
                    {
                        key = null;
                        if (step.Reader != null)
                        {
                            catalog = step.Reader.ValueCatalog;
                            if (stream == null)
                            {
                                if (!(step.Reader.Read(head, target.Context) is FieldValue next)) return null;
                                head = next;
                            }
                            else stream = Map(stream, step.Reader, target.Context);
                        }
                        else
                        {
                            catalog = elementCatalog;
                            stream = ExpandMembers(stream ?? new[] { head }, step.Enumerate, step.Filter, ctx, target.Context);
                        }
                    }
                    return Finish(stream ?? new[] { head }, target.Context, hit?.Item, key, catalog);
                };
            }

            private static IEnumerable<FieldValue> Map(IEnumerable<FieldValue> values, BoundMember read, FieldContext parent)
            {
                foreach (var value in values)
                    if (read.Read(value, parent) is FieldValue member) yield return member;
            }

            private static IEnumerable<FieldValue> ExpandMembers(IEnumerable<FieldValue> values,
                Func<FieldValue, IEnumerable<FieldValue>> enumerate, RuntimePredicate filter, Context ctx, FieldContext parent)
            {
                foreach (var value in values)
                foreach (var member in enumerate(value))
                    if (filter == null || filter(new QueryTarget(parent, member), ctx, null)) yield return member;
            }
        }
    }
}
