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
    internal sealed partial class CondEvaluator
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);
        private readonly FieldRegistry _fields;

        public CondEvaluator(FieldRegistry fields)
        {
            _fields = fields;
        }

        internal readonly struct EvalContext
        {
            public readonly FieldScope Scope;
            public readonly GameItem Item;
            public readonly GameItem Container;
            public readonly int Depth;
            public readonly GameEvent Event;
            public readonly GameInventory Inventory;

            public EvalContext(FieldScope scope, GameItem item, GameItem container, int depth)
                : this(scope, item, container, depth, null)
            {
            }

            public EvalContext(FieldScope scope, GameItem item, GameItem container, int depth, GameEvent evt, GameInventory inventory = null)
            {
                Scope = scope;
                Item = item;
                Container = container;
                Depth = depth;
                Event = evt;
                Inventory = inventory;
            }
        }

        public bool EvalWorld(Cond cond)
        {
            return EvalWorld(cond, null);
        }

        public bool EvalWorld(Cond cond, GameEvent evt)
        {
            return Eval(cond, new EvalContext(FieldScope.World, null, null, 0, evt));
        }

        public bool EvalItem(Cond cond, GameItem item)
        {
            return EvalItem(cond, item, null);
        }

        public bool EvalItem(Cond cond, GameItem item, GameEvent evt)
        {
            if (item == null) return false;
            return Eval(cond, new EvalContext(FieldScope.Item, item, null, 0, evt));
        }

        public bool EvalContainer(Cond cond, GameInventory inventory)
        {
            return EvalContainer(cond, inventory, null);
        }

        public bool EvalContainer(Cond cond, GameInventory inventory, GameEvent evt)
        {
            if (inventory == null) return false;
            GameItem owner = inventory.parent as GameItem;
            return Eval(cond, new EvalContext(FieldScope.Container, null, owner, 0, evt));
        }

        public bool Eval(Cond cond, in EvalContext ctx)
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
            if (path != null && (path.Key != null || (path.Name == "feature" && path.Language != null)))
                return EvalQuery(cond, path, ctx.Item ?? ctx.Container);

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

        private bool EvalCompare(CondCompare cmp, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(cmp.Path, in ctx, out value)) return false;
            if (cmp.ImplicitTrue) return ToBool(value);
            return Compare(value, cmp.Op, cmp.Value);
        }

        private bool EvalLike(CondLike like, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(like.Path, in ctx, out value)) return false;
            string pattern = LikePattern(like.Pattern);
            return MatchString(value, pattern, true);
        }

        private bool EvalRegexp(CondRegexp regexp, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(regexp.Path, in ctx, out value)) return false;
            return MatchString(value, regexp.Pattern, false);
        }

        private bool EvalIn(CondIn @in, in EvalContext ctx)
        {
            FieldValue value;
            if (!TryRead(@in.Path, in ctx, out value)) return false;
            for (int i = 0; i < @in.Values.Length; i++)
            {
                if (Compare(value, CompareOp.Equal, @in.Values[i])) return true;
            }
            return false;
        }

        private bool TryRead(FieldPath path, in EvalContext ctx, out FieldValue value)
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

            if (ctx.Inventory != null)
            {
                switch (path.Name)
                {
                    case "free": value = FieldValue.Int(ContainerFieldProvider.FreeSpace(ctx.Inventory)); return true;
                    case "locked": value = FieldValue.Bool(ctx.Inventory.IsInsertLocked()); return true;
                    case "kind": value = FieldValue.String(ctx.Inventory is GameGridInventory ? "grid" : "slot"); return true;
                }
            }
            if (path.Name == "depth" && ctx.Scope != FieldScope.World)
            {
                value = FieldValue.Int(ctx.Depth);
                return true;
            }
            FieldContext fctx = ctx.Scope == FieldScope.Container
                ? FieldContext.ForContainer(ctx.Container, ctx.Depth)
                : FieldContext.ForItem(ctx.Item, ctx.Depth);
            if (ctx.Scope == FieldScope.World) fctx = FieldContext.World();

            return _fields.TryGet(in fctx, path.Scope == null ? path.Name : path.Scope + ":" + path.Name, out value);
        }

        private static bool Compare(FieldValue field, CompareOp op, ValueLiteral literal)
        {
            if (literal == null) return false;

            if (field.Kind == FieldKind.Set)
            {
                bool contains = SetContains(field, literal.Text);
                switch (op)
                {
                    case CompareOp.Equal: return contains;
                    case CompareOp.NotEqual: return !contains;
                    default: return false;
                }
            }

            bool leftText = field.Kind == FieldKind.String;
            bool rightText = literal.Kind == ValueKind.String || literal.Kind == ValueKind.Identifier;
            if (leftText && rightText)
                return Apply(string.CompareOrdinal(field.StringValue, literal.Text), op);

            long left = field.Kind == FieldKind.Bool ? (field.BoolValue ? 1 : 0) : field.LongValue;
            long right = literal.Kind == ValueKind.Bool ? (literal.BoolValue ? 1 : 0) : literal.IntValue;
            bool leftInt = field.Kind != FieldKind.Float;
            bool rightInt = literal.Kind == ValueKind.Int || literal.Kind == ValueKind.Bool;
            double x = field.FloatValue, y = LiteralNumber(literal);
            if (leftText && !ParseNumber(field.StringValue, out leftInt, out left, out x)) return op == CompareOp.NotEqual;
            if (rightText && !ParseNumber(literal.Text, out rightInt, out right, out y)) return op == CompareOp.NotEqual;
            if (leftInt && rightInt) return Apply(left.CompareTo(right), op);
            return Apply((leftInt ? left : x).CompareTo(rightInt ? right : y), op);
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

        private static bool Apply(int cmp, CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return cmp == 0;
                case CompareOp.NotEqual: return cmp != 0;
                case CompareOp.Less: return cmp < 0;
                case CompareOp.LessEqual: return cmp <= 0;
                case CompareOp.Greater: return cmp > 0;
                case CompareOp.GreaterEqual: return cmp >= 0;
            }
            return false;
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

        private static bool SetContains(FieldValue field, string text)
        {
            if (field.SetValue == null || text == null) return false;
            foreach (string item in field.SetValue)
            {
                if (string.Equals(item, text, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool ToBool(FieldValue value)
        {
            if (value.Kind == FieldKind.Bool) return value.BoolValue;
            if (value.IsNumeric) return value.AsDouble() != 0;
            if (value.Kind == FieldKind.Set) return value.SetValue != null && value.SetValue.Count > 0;
            return !string.IsNullOrEmpty(value.StringValue);
        }

        private static bool MatchString(FieldValue value, string pattern, bool isLike)
        {
            if (value.Kind == FieldKind.Set && value.SetValue != null)
            {
                foreach (string item in value.SetValue)
                {
                    if (MatchText(item, pattern, isLike)) return true;
                }
                return false;
            }
            return value.Kind == FieldKind.String && MatchText(value.StringValue ?? "", pattern, isLike);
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
