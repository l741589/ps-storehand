using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Events;
using Storehand.Providers;

namespace Storehand.Game
{
    internal delegate bool TargetPredicate(QueryTarget target);

    internal sealed class CondEvaluator
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);
        private readonly FieldRegistry _fields;

        public CondEvaluator(FieldRegistry fields)
        {
            _fields = fields;
        }


#if STOREHAND_DEV_BUILD
        public bool EvalWorld(Cond cond)
        {
            return EvalWorld(cond, null);
        }

        public bool EvalWorld(Cond cond, GameEvent evt)
        {
            return Eval(cond, QueryTarget.World(evt));
        }

        public bool EvalItem(Cond cond, GameItem item)
        {
            return EvalItem(cond, item, null);
        }

        public bool EvalItem(Cond cond, GameItem item, GameEvent evt)
        {
            if (item == null) return false;
            return Eval(cond, QueryTarget.ForItem(item, 0, evt));
        }

        public bool EvalContainer(Cond cond, GameInventory inventory)
        {
            return EvalContainer(cond, inventory, null);
        }

        public bool EvalContainer(Cond cond, GameInventory inventory, GameEvent evt)
        {
            if (inventory == null) return false;
            GameItem owner = inventory.parent as GameItem;
            return Eval(cond, QueryTarget.ForSelection(owner, inventory, 0, evt));
        }

        public bool Eval(Cond cond, in QueryTarget ctx) => Compile(cond)(ctx);

        internal bool MatchValues(Cond cond, IEnumerable<FieldValue> values) => CompileProjection(cond)(values);
#endif

        internal TargetPredicate Compile(Cond cond)
        {
            if (cond == null) return _ => true;
            if (cond is CondAnd and)
            {
                var left = Compile(and.Left);
                var right = Compile(and.Right);
                return target => left(target) && right(target);
            }
            if (cond is CondOr or)
            {
                var left = Compile(or.Left);
                var right = Compile(or.Right);
                return target => left(target) || right(target);
            }
            if (cond is CondNot not)
            {
                var inner = Compile(not.Inner);
                return target => !inner(target);
            }

            var path = (cond as CondCompare)?.Path ?? (cond as CondIn)?.Path ??
                (cond as CondLike)?.Path ?? (cond as CondRegexp)?.Path;
            var read = CompileReader(path);
            var project = path.Projection;
            Func<FieldValue, bool> test;
            if (project != null)
            {
                var match = CompileProjection(cond);
                test = value => match(project(value));
            }
            else
            {
                var kind = path.IsEventField ? FieldKind.String : path.Steps.LastOrDefault()?.Kind;
                test = kind == null ? Dispatch(cond, false) : CompileValue(cond, _fields.Kind(kind), false);
            }
            return target => read(target) is FieldValue value && test(value);
        }

        private Func<QueryTarget, FieldValue?> CompileReader(FieldPath path)
        {
            if (path.IsEventField)
            {
                if (path.Name != "location") return _ => null;
                return t => t.Event?.HasLocation == true ? FieldValue.String(t.Event.Location) : (FieldValue?)null;
            }
            string root = path.BoundKind;
            if (root == null)
            {
#if STOREHAND_DEV_BUILD
                // Core-only probes can supply paths without game binding.
                string key = path.Namespace == null ? path.Name : path.Namespace + ":" + path.Name;
                return CompileProbe(key);
#else
                throw new InvalidOperationException("Unbound field: " + path.Text);
#endif
            }
            var steps = path.Steps.ToArray();
            return target =>
            {
                if (!target.TryResolve(root, out var value)) return null;
                foreach (var step in steps)
                {
                    var next = step.Read(value, target.Context);
                    if (!next.HasValue) return null;
                    value = next.Value;
                }
                return value;
            };
        }

