using System;
using Storehand.Core.Lang;

namespace Storehand.Core.Select
{
    public enum NameKind
    {
        Bare = 0,
        Quoted = 1,
        Backtick = 2,
        Any = 3
    }

    public enum ModifierKind
    {
        Tag = 0,
        Type = 1
    }

    public readonly struct Modifier
    {
        public readonly ModifierKind Kind;
        public readonly string Value;

        public Modifier(ModifierKind kind, string value)
        {
            Kind = kind;
            Value = value;
        }
    }

    /// <summary>One core word plus its modifiers: `fridge#FRIDGE_TAG`, `"儿童背包"`, `*`, `` `2865` ``.</summary>
    public enum Relation { Inherit, Direct, Deep }

    public sealed class NameSpec
    {
        public Relation Link, Tail;
        public NameSpec Next, BeforePane;
        public string Pane;
        public string TabCaption;
        public bool QuotedPane, DeepPane;
        public Cond Filter;
        public HasSpec Has;
        public SelectorSpec Exclude;
        public bool EmptyOnly, FullOnly, Global, LanguageBound;
        public CellSpec? At, Cell;
        public NameKind Kind;
        public string Text;
        public bool IsUid;
        public Modifier[] Modifiers = Empty;

        private static readonly Modifier[] Empty = new Modifier[0];

        public static NameSpec AnyName()
        {
            return new NameSpec { Kind = NameKind.Any, Text = null, IsUid = false };
        }

        public static NameSpec Bare(string text)
        {
            return new NameSpec { Kind = NameKind.Bare, Text = text };
        }

        public static NameSpec Quoted(string text)
        {
            return new NameSpec { Kind = NameKind.Quoted, Text = text };
        }

        public static NameSpec Backtick(string text, bool isUid)
        {
            return new NameSpec { Kind = NameKind.Backtick, Text = text, IsUid = isUid };
        }

        public NameSpec With(params Modifier[] modifiers)
        {
            Modifiers = modifiers ?? Empty;
            return this;
        }
    }

    public sealed class AddressSpec
    {
        public NameSpec Name;
        /// <summary>Optional pane/role suffix, e.g. `chill` or `0`. Null means all panes.</summary>
        public string Pane;

        public static AddressSpec Of(NameSpec name)
        {
            return new AddressSpec { Name = name };
        }
    }

    public enum SortKey
    {
        Uid = 0,
        Value = 1,
        BaseValue = 2,
        Size = 3,
        Id = 4,
        Name = 5
    }

    public readonly struct SortSpec
    {
        public readonly SortKey Key;
        public readonly bool Descending;

        public SortSpec(SortKey key, bool descending)
        {
            Key = key;
            Descending = descending;
        }

        public static SortSpec Default
        {
            get { return new SortSpec(SortKey.Uid, false); }
        }
    }
}
