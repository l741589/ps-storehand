using System;
using System.Collections.Generic;
using Storehand.Providers;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;
using Storehand.Exec;
using Storehand.Events;
using Storehand.Select;
using System.Linq;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        internal sealed partial class Compiler
        {
            private readonly FieldRegistry fields;
            private readonly CondEvaluator conditions;
            private ScriptLanguage bindingLanguage;

            internal Compiler(FieldRegistry registry)
            {
                fields = registry;
                conditions = new CondEvaluator(registry);
            }

            internal CompiledBlock Compile(Block block)
            {
                var language = block.Language;
                RuntimePredicate when;
                ActionStep body;
                bindingLanguage = language;
                try
                {
                    when = Filter(block.When);
                    body = CompileSequence(block.Statements, block.Path);
                }
                finally { bindingLanguage = null; }
                var hooks = block.Hooks.Hooks.ToArray();
                return new CompiledBlock
                {
                    Path = block.Path, Line = block.Line, Hooks = hooks,
                    Execute = ExecuteBlock
                };

                RunResult ExecuteBlock(BlockExecutor runtime, GameEvent evt)
                {
                    var selector = runtime._selector;
                    var result = new RunResult();
                    selector.Language = language;
                    selector.RebuildRoots();
                    var context = new Context(runtime, evt);
                    if (hooks.Length == 0 || !selector.Active || (when != null && !when(QueryTarget.World(evt), context, null)))
                    {
                        result.Skipped = true;
                        return result;
                    }
                    try { body(context, result); }
                    catch (Exception error)
                    {
                        result.Error = error.Message;
                        ShLog.Warn("[exec] " + result.Error);
                    }
                    finally
                    {
                        if (context.Memory.Count > 0)
                            ShLog.Info("[exec] 暂存剩余 " + context.Memory.Count + " 件（块结束清空）");
                    }
                    return result;
                }
            }

            private ActionStep CompileSequence(IEnumerable<Statement> statements, string path)
            {
                var steps = new List<(ActionStep Run, string Location)>();
                foreach (var s in statements)
                    steps.Add((CompileStatement(s, path), path + ":" + s.Line + ":" + s.Column + " " + s.Keyword));
                return (ctx, result) =>
                {
                    foreach (var step in steps)
                    {
                        if (ctx.Aborted) break;
                        if (ctx.Memory.Count > 0)
                            ctx.Memory.RemoveAll(item => item == null || item.parentInventory == null);
                        try { step.Run(ctx, result); }
                        catch (Exception error) when (!(error is StatementError))
                        {
                            throw new StatementError(step.Location, error);
                        }
                    }
                };
            }

            private sealed class StatementError : Exception
            {
                public StatementError(string location, Exception cause) : base(location + ": " + cause.Message, cause) { }
            }

            private static ActionStep Repeat(ActionStep run, int limit, string location)
            {
                return (ctx, result) =>
                {
                    for (int round = 0; round < limit; round++)
                    {
                        int moved = result.Stats.Moved;
                        int staged = ctx.Memory.Count;
                        run(ctx, result);
                        // A satisfied destination can drain memory without moving an item.
                        if (ctx.Aborted || (moved == result.Stats.Moved && staged == ctx.Memory.Count)) return;
                    }
                    ShLog.Warn(location + " overflow repeat reached limit " + limit);
                };
            }

            private ActionStep CompileStatement(Statement statement, string path)
            {
                if (statement is IfStatement choice)
                {
                    var branches = choice.Branches.Select(b => (Test: Filter(b.Test), Run: CompileSequence(b.Body, path))).ToArray();
                    return (ctx, result) =>
                    {
                        foreach (var branch in branches)
                        {
                            if (branch.Test != null && !branch.Test(QueryTarget.World(ctx.Event), ctx, null)) continue;
                            branch.Run(ctx, result);
                            break;
                        }
                    };
                }
                if (statement is Take take)
                {
                    var source = Source(take.Source);
                    var to = Addresses(take.To, take.ToOptions);
                    var overflow = take.Overflow;
                    ActionStep run = (ctx, result) => ctx.Executor.RunTake(source, to, overflow, ctx, result);
                    return overflow == Overflow.Repeat ? Repeat(run, take.RepeatLimit, path + ":" + take.Line) : run;
                }
                if (statement is Put put)
                {
                    var what = Selection(put.What);
                    var where = Filter(put.Where);
                    var to = Addresses(put.To, put.ToOptions);
                    var ranking = Rank(put.Options);
                    var overflow = put.Overflow;
                    ActionStep run = (ctx, result) => ctx.Executor.RunPut(what, where, to, ranking, overflow, ctx, result);
                    return overflow == Overflow.Repeat ? Repeat(run, put.RepeatLimit, path + ":" + put.Line) : run;
                }
                if (statement is Forget) return (ctx, _) =>
                {
                    if (ctx.Memory.Count > 0) ShLog.Info("[exec] forget 清空暂存 " + ctx.Memory.Count + " 件");
                    ctx.Memory.Clear();
                };
                if (statement is Within within)
                {
                    var scope = Addresses(within.Scope, within.ScopeOptions);
                    var body = CompileSequence(within.Body, path);
                    return (ctx, result) =>
                    {
                        var spaces = ctx.Executor.Expand(scope, ctx.Executor.Scope(ctx), ctx);
                        if (spaces.Count == 0) { result.Stats.SkippedStatements++; return; }
                        ctx.Scopes.Add(spaces);
                        try { body(ctx, result); }
                        finally { ctx.Scopes.RemoveAt(ctx.Scopes.Count - 1); }
                    };
                }
                if (statement is Verb verb)
                {
                    var target = Source(verb.Target);
                    var action = CompileVerb(verb.VerbKind);
                    return (ctx, result) => ctx.Executor.RunVerb(target, action, ctx, result);
                }
                if (statement is Pin pin)
                {
                    var target = Source(pin.Target);
                    bool state = pin.State;
                    return (ctx, result) => ctx.Executor.RunPin(target, state, ctx, result);
                }
                if (statement is UseOn use)
                {
                    var source = Source(use.Source);
                    var target = Source(use.Target);
                    return (ctx, result) => ctx.Executor.RunUseOn(source, target, ctx, result);
                }
                if (statement is Pour pour)
                {
                    var from = Source(pour.From.Ref);
                    var to = Source(pour.To.Ref);
                    bool faucet = pour.From.Faucet, drain = pour.To.Drain;
                    return (ctx, result) => ctx.Executor.RunPour(from, to, faucet, drain, ctx, result);
                }
                throw new InvalidOperationException(statement.Keyword);
            }

            private Ranking Rank(SelectionOptions options) =>
                new Ranking { Limit = options.Count, Sort = CompileSort(options.Sort, bindingLanguage) };

            private SortStep CompileSort(SortKeySpec sort, ScriptLanguage language)
            {
                if (sort == null || !sort.Specified) return null;
                var key = sort.Path == "basevalue" ? "base_value" : sort.Path;
                var kind = sort.BoundKind ?? FieldKind.Item;
                var definition = fields.Definition(kind, key);
                if (!fields.Sortable(definition)) throw new InvalidOperationException("Cannot sort by " + key);
                BoundMember SortReader(string receiver, string field)
                {
                    var bound = fields.Bind(receiver, field);
                    if (!(fields.Kind(bound.Kind) is CompositeProvider composite)) return bound;
                    var scalar = composite.Get(composite.DefaultKey);
                    return new BoundMember(scalar.Kind, (target, context) =>
                        bound.Read(target, context) is FieldValue v ? scalar.Read(v, context) : null, scalar.ValueCatalog);
                }
                var reader = SortReader(kind, key);
                var compare = ((IOrdered)fields.Kind(reader.Kind)).CompareSame;
                var choices = sort.Alternatives?.Select(a => (a.Receiver,
                    Applies: fields.Applicable(a.Receiver, a.Key), Reader: SortReader(a.Receiver, a.Key),
                    Catalog: SortReader(a.Receiver, a.Key).ValueCatalog ?? fields.Definition(a.Receiver, a.Key).ValueCatalog)).ToArray();
                if (choices != null && choices.Any(c => c.Reader.Kind != reader.Kind))
                {
                    compare = Ordering(choices.Select(c => c.Reader.Kind).Distinct().Select(fields.Kind).ToArray());
                }
                return BuildSort(language, key, kind, reader, choices,
                    reader.ValueCatalog ?? definition.ValueCatalog, sort.Descending, compare);
            }

            private static Comparison<FieldValue> NumericComparison(Dictionary<string, Func<FieldValue, Number?>> conversions)
                => (a, b) => conversions[a.Kind](a).Value.CompareTo(conversions[b.Kind](b).Value);

            private static SortStep BuildSort(ScriptLanguage language, string key, string kind, BoundMember reader,
                (string Receiver, Func<QueryTarget, bool> Applies, BoundMember Reader, string Catalog)[] choices,
                string catalog, bool descending, Comparison<FieldValue> compare)
            {
                FieldValue? Read(GameItem item, QueryTarget ctx)
                {
                    var selected = reader;
                    var source = kind;
                    var labels = catalog;
                    if (choices != null)
                    {
                        selected = null;
                        foreach (var choice in choices)
                        {
                            if (!choice.Applies(ctx)) continue;
                            selected = choice.Reader;
                            source = choice.Receiver;
                            labels = choice.Catalog;
                            break;
                        }
                    }
                    if (selected == null || !ctx.TryResolve(source, out var receiver) ||
                        !(selected.Read(receiver, ctx.Context) is FieldValue value)) return null;
                    return SortValue(value, language, item, key, labels);
                }
                return new SortStep { Read = Read, Compare = descending ? (Comparison<FieldValue>)((x, y) => compare(y, x)) : compare };
            }

            private static FieldValue SortValue(FieldValue value, ScriptLanguage language, GameItem item, string key, string labels)
            {
                if (language == null || value.Kind != FieldKind.String) return value;
                if ((key == "name" || key == "item:name") && item != null && !GeneralHelper.HasCustomName(item))
                    return FieldValue.String(language.Display("items/name", item.identifier));
                return labels == null ? value : FieldValue.String(language.Display(labels, (string)value.Receiver));
            }

            internal static Comparison<FieldValue> Ordering(Provider[] kinds) =>
                kinds.Length == 1 ? ((IOrdered)kinds[0]).CompareSame :
                    NumericComparison(kinds.ToDictionary(k => k.Kind, k => k.AsNumber));

            private SelectionPlan Selection(SelectorSpec spec) => spec == null ? null :
                new SelectionPlan { Items = spec.Items.Select(Path).ToArray() };

            private PathStep Path(NameSpec n)
            {
                if (n == null) return null;
                string root = null;
                if (n.Global) root = "default";
                else if (n.Link == Relation.Inherit && n.Kind == NameKind.Bare &&
                    RootNames.TryResolve(n.Text, out var id, !n.LanguageBound)) root = id;
                return new PathStep
                {
                    Match = Selector.CompileName(n, bindingLanguage), Root = root,
                    RootMatch = n.Modifiers?.Length > 0 ? Selector.CompileName(n, bindingLanguage, true) : null,
                    Link = n.Link, Tail = n.Tail, At = n.At, Cell = n.Cell,
                    Next = Path(n.Next), BeforePane = Path(n.BeforePane), Pane = n.Pane,
                    TabCaption = n.TabCaption, QuotedPane = n.QuotedPane, DeepPane = n.DeepPane,
                    EmptyOnly = n.EmptyOnly, FullOnly = n.FullOnly, Filter = Filter(n.Filter),
                    Exclude = Selection(n.Exclude), Has = Count(n.Has)
                };
            }

            private CountPlan Count(HasSpec spec)
            {
                if (spec == null) return null;
                var op = spec.HasComparison ? spec.Op : CompareOp.GreaterEqual;
                var test = Provider.CompileOperator(op);
                long limit = spec.HasComparison ? spec.Count : 1;
                return new CountPlan
                {
                    Panels = spec.Panels, What = Selection(spec.What),
                    Accept = count => test(((long)count).CompareTo(limit))
                };
            }

            private AddressPlan Address(Addr addr) => new AddressPlan
            {
                Name = Path(addr.Name), Memory = addr.Memory, With = Filter(addr.With),
                Cell = addr.Cell, CellSpecified = addr.CellSpecified,
                Machine = addr.Name != null && addr.Name.Next == null && addr.Name.Kind == NameKind.Bare &&
                    addr.Pane == null && RootNames.Machine(addr.Name.Text)
            };

            private AddressGroup Addresses(Addr[] addresses, SelectionOptions options) => addresses == null ? null :
                new AddressGroup { Paths = addresses.Select(Address).ToArray(), Ranking = Rank(options) };

            private SourcePlan Source(ItemRef source) => source == null ? null : new SourcePlan
            {
                Ranking = Rank(source.Options), What = Selection(source.What), Where = Filter(source.Where), FromMemory = source.FromMemory,
                From = source.FromMemory ? MemorySource : Addresses(source.From, source.FromOptions)
            };

        }
    }
}
