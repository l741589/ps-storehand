using System;
using System.Collections.Generic;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    /// <summary>Trigger words (spec v0.30, section 8.4).</summary>
    public enum TimingWord
    {
        VeryBefore = 0,
        Before = 1,
        On = 2,
        After = 3,
        VeryAfter = 4,
        Init = 5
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
        Stop = 1
    }

    public enum SlotKind
    {
        Auto = 0,
        Keep = 1,
        Index = 2,
        At = 3
    }

    /// <summary>`slot auto | keep | index n | at x y` (spec section 7.6).</summary>
    public readonly struct SlotSpec
    {
        public readonly SlotKind Kind;
        public readonly int Index;
        public readonly int X;
        public readonly int Y;

        public SlotSpec(SlotKind kind, int index, int x, int y)
        {
            Kind = kind;
            Index = index;
            X = x;
            Y = y;
        }

        public static SlotSpec Default
        {
            get { return new SlotSpec(SlotKind.Auto, 0, 0, 0); }
        }

        public static SlotSpec Keep
        {
            get { return new SlotSpec(SlotKind.Keep, 0, 0, 0); }
        }

        public static SlotSpec AtIndex(int index)
        {
            return new SlotSpec(SlotKind.Index, index, 0, 0);
        }

        public static SlotSpec AtCell(int x, int y)
        {
            return new SlotSpec(SlotKind.At, 0, x, y);
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case SlotKind.Keep: return "slot keep";
                case SlotKind.Index: return "slot index " + Index;
                case SlotKind.At: return "slot at " + X + " " + Y;
                default: return "slot auto";
            }
        }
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

    /// <summary>One parsed file: blocks plus every load-time diagnostic found while parsing.</summary>
    public sealed class ScriptFile
    {
        public string Path;
        public string Source;
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Diagnostic> Diagnostics = new List<Diagnostic>();
        public bool LanguageDeclared;
        public readonly List<string> Languages = new List<string>();

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == DiagnosticSeverity.Error) return true;
                }
                return false;
            }
        }

        public string[] ErrorMessages()
        {
            var list = new List<string>();
            for (int i = 0; i < Diagnostics.Count; i++)
            {
                if (Diagnostics[i].Severity == DiagnosticSeverity.Error) list.Add(Diagnostics[i].Message);
            }
            return list.ToArray();
        }

        public override string ToString()
        {
            return (Path ?? "<script>") + ": " + Blocks.Count + " 个块, " + Diagnostics.Count + " 条诊断";
        }
    }

    /// <summary>The trigger line: timing word + event names + optional `when`.</summary>
    public sealed class TriggerSpec
    {
        public TimingWord Timing;
        public string TimingText;
        public readonly List<EventRef> Events = new List<EventRef>();
        public Cond When;
        public int Line;
        public int Column;
    }

    public sealed class EventRef
    {
        public string Name;
        public int Line;
        public int Column;

        // Filled by Compiler.
        public string BaseName;
        public bool IsFullHookName;
        public EventMask Hooks;
    }

    public sealed class Block
    {
        public string Path;
        /// <summary>Line of the trigger word; used as the block id (spec section 4.3).</summary>
        public int Line;
        public int Column;
        public TriggerSpec Trigger;
        public List<Statement> Statements = new List<Statement>();
        // Filled by Compiler.
        public readonly EventMask Hooks = new EventMask();
        public bool IsValid = true;

        public Cond When
        {
            get { return Trigger == null ? null : Trigger.When; }
        }

        public override string ToString()
        {
            return (Path ?? "<script>") + ":" + Line;
        }
    }

    public abstract class Statement
    {
        public int Line;
        public int Column;
        internal static readonly AddressSpec[] NoAddresses = new AddressSpec[0];

        public abstract string Verb { get; }
    }

    /// <summary>`take [count [per]] [selector] [where] [order by] from addrs [with]`.</summary>
    public sealed class TakeStatement : Statement
    {
        public int? Count;
        public bool Per;
        public SelectorSpec What;
        public Cond Where;
        public SortSpec Sort = SortSpec.Default;
        public bool SortSpecified;
        public AddressSpec[] From = NoAddresses;
        public Cond With;

        public override string Verb
        {
            get { return "take"; }
        }
    }

    /// <summary>`put [count [per]] [selector] [where] to addrs [with] [slot] [overflow]`.</summary>
    public sealed class PutStatement : Statement
    {
        public int? Count;
        public bool Per;
        public SelectorSpec What;
        public Cond Where;
        public AddressSpec[] To = NoAddresses;
        public Cond With;
        public SlotSpec Slot = SlotSpec.Default;
        public bool SlotSpecified;
        public Overflow Overflow = Overflow.Skip;
        public bool OverflowSpecified;

        public override string Verb
        {
            get { return "put"; }
        }
    }

    /// <summary>`forget`.</summary>
    public sealed class ForgetStatement : Statement
    {
        public override string Verb
        {
            get { return "forget"; }
        }
    }

    /// <summary>`pour from addrs [with] to addrs [with]` (spec section 7.4).</summary>
    public sealed class PourStatement : Statement
    {
        public AddressSpec[] From = NoAddresses;
        public Cond FromCond;
        public AddressSpec[] To = NoAddresses;
        public Cond ToCond;

        public override string Verb
        {
            get { return "pour"; }
        }
    }

    /// <summary>A comma separated selector: `selItem ("," selItem)*` (spec section 6.3).</summary>
    public sealed class SelectorSpec
    {
        public NameSpec[] Items = new NameSpec[0];
        public int Line;
        public int Column;

        public bool IsMatchAll
        {
            get
            {
                return Items.Length == 1 &&
                       Items[0].Kind == NameKind.Any &&
                       Items[0].Modifiers.Length == 0;
            }
        }

        public override string ToString()
        {
            var parts = new string[Items.Length];
            for (int i = 0; i < Items.Length; i++) parts[i] = DescribeName(Items[i]);
            return string.Join(", ", parts);
        }

        internal static string DescribeName(NameSpec name)
        {
            if (name == null) return "<null>";
            string core;
            switch (name.Kind)
            {
                case NameKind.Bare: core = name.Text; break;
                case NameKind.Quoted: core = "\"" + name.Text + "\""; break;
                case NameKind.Backtick: core = "`" + name.Text + "`"; break;
                default: core = "*"; break;
            }
            var mods = new System.Text.StringBuilder();
            for (int i = 0; i < name.Modifiers.Length; i++)
            {
                Modifier m = name.Modifiers[i];
                mods.Append(m.Kind == ModifierKind.Tag ? '#' : m.Kind == ModifierKind.Type ? '@' : '.');
                mods.Append(m.Value);
            }
            return core + mods.ToString();
        }
    }

    /// <summary>A field reference: `value`, `mod:mana`, `event.location` (spec section 8.2 / 8.5).</summary>
    public sealed class FieldPath
    {
        /// <summary>Optional provider (mod) prefix, e.g. `mymod` in `mymod:mana`.</summary>
        public string Scope;
        public string Name;
        public bool IsEventField;
        public int Line;
        public int Column;

        public string Text
        {
            get
            {
                string prefix = IsEventField ? "event." : (Scope == null ? string.Empty : Scope + ":");
                return prefix + Name;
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

    /// <summary>`[addr] has [op INT] [selector]` (spec section 8.3). Subject is null inside `with`.</summary>
    public sealed class CondHas : Cond
    {
        public AddressSpec Subject;
        public bool HasComparison;
        public CompareOp Op;
        public long Count;
        public SelectorSpec What;
    }

    /// <summary>`path (= | != | > | >= | < | <=) value`; a bare path becomes `= true`.</summary>
    public sealed class CondCompare : Cond
    {
        public FieldPath Path;
        public CompareOp Op;
        public ValueLiteral Value;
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

    /// <summary>`path in (value, ...)`.</summary>
    public sealed class CondIn : Cond
    {
        public FieldPath Path;
        public ValueLiteral[] Values = new ValueLiteral[0];
    }
}
