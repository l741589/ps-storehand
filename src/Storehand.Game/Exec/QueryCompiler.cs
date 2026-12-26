using Storehand.Select;
using System;
using Storehand.Core.Fields;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Game
{
    internal sealed partial class BlockExecutor
    {
        private sealed class SelectionPlan
        {
            public PathStep[] Items;
        }

        private sealed class PathStep
        {
            public Func<Selector, GameItem, bool> Match, RootMatch;
            public string Root, Pane, TabCaption;
            public bool QuotedPane, DeepPane;
            public Relation Link, Tail;
            public PathStep Next, BeforePane;
            public RuntimePredicate Filter;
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

        private sealed class AddressGroup
        {
            public AddressPlan[] Paths;
            public Ranking Ranking;
        }

        private sealed class AddressPlan
        {
            public bool Memory, Machine, CellSpecified;
            public CellSpec Cell;
            public PathStep Name;
            public RuntimePredicate With;
        }

        private sealed class SourcePlan
        {
            public bool FromMemory;
            public AddressGroup From;
            public Ranking Ranking;
            public SelectionPlan What;
            public RuntimePredicate Where;
        }

        private static readonly AddressGroup MemorySource = new AddressGroup { Paths = new[] { new AddressPlan { Memory = true } } };
        private static readonly PathStep[] AnyPath = { new PathStep { Match = (_, item) => item != null } };

    }
}
