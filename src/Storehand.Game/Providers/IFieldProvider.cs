using Storehand.Core.Fields;
using Storehand.Events;

namespace Storehand.Providers
{
    /// <summary>A single query target can have both an item and a unique inventory.</summary>
    public readonly struct FieldContext
    {
        public readonly GameItem Item;
        public readonly GameInventory Inventory;
        public readonly int Depth;
        public readonly GameEvent Event;
        public readonly bool IsWorld;
        internal readonly PartTotals Totals;

        public FieldContext(GameItem item, GameInventory inventory, int depth, GameEvent evt = null)
        {
            Item = item;
            Inventory = inventory;
            Depth = depth;
            Event = evt;
            IsWorld = false;
            Totals = null;
        }

        internal FieldContext(GameItem item, GameInventory inventory, int depth, GameEvent evt, PartTotals totals)
            : this(item, inventory, depth, evt) { Totals = totals; }

        private FieldContext(GameEvent evt) : this(null, null, 0, evt) { IsWorld = true; }

        public static FieldContext World(GameEvent evt = null) => new FieldContext(evt);
        public static FieldContext ForItem(GameItem item, int depth, GameEvent evt = null)
        {
            var spaces = Select.Selector.PanesOf(item, null);
            return new FieldContext(item, spaces.Count == 1 ? spaces[0] : null, depth, evt);
        }
    }

    public interface IFieldProvider
    {
        string ProviderId { get; }
        FieldScope Scope { get; }

        /// <summary>Field definitions must not change after registration.</summary>
        System.Collections.Generic.IReadOnlyList<FieldDefinition> Fields { get; }

        /// <summary>Pure predicate over static identity only (id / type / uid).</summary>
        bool Supports(in FieldContext ctx);

        bool TryGet(in FieldContext ctx, string field, out FieldValue value);
    }
}
