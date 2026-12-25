using System;
using System.Collections.Generic;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    // v0.39 AST. Reuses Token/Lexer/Diagnostics and the Cond/Value types from Lang;
    // addresses, statements and triggers are redefined because the grammar changed.

    public enum CellKind
    {
        Auto = 0,
        Keep = 1,
        At = 2
    }

    /// <summary>`cell auto | keep | X Y [rot N] [flip]` (spec 7.8).</summary>
    public readonly struct CellSpec
    {
        public readonly CellKind Kind;
        public readonly int X;
        public readonly int Y;
        public readonly int Rot;
        public readonly bool Flip;

        public CellSpec(CellKind kind, int x, int y, int rot, bool flip)
        {
            Kind = kind;
            X = x;
            Y = y;
            Rot = rot;
            Flip = flip;
        }

        public static CellSpec Auto
        {
            get { return new CellSpec(CellKind.Auto, 0, 0, 0, false); }
        }

        public static CellSpec Keep
        {
            get { return new CellSpec(CellKind.Keep, 0, 0, 0, false); }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case CellKind.Auto: return "auto";
                case CellKind.Keep: return "keep";
                default: return X + " " + Y + (Rot != 0 ? " rot " + Rot : "") + (Flip ? " flip" : "");
            }
        }
    }

    /// <summary>`has [op INT] [selector]` (spec 8.3).</summary>
    public sealed class HasSpec
    {
        public bool Panels;
        public bool HasComparison;
        public Storehand.Core.Lang.CompareOp Op;
        public long Count;
        public SelectorSpec What;
    }

    /// <summary>
    /// One container address (spec 6.1): core + pane + modifiers. `Memory` marks the virtual
    /// `memory` address; the other fields are then empty.
    /// </summary>
    public sealed class Addr
    {
        public NameSpec Name;
        public string Pane;
        public bool Memory;
        public Storehand.Core.Lang.Cond With;
        public HasSpec Has;
        public CellSpec Cell = CellSpec.Auto;
        public bool CellSpecified;
        public int Line;
        public int Column;

        public bool IsAny
        {
            get { return !Memory && (Name == null || Name.Kind == NameKind.Any); }
        }

        public string Text
        {
            get
            {
                if (Memory) return "memory";
                string core = Name == null ? "*" : Name.Text;
                return Pane == null ? core : core + " " + Pane;
            }
        }

        public override string ToString()
        {
            return Text;
        }
    }

    public sealed class SelectionOptions
    {
        public int? Count;
        public SortKeySpec Sort = SortKeySpec.Default;
    }

    public sealed class ItemRef
    {
        public SelectionOptions Options = new SelectionOptions();
        public SelectionOptions FromOptions = new SelectionOptions();
        public SelectorSpec What;
        public Addr[] From = new Addr[0];
        public bool FromMemory;
        public Storehand.Core.Lang.Cond Where;
        public int Line;
        public int Column;
    }

    /// <summary>`max|min by key`; key is a provider path (spec 7.1).</summary>
    public sealed class SortKeySpec
    {
        public (string Receiver, string Key)[] Alternatives;
        public string Path;
        public string BoundKind;
        public bool Descending;
        public bool Specified;
        public int Line;
        public int Column;

        public static SortKeySpec Default
        {
            get { return new SortKeySpec { Path = "uid", Descending = false, Specified = false }; }
        }

        public override string ToString()
        {
            return Path + (Descending ? " desc" : " asc");
        }
    }

    public sealed class SelectorSpec
    {
        public NameSpec[] Items = new NameSpec[0];
        public int Line;
        public int Column;
    }

    public abstract class Statement
    {
        public int Line;
        public int Column;
        public abstract string Keyword { get; }
    }

    /// <summary>`take [count] [sort] itemRef [to (memory|addrList) [overflow]]` (spec 7.1).</summary>
    public sealed class Take : Statement
    {
        public ItemRef Source = new ItemRef();
        /// <summary>null = default target `memory`; otherwise the explicit `to` list.</summary>
        public SelectionOptions ToOptions = new SelectionOptions();
        public Addr[] To;
        public bool ToSpecified;
        public Storehand.Core.Lang.Overflow Overflow = Storehand.Core.Lang.Overflow.Skip;
        public bool OverflowSpecified;
        public int RepeatLimit;

        public override string Keyword
        {
            get { return "take"; }
        }
    }

    /// <summary>`put [count] [sort] [selector] [where] to addrList [overflow]` (spec 7.2).</summary>
    public sealed class Put : Statement
    {
        public SelectionOptions Options = new SelectionOptions();
        public SelectorSpec What;
        public Storehand.Core.Lang.Cond Where;
        public SelectionOptions ToOptions = new SelectionOptions();
        public Addr[] To = new Addr[0];
        public Storehand.Core.Lang.Overflow Overflow = Storehand.Core.Lang.Overflow.Skip;
        public bool OverflowSpecified;
        public int RepeatLimit;

        public override string Keyword
        {
            get { return "put"; }
        }
    }

    public sealed class Forget : Statement
    {
        public override string Keyword
        {
            get { return "forget"; }
        }
    }

    public sealed class PourOperand
    {
        public bool Faucet;
        public bool Drain;
        public ItemRef Ref;
        public int Line;
        public int Column;
    }

    /// <summary>`pour operand into operand` (spec 7.4).</summary>
    public sealed class Pour : Statement
    {
        public PourOperand From;
        public PourOperand To;

        public override string Keyword
        {
            get { return "pour"; }
        }
    }

    /// <summary>`within addrList do stmt* end` (spec 7.6).</summary>
    public sealed class Within : Statement
    {
        public SelectionOptions ScopeOptions = new SelectionOptions();
        public Addr[] Scope = new Addr[0];
        public readonly List<Statement> Body = new List<Statement>();

        public override string Keyword
        {
            get { return "within"; }
        }
    }

    public enum VerbKind
    {
        Activate = 0,
        Toggle = 1,
        Unload = 2
    }

    /// <summary>`activate|toggle|unload itemRef` (spec 7.5).</summary>
    public sealed class Verb : Statement
    {
        public VerbKind VerbKind;
        public ItemRef Target;

        public override string Keyword
        {
            get
            {
                switch (VerbKind)
                {
                    case VerbKind.Activate: return "activate";
                    case VerbKind.Toggle: return "toggle";
                    default: return "unload";
                }
            }
        }
    }

    /// <summary>`pin itemRef on|off` (spec 7.5).</summary>
    public sealed class Pin : Statement
    {
        public ItemRef Target;
        public bool State;

        public override string Keyword
        {
            get { return "pin"; }
        }
    }

    /// <summary>`use itemRef on itemRef` (spec 7.5).</summary>
    public sealed class UseOn : Statement
    {
        public ItemRef Source;
        public ItemRef Target;

        public override string Keyword
        {
            get { return "use"; }
        }
    }

    public sealed class ScriptFile
    {
        public string Path;
        public string Source;
        public readonly List<Block> Blocks = new List<Block>();
        public readonly List<Storehand.Core.Lang.Diagnostic> Diagnostics = new List<Storehand.Core.Lang.Diagnostic>();
        public bool LanguageDeclared;
        public bool Disabled;
        public readonly List<string> Languages = new List<string>();

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == Storehand.Core.Lang.DiagnosticSeverity.Error) return true;
                }
                return false;
            }
        }
    }

    public sealed class EventRef
    {
        public string Name;
        public int Line;
        public int Column;
        public string KeyText;
        public string BaseName;
        public bool IsFullHookName;
        public readonly Storehand.Core.Lang.EventMask Hooks = new Storehand.Core.Lang.EventMask();
    }

    public sealed class TriggerSpec
    {
        public Storehand.Core.Lang.TimingWord Timing;
        public string TimingText;
        public readonly List<EventRef> Events = new List<EventRef>();
        public Storehand.Core.Lang.Cond When;
        public int Line;
        public int Column;
    }

    public sealed class Block
    {
        public ScriptLanguage Language;
        public string Path;
        public int Line;
        public int Column;
        public TriggerSpec Trigger;
        public readonly List<Statement> Statements = new List<Statement>();
        public readonly Storehand.Core.Lang.EventMask Hooks = new Storehand.Core.Lang.EventMask();
        public bool IsValid = true;

        public Storehand.Core.Lang.Cond When
        {
            get { return Trigger == null ? null : Trigger.When; }
        }

        public override string ToString()
        {
            return (Path ?? "<script>") + ":" + Line;
        }
    }
}
