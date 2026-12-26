using System.Collections.Generic;
using Storehand.Core.Fields;
using Storehand.Events;

namespace Storehand.Providers
{
    // Keep the common one- and two-receiver cases allocation free.
    public readonly struct QueryTarget
    {
        internal static readonly string[] Globals = { FieldKind.World };
        internal static readonly string[] SelectionKinds = { FieldKind.Item, FieldKind.Inventory, FieldKind.World };
        private static readonly FieldValue Global = FieldValue.Reference(FieldKind.World, new object());
        private readonly FieldValue first, second;
        private readonly IReadOnlyList<FieldValue> extra;
        public readonly FieldContext Context;
        internal string PrimaryKind => first.Kind;
        public GameEvent Event => Context.Event as GameEvent;

        public QueryTarget(FieldContext context, FieldValue first = default, FieldValue second = default,
            IReadOnlyList<FieldValue> extra = null)
        {
            Context = context;
            this.first = first;
            this.second = second;
            this.extra = extra;
        }

        public bool TryResolve(string kind, out FieldValue value)
        {
            if (kind == FieldKind.World) value = Global;
            else if (first.Kind == kind) value = first;
            else if (second.Kind == kind) value = second;
            else
            {
                if (extra != null)
                    foreach (var candidate in extra)
                        if (candidate.Kind == kind) { value = candidate; return true; }
                value = default;
                return false;
            }
            return kind != null;
        }

        public static QueryTarget World(GameEvent evt = null) => new QueryTarget(new FieldContext(0, evt));

        internal static QueryTarget ForSelection(GameItem item, GameInventory inventory, int depth,
            GameEvent evt = null, PartTotals totals = null) =>
            new QueryTarget(new FieldContext(depth, evt, totals),
                item == null ? default : FieldValue.Reference(FieldKind.Item, item),
                inventory == null ? default : FieldValue.Reference(FieldKind.Inventory, inventory));

        internal static QueryTarget ForItem(GameItem item, int depth, GameEvent evt = null, PartTotals totals = null)
        {
            var spaces = Select.Selector.PanesOf(item, null);
            return ForSelection(item, spaces.Count == 1 ? spaces[0] : null, depth, evt, totals);
        }
    }
}
