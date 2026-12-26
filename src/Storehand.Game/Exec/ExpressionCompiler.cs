using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Providers;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        private delegate bool RuntimePredicate(QueryTarget target, Context context, Hit hit);
        private delegate FieldValue? ReadValue(QueryTarget target, Context context, Hit hit);

        internal sealed partial class Compiler
        {
            private RuntimePredicate Filter(Cond condition)
            {
                if (condition == null) return null;
                if (condition is CondAnd and)
                {
                    var left = Filter(and.Left);
                    var right = Filter(and.Right);
                    return (t, c, h) => left(t, c, h) && right(t, c, h);
                }
                if (condition is CondOr or)
                {
                    var left = Filter(or.Left);
                    var right = Filter(or.Right);
                    return (t, c, h) => left(t, c, h) || right(t, c, h);
                }
                if (condition is CondNot not)
                {
                    var inner = Filter(not.Inner);
                    return (t, c, h) => !inner(t, c, h);
                }
                if (condition.Alternatives != null)
                {
                    var choices = condition.Alternatives.Select(a =>
                        (Applies: fields.Applicable(a.Receiver, a.Key), Test: Filter(a.Test))).ToArray();
                    return (t, c, h) =>
                    {
                        foreach (var choice in choices)
                            if (choice.Applies(t)) return choice.Test(t, c, h);
                        return false;
                    };
                }
                if (condition is CondCompare cmp && (cmp.RightField != null || cmp.RightAggregate != null))
                    return Expression(cmp);
                if (condition.Aggregate != null)
                {
                    var read = Aggregate(condition.Aggregate);
                    var tests = condition.Aggregate.ResultKinds.ToDictionary(k => k,
                        k => CondEvaluator.CompileValue(condition, fields.Kind(k), false));
                    return (t, c, h) => read(t, c, h) is FieldValue v && tests[v.Kind](v);
                }
                var predicate = conditions.Compile(condition);
                return (t, c, h) => predicate(t);
            }

            // Dynamic projections (e.g. tag slots) have existential comparison semantics on either side.
            private static bool MatchValues(FieldValue value, Func<FieldValue, IEnumerable<FieldValue>> project,
                Func<FieldValue, bool> test, bool negate)
            {
                bool any = false;
                foreach (var candidate in project(value))
                {
                    any = true;
                    if (test(candidate) != negate) return !negate;
                }
                return any && negate;
            }

            private ReadValue Field(CondCompare field)
            {
                if (field.Alternatives == null)
                {
                    var read = conditions.CompileReader(field.Path);
                    return (t, c, h) => read(t);
                }
                var choices = field.Alternatives.Select(a => (Applies: fields.Applicable(a.Receiver, a.Key),
                    Read: conditions.CompileReader(((CondCompare)a.Test).Path))).ToArray();
                return (t, c, h) =>
                {
                    foreach (var choice in choices)
                        if (choice.Applies(t)) return choice.Read(t);
                    return null;
                };
            }

            private RuntimePredicate Expression(CondCompare cmp)
            {
                var left = cmp.Aggregate == null ? Field(cmp) : Aggregate(cmp.Aggregate);
                var right = cmp.RightAggregate == null ? Field(cmp.RightField) : Aggregate(cmp.RightAggregate);
                var compare = Binary(cmp.Op);
                var project = cmp.Path?.Projection;
                var other = cmp.RightField?.Path.Projection;
                if (project == null && other == null)
                    return (t, c, h) => left(t, c, h) is FieldValue a && right(t, c, h) is FieldValue b && compare(a, b);

                bool negate = cmp.Op == CompareOp.NotEqual;
                return (t, c, h) =>
                {
                    if (!(left(t, c, h) is FieldValue a) || !(right(t, c, h) is FieldValue b)) return false;
                    bool Test(FieldValue x) => other == null ? compare(x, b) :
                        MatchValues(b, other, y => compare(x, y), negate);
                    return project == null ? Test(a) : MatchValues(a, project, Test, negate);
                };
            }

            private Func<FieldValue, FieldValue, bool> Binary(CompareOp op)
            {
                var test = Provider.CompileOperator(op);
                var kinds = fields.Kinds.ToDictionary(k => k.Kind,
                    k => (Order: (k as IOrdered)?.CompareSame, Number: k.AsNumber, Text: k.AsString));
                Number? Numeric(FieldValue v)
                {
                    var kind = kinds[v.Kind];
                    if (kind.Number != null) return kind.Number(v);
                    if (kind.Text != null && CondEvaluator.TryNumber(kind.Text(v), out var n)) return n;
                    return null;
                }
                return (a, b) =>
                {
                    var first = kinds[a.Kind];
                    var second = kinds[b.Kind];
                    if (a.Kind == b.Kind && first.Order != null) return test(first.Order(a, b));
                    if (first.Number == null && second.Number == null && first.Text != null && second.Text != null)
                        return test(string.CompareOrdinal(first.Text(a), second.Text(b)));
                    if (Numeric(a) is Number x && Numeric(b) is Number y) return test(x.CompareTo(y));
                    return op == CompareOp.NotEqual && (a.Kind == FieldKind.String || b.Kind == FieldKind.String);
                };
            }
        }
    }
}