#if STOREHAND_DEV_BUILD
        // Isolate the test-only registry lookup from the closure of every bound reader.
        private Func<QueryTarget, FieldValue?> CompileProbe(string key)
        {
            var candidates = new List<(string Kind, BoundMember Reader)>();
            foreach (var provider in _fields.Kinds)
            {
                string kind = provider.Kind;
                if (_fields.Has(kind, key)) candidates.Add((kind, _fields.Bind(kind, key)));
            }
            return target =>
            {
                BoundMember reader = null;
                FieldValue receiver = default;
                foreach (var candidate in candidates)
                {
                    if (!target.TryResolve(candidate.Kind, out var item)) continue;
                    if (reader != null) return null;
                    reader = candidate.Reader;
                    receiver = item;
                }
                return reader?.Read(receiver, target.Context);
            };
        }
#endif

        private Func<IEnumerable<FieldValue>, bool> CompileProjection(Cond cond)
        {
            bool negate = cond is CondCompare cmp && cmp.Op == CompareOp.NotEqual;
            var test = Dispatch(cond, negate);
            return values =>
            {
                bool any = false;
                foreach (var value in values)
                {
                    any = true;
                    if (test(value)) return !negate;
                }
                return any && negate;
            };
        }

        private Func<FieldValue, bool> Dispatch(Cond cond, bool negate)
        {
            if (cond is CondLike || cond is CondRegexp)
            {
                var match = CompileValue(cond, _fields.Kind(FieldKind.String), false);
                return value => value.Kind == FieldKind.String && match(value);
            }
            var tests = new Dictionary<string, Func<FieldValue, bool>>();
            foreach (var kind in _fields.Kinds)
                tests.Add(kind.Kind, CompileValue(cond, kind, negate));
            return value => tests[value.Kind](value);
        }

        private static Func<FieldValue, bool> CompileValue(Cond cond, Provider kind, bool negate)
        {
            if (cond is CondCompare cmp)
            {
                if (cmp.ImplicitTrue) return kind.AsBool ?? (_ => false);
                return Comparison(kind, negate ? CompareOp.Equal : cmp.Op, cmp.Value);
            }
            if (cond is CondIn list)
            {
                var mode = list.Mode;
                if (mode == Membership.In)
                {
                    var tests = new Func<FieldValue, bool>[list.Values.Length];
                    for (int i = 0; i < tests.Length; i++)
                        tests[i] = Comparison(kind, CompareOp.Equal, list.Values[i]);
                    return value =>
                    {
                        foreach (var test in tests) if (test(value)) return true;
                        return false;
                    };
                }
                if (!(kind is IMembership membership)) return _ => false;
                var has = membership.Has;
                var keys = list.Values.Select(v => v.Text).ToArray();
                return value =>
                {
                    foreach (var key in keys)
                    {
                        bool found = has(value, key);
                        if (mode == Membership.All && !found) return false;
                        if (mode != Membership.All && found) return mode == Membership.Any;
                    }
                    return mode != Membership.Any;
                };
            }
            var pattern = cond is CondLike like ? LikePattern(like.Pattern) : "^(?:" + ((CondRegexp)cond).Pattern + ")$";
            Regex regex;
            try { regex = new Regex(pattern, RegexOptions.None, RegexTimeout); }
            catch (ArgumentException) { return _ => false; }
            bool Match(string text)
            {
                try { return text != null && regex.IsMatch(text); }
                catch (RegexMatchTimeoutException) { return false; }
            }
            if (kind.Kind == FieldKind.Set)
                return value =>
                {
                    foreach (var text in (IReadOnlyCollection<string>)value.Receiver)
                        if (Match(text)) return true;
                    return false;
                };
            var read = kind.AsString;
            if (read == null) return _ => false;
            return value => Match(read(value));
        }

        private static Func<FieldValue, bool> Comparison(Provider kind, CompareOp op, ValueLiteral literal)
        {
            if (literal == null) return _ => false;
            var custom = kind.CompileCompare(op, literal);
            if (custom != null) return custom;
            string text = literal.Text;
            if (kind is IMembership membership)
            {
                var has = membership.Has;
                if (op == CompareOp.Equal) return v => has(v, text);
                if (op == CompareOp.NotEqual) return v => !has(v, text);
                return _ => false;
            }

            var test = Provider.CompileOperator(op);
            bool rightText = literal.Kind == ValueKind.String || literal.Kind == ValueKind.Identifier;
            if (kind is IOrdered ordered)
            {
                if (rightText && kind.Kind == FieldKind.String)
                    return Ordered(ordered.CompareSame, test, FieldValue.String(text));
                if (literal.Kind == ValueKind.Int && kind.Kind == FieldKind.Int)
                    return Ordered(ordered.CompareSame, test, FieldValue.Int(literal.IntValue));
                if (literal.Kind == ValueKind.Decimal && kind.Kind == FieldKind.Float)
                    return Ordered(ordered.CompareSame, test, FieldValue.Float(literal.Number));
            }

            var readText = kind.AsString;
            if (rightText && readText != null)
                return value => test(string.CompareOrdinal(readText(value), text));

            Number right;
            bool unequal = op == CompareOp.NotEqual;
            var readNumber = kind.AsNumber;
            if (rightText)
            {
                if (!TryNumber(text, out right))
                    return value => unequal && readNumber?.Invoke(value) != null;
            }
            else if (literal.Kind == ValueKind.Int) right = new Number(literal.IntValue);
            else if (literal.Kind == ValueKind.Bool) right = new Number(literal.BoolValue ? 1L : 0L);
            else right = new Number(LiteralNumber(literal));

            if (readNumber != null)
                return value => readNumber(value) is Number n && test(n.CompareTo(right));
            if (readText != null)
                return value => TryNumber(readText(value), out var n) ? test(n.CompareTo(right)) : unequal;
            return _ => false;
        }

        private static Func<FieldValue, bool> Ordered(Comparison<FieldValue> compare, Func<int, bool> test,
            FieldValue right) => value => test(compare(value, right));

        private static bool TryNumber(string text, out Number value)
        {
            bool ok = ParseNumber(text, out bool integer, out long n, out double real);
            value = integer ? new Number(n) : new Number(real);
            return ok;
        }

        private static bool ParseNumber(string text, out bool integral, out long integer, out double number)
        {
            number = 0;
            const NumberStyles sign = NumberStyles.AllowLeadingSign;
            integral = long.TryParse(text, sign, CultureInfo.InvariantCulture, out integer);
            if (string.IsNullOrEmpty(text) || text.IndexOf((char)0) >= 0) return false;
            return integral || (double.TryParse(text, sign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out number) && !double.IsInfinity(number) && !double.IsNaN(number));
        }

        private static string LikePattern(string pattern)
        {
            var result = new StringBuilder(@"\A");
            for (int i = 0; i < pattern.Length; i++)
            {
                char ch = pattern[i];
                if (ch == '\\' && i + 1 < pattern.Length && (pattern[i + 1] == '%' || pattern[i + 1] == '_'))
                    result.Append(pattern[++i]);
                else result.Append(ch == '%' ? ".*" : ch == '_' ? "." : Regex.Escape(ch.ToString()));
            }
            return result.Append(@"\z").ToString();
        }

        private static double LiteralNumber(ValueLiteral literal)
        {
            switch (literal.Kind)
            {
                case ValueKind.Int: return literal.IntValue;
                case ValueKind.Decimal: return literal.Number;
                case ValueKind.Volume:
                    switch (literal.Unit)
                    {
                        case VolumeUnit.Liter: return literal.Number * 1000000d;
                        case VolumeUnit.Milliliter: return literal.Number * 1000d;
                        default: return literal.Number;
                    }
                case ValueKind.Percent: return literal.Number;
                default: return 0d;
            }
        }
    }
}
