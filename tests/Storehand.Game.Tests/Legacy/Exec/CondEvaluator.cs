using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Events;
using Storehand.Providers;

namespace Storehand.Game
{
    /// <summary>
    /// Evaluates `when` / `where` / `with` conditions against the field registry. Shared by the
    /// runtime executor; kept separate from execution so the interpreter has no dependency on
    /// the old block executor.
    /// </summary>
    internal sealed partial class LegacyCondEvaluator
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);
        private readonly LegacyFieldRegistry _fields;

        public LegacyCondEvaluator(LegacyFieldRegistry fields)
        {
            _fields = fields;
        }

        public bool EvalWorld(Cond cond)
        {
            return EvalWorld(cond, null);
        }

        public bool EvalWorld(Cond cond, GameEvent evt)
        {
            return Eval(cond, LegacyQueryTarget.World(evt));
        }

        public bool EvalItem(Cond cond, GameItem item)
        {
            return EvalItem(cond, item, null);
        }

        public bool EvalItem(Cond cond, GameItem item, GameEvent evt)
        {
            if (item == null) return false;
            return Eval(cond, LegacyQueryTarget.ForItem(item, 0, evt));
        }

        public bool EvalContainer(Cond cond, GameInventory inventory)
        {
            return EvalContainer(cond, inventory, null);
        }

        public bool EvalContainer(Cond cond, GameInventory inventory, GameEvent evt)
        {
            if (inventory == null) return false;
            GameItem owner = inventory.parent as GameItem;
            return Eval(cond, LegacyQueryTarget.ForSelection(owner, inventory, 0, evt));
        }

        public bool Eval(Cond cond, in LegacyQueryTarget ctx)
        {
            if (cond == null) return true;

            var and = cond as CondAnd;
            if (and != null) return Eval(and.Left, in ctx) && Eval(and.Right, in ctx);

            var or = cond as CondOr;
            if (or != null) return Eval(or.Left, in ctx) || Eval(or.Right, in ctx);

            var not = cond as CondNot;
            if (not != null) return !Eval(not.Inner, in ctx);

            var path = (cond as CondCompare)?.Path ?? (cond as CondIn)?.Path ??
                (cond as CondLike)?.Path ?? (cond as CondRegexp)?.Path;
            if (cond is CondIn membership && membership.Mode != Membership.In)
                return EvalMembership(membership, in ctx);
            if (path?.Projection != null)
                return TryRead(path, in ctx, out var root) && MatchValues(cond, path.Projection(root));

            var cmp = cond as CondCompare;
            if (cmp != null) return EvalCompare(cmp, in ctx);

            var like = cond as CondLike;
            if (like != null) return EvalLike(like, in ctx);

            var regexp = cond as CondRegexp;
            if (regexp != null) return EvalRegexp(regexp, in ctx);

            var @in = cond as CondIn;
            if (@in != null) return EvalIn(@in, in ctx);

            return false;
        }

        private bool EvalCompare(CondCompare cmp, in LegacyQueryTarget ctx)
        {
            FieldValue value;
            if (!TryRead(cmp.Path, in ctx, out value)) return false;
            if (cmp.ImplicitTrue) return _fields.Kind(value.Kind).AsBool?.Invoke(value) == true;
            return Compare(value, cmp.Op, cmp.Value, _fields.Kind(value.Kind));
        }

        private bool EvalLike(CondLike like, in LegacyQueryTarget ctx)
        {
            FieldValue value;
            if (!TryRead(like.Path, in ctx, out value)) return false;
            string pattern = LikePattern(like.Pattern);
            return MatchString(value, pattern, true);
        }

        private bool EvalRegexp(CondRegexp regexp, in LegacyQueryTarget ctx)
        {
            FieldValue value;
            if (!TryRead(regexp.Path, in ctx, out value)) return false;
            return MatchString(value, regexp.Pattern, false);
        }

        private bool EvalIn(CondIn @in, in LegacyQueryTarget ctx)
        {
            FieldValue value;
            if (!TryRead(@in.Path, in ctx, out value)) return false;
            for (int i = 0; i < @in.Values.Length; i++)
            {
                if (Compare(value, CompareOp.Equal, @in.Values[i], _fields.Kind(value.Kind))) return true;
            }
            return false;
        }

        private bool TryRead(FieldPath path, in LegacyQueryTarget ctx, out FieldValue value)
        {
            value = default(FieldValue);
            if (path == null) return false;
            if (path.IsEventField)
            {
                // Event fields are read from this run's snapshot only; without an event
                // context or for an unsupported field the condition stays false.
                if (ctx.Event == null) return false;
                switch (path.Name)
                {
                    case "location":
                        // Only the four afterhour arrive/leave hooks expose event.location;
                        // every other event/test has no event fields and stays false.
                        if (!ctx.Event.HasLocation) return false;
                        value = FieldValue.String(ctx.Event.Location);
                        return true;
                    default:
                        return false;
                }
            }

            if (path.BoundKind == null)
                return _fields.TryGet(in ctx, path.Namespace == null ? path.Name : path.Namespace + ":" + path.Name, out value);
            if (!ctx.TryResolve(path.BoundKind, out value)) return false;
            foreach (var step in path.Steps)
            {
                var next = step.Read(value, ctx.Context);
                if (!next.HasValue) return false;
                value = next.Value;
            }
            return true;
        }

        private static bool Apply(int sign, CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return sign == 0;
                case CompareOp.NotEqual: return sign != 0;
                case CompareOp.Greater: return sign > 0;
                case CompareOp.Less: return sign < 0;
                case CompareOp.GreaterEqual: return sign >= 0;
                case CompareOp.LessEqual: return sign <= 0;
                default: throw new ArgumentOutOfRangeException(nameof(op));
            }
        }

        private bool Compare(FieldValue field, CompareOp op, ValueLiteral literal, Provider kind = null)
        {
            if (literal == null) return false;

            kind ??= _fields.Kind(field.Kind);
            if (kind.Kind == FieldKind.Percent && literal.Kind == ValueKind.Percent)
            {
                var percent = (PercentValue)field.Receiver;
                return percent.HasPercentage && Apply(percent.Percentage.CompareTo(literal.Number), op);
            }
            if (kind is IMembership membership)
            {
                bool found = membership.Has(field, literal.Text);
                return op == CompareOp.Equal ? found : op == CompareOp.NotEqual && !found;
            }

            bool rightText = literal.Kind == ValueKind.String || literal.Kind == ValueKind.Identifier;
            if (kind is IOrdered ordered)
            {
                if (kind.Kind == FieldKind.String && rightText)
                    return Apply(ordered.CompareSame(field, FieldValue.String(literal.Text)), op);
                if (kind.Kind == FieldKind.Int && literal.Kind == ValueKind.Int)
                    return Apply(ordered.CompareSame(field, FieldValue.Int(literal.IntValue)), op);
                if (kind.Kind == FieldKind.Float && literal.Kind == ValueKind.Decimal)
                    return Apply(ordered.CompareSame(field, FieldValue.Float(literal.Number)), op);
            }
            var text = kind.AsString?.Invoke(field);
            if (text != null && rightText)
                return Apply(string.CompareOrdinal(text, literal.Text), op);

            Number a, b;
            if (kind.AsNumber?.Invoke(field) is Number number) a = number;
            else if (text == null) return false;
            else if (!TryNumber(text, out a)) return op == CompareOp.NotEqual;
            if (rightText)
            {
                if (!TryNumber(literal.Text, out b)) return op == CompareOp.NotEqual;
            }
            else if (literal.Kind == ValueKind.Int) b = new Number(literal.IntValue);
            else if (literal.Kind == ValueKind.Bool) b = new Number(literal.BoolValue ? 1L : 0L);
            else b = new Number(LiteralNumber(literal));
            return Apply(a.CompareTo(b), op);
        }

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

        private bool ToBool(FieldValue value) => _fields.Kind(value.Kind).AsBool?.Invoke(value) == true;

        private bool MatchString(FieldValue value, string pattern, bool isLike)
        {
            if (value.Kind == FieldKind.Set && value.Receiver is System.Collections.Generic.IReadOnlyCollection<string> entries)
            {
                foreach (string item in entries)
                {
                    if (MatchText(item, pattern, isLike)) return true;
                }
                return false;
            }
            return MatchText(_fields.Kind(value.Kind).AsString?.Invoke(value), pattern, isLike);
        }

        private static bool MatchText(string text, string pattern, bool isLike)
        {
            if (text == null) return false;
            try
            {
                if (isLike) return Regex.IsMatch(text, pattern, RegexOptions.None, RegexTimeout);
                return Regex.IsMatch(text, "^(?:" + pattern + ")$", RegexOptions.None, RegexTimeout);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
