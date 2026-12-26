using System;
using System.Collections.Generic;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    /// <summary>Trigger words (spec v0.41, section 8.4).</summary>
    public enum TimingWord
    {
        Before = 0,
        On = 1,
        After = 2
    }

    /// <summary>Comparison operators of `where` / `with` / `when` (spec section 8.2).</summary>
    public enum CompareOp
    {
        Equal = 0,
        NotEqual = 1,
        Less = 2,
        LessEqual = 3,
        Greater = 4,
        GreaterEqual = 5
    }

    public enum Overflow
    {
        Skip = 0,
        Stop = 1,
        Repeat = 2
    }

    /// <summary>Set of concrete ModHook names a block is bound to (spec section 11).</summary>
    public sealed class EventMask
    {
        private readonly List<string> _hooks = new List<string>();

        public IReadOnlyList<string> Hooks
        {
            get { return _hooks; }
        }

        public int Count
        {
            get { return _hooks.Count; }
        }

        public bool Contains(string hook)
        {
            for (int i = 0; i < _hooks.Count; i++)
            {
                if (string.Equals(_hooks[i], hook, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public void Add(string hook)
        {
            if (string.IsNullOrEmpty(hook)) return;
            if (!Contains(hook)) _hooks.Add(hook);
        }

        public void AddRange(IEnumerable<string> hooks)
        {
            if (hooks == null) return;
            foreach (string hook in hooks) Add(hook);
        }

        public string[] ToArray()
        {
            return _hooks.ToArray();
        }

        public override string ToString()
        {
            return "{" + string.Join(", ", _hooks.ToArray()) + "}";
        }
    }

    public sealed class FieldPath
    {
        /// <summary>Optional provider (mod) prefix, e.g. `mymod` in `mymod:mana`.</summary>
        public string Namespace;
        public string Name;
        public string BoundKind;
        public bool IsEventField;
        public readonly List<string> Segments = new List<string>();
        public string Key { get => Segments.Count == 0 ? null : Segments[0]; set => Segments[0] = value; }
        public string Member => Segments.Count > 1 ? Segments[1] : null;
        public readonly List<Fields.BoundMember> Steps = new List<Fields.BoundMember>();
        public Func<Fields.FieldValue, IEnumerable<Fields.FieldValue>> Projection;
        public ScriptLanguage Language;
        public int Line;
        public int Column;

        public string Text
        {
            get
            {
                string prefix = IsEventField ? "event." : (Namespace == null ? string.Empty : Namespace + ":");
                return prefix + Name + (Segments.Count == 0 ? "" : "." + string.Join(".", Segments));
            }
        }

        public override string ToString()
        {
            return Text;
        }
    }

    public enum ValueKind
    {
        Int = 0,
        Decimal,
        Volume,
        Percent,
        String,
        Bool,
        Identifier
    }

    /// <summary>A literal value in a condition (spec section 4.4 `value`).</summary>
    public sealed class ValueLiteral
    {
        public ValueLiteral Copy() => (ValueLiteral)MemberwiseClone();
        public ValueKind Kind;
        /// <summary>String value, identifier name or the raw number text.</summary>
        public string Text;
        public long IntValue;
        /// <summary>Number before the unit for Decimal / Volume / Percent.</summary>
        public double Number;
        public VolumeUnit Unit;
        public bool BoolValue;
        public int Line;
        public int Column;

        public static ValueLiteral Int(long value, string text, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Int,
                IntValue = value,
                Number = value,
                Text = text,
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral Decimal(double value, string text, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Decimal,
                Number = value,
                Text = text,
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral Volume(double value, VolumeUnit unit, string text, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Volume,
                Number = value,
                Unit = unit,
                Text = text,
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral Percent(double value, string text, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Percent,
                Number = value,
                Text = text,
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral String(string value, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.String,
                Text = value ?? string.Empty,
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral BoolLiteral(bool value, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Bool,
                BoolValue = value,
                Text = value ? "true" : "false",
                Line = line,
                Column = column
            };
        }

        public static ValueLiteral IdentifierValue(string name, int line, int column)
        {
            return new ValueLiteral
            {
                Kind = ValueKind.Identifier,
                Text = name ?? string.Empty,
                Line = line,
                Column = column
            };
        }

        /// <summary>Volume literals converted to game units: L = 10^6, ml = 10^3, ul = 1.</summary>
        public long VolumeUnits()
        {
            switch (Unit)
            {
                case VolumeUnit.Liter:
                    return (long)Math.Round(Number * 1000000.0);
                case VolumeUnit.Milliliter:
                    return (long)Math.Round(Number * 1000.0);
                case VolumeUnit.Microliter:
                    return (long)Math.Round(Number);
                default:
                    return (long)Math.Round(Number);
            }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case ValueKind.String: return "\"" + Text + "\"";
                case ValueKind.Identifier: return Text;
                case ValueKind.Bool: return BoolValue ? "true" : "false";
                default: return Text ?? Number.ToString();
            }
        }
    }

    public abstract class Cond
    {
        public AggregateCall Aggregate;
        public (string Receiver, string Key, Cond Test)[] Alternatives;
        public int Line;
        public int Column;
    }

    public sealed class CondAnd : Cond
    {
        public Cond Left;
        public Cond Right;
    }

    public sealed class CondOr : Cond
    {
        public Cond Left;
        public Cond Right;
    }

    public sealed class CondNot : Cond
    {
        public Cond Inner;
    }


    /// <summary>`path (= | != | > | >= | < | <=) value`; a bare path becomes `= true`.</summary>
    public sealed class CondCompare : Cond
    {
        public FieldPath Path;
        public CompareOp Op;
        public ValueLiteral Value;
        public AggregateCall RightAggregate;
        public CondCompare RightField;
        public bool ImplicitTrue;
    }

    /// <summary>`path like "pattern"`.</summary>
    public sealed class CondLike : Cond
    {
        public FieldPath Path;
        public string Pattern;
    }

    /// <summary>`path regexp "pattern"`.</summary>
    public sealed class CondRegexp : Cond
    {
        public FieldPath Path;
        public string Pattern;
    }

    /// <summary>In compares candidate values. Any, All and None test set membership.</summary>
    public enum Membership { In, Any, All, None }

    public sealed class CondIn : Cond
    {
        public Membership Mode;
        public FieldPath Path;
        public ValueLiteral[] Values = new ValueLiteral[0];
    }
}
