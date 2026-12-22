using System;
using System.Linq;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        private ScriptLanguage bindingLanguage;

        private sealed class SelectionPlan
        {
            public PathStep[] Items;
        }

        private sealed class PathStep
        {
            public Func<GameItem, bool> Match, RootMatch;
            public string Root, Pane;
            public Relation Link, Tail;
            public PathStep Next, BeforePane;
            public TargetPredicate Filter;
            public CellSpec? At, Cell;
            public bool EmptyOnly, FullOnly;
            public SelectionPlan Exclude;
            public CountPlan Has;
        }

        private sealed class CountPlan
        {
            public bool Panels;
            public SelectionPlan What;
            public Func<int, bool> Accept;
        }

        private sealed class AddressPlan
        {
            public bool Memory, Machine, CellSpecified;
            public CellSpec Cell;
            public PathStep Name;
            public TargetPredicate With;
        }

        private sealed class SourcePlan
        {
            public bool FromMemory;
            public AddressPlan[] From;
            public SelectionPlan What;
            public TargetPredicate Where;
        }

        private static readonly AddressPlan[] MemorySource = { new AddressPlan { Memory = true } };
        private static readonly PathStep[] AnyPath = { new PathStep { Match = item => item != null } };

        private TargetPredicate Filter(Cond cond) => cond == null ? null : _conds.Compile(cond);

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
                Match = _selector.CompileName(n, bindingLanguage), Root = root,
                RootMatch = n.Modifiers?.Length > 0 ? _selector.CompileName(n, bindingLanguage, true) : null,
                Link = n.Link, Tail = n.Tail, At = n.At, Cell = n.Cell,
                Next = Path(n.Next), BeforePane = Path(n.BeforePane), Pane = n.Pane,
                EmptyOnly = n.EmptyOnly, FullOnly = n.FullOnly, Filter = Filter(n.Filter),
                Exclude = Selection(n.Exclude), Has = Count(n.Has)
            };
        }

        private CountPlan Count(HasSpec spec)
        {
            if (spec == null) return null;
            var op = spec.HasComparison ? spec.Op : CompareOp.GreaterEqual;
            long limit = spec.HasComparison ? spec.Count : 1;
            return new CountPlan
            {
                Panels = spec.Panels, What = Selection(spec.What),
                Accept = count => Provider.Apply(((long)count).CompareTo(limit), op)
            };
        }

        private AddressPlan Address(Addr addr) => new AddressPlan
        {
            Name = Path(addr.Name), Memory = addr.Memory, With = Filter(addr.With),
            Cell = addr.Cell, CellSpecified = addr.CellSpecified,
            Machine = addr.Name != null && addr.Name.Next == null && addr.Name.Kind == NameKind.Bare &&
                addr.Pane == null && RootNames.Machine(addr.Name.Text)
        };

        private AddressPlan[] Addresses(Addr[] addresses) => addresses?.Select(Address).ToArray();

        private SourcePlan Source(ItemRef source) => source == null ? null : new SourcePlan
        {
            What = Selection(source.What), Where = Filter(source.Where), FromMemory = source.FromMemory,
            From = source.FromMemory ? MemorySource : Addresses(source.From)
        };
    }
}
