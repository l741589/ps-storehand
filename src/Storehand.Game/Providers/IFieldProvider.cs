using Storehand.Core.Fields;

namespace Storehand.Providers
{
    /// <summary>
    /// What a field provider is asked about. Struct + 'in' keeps evaluation allocation free.
    /// Container scope carries the container item; Item scope carries the item being tested.
    /// </summary>
    public readonly struct FieldContext
    {
        public readonly FieldScope Scope;
        public readonly GameItem Item;
        public readonly GameItem Container;
        public readonly int Depth;

        public FieldContext(FieldScope scope, GameItem item, GameItem container, int depth)
        {
            Scope = scope;
            Item = item;
            Container = container;
            Depth = depth;
        }

        public static FieldContext World()
        {
            return new FieldContext(FieldScope.World, null, null, 0);
        }

        public static FieldContext ForItem(GameItem item, int depth)
        {
            return new FieldContext(FieldScope.Item, item, null, depth);
        }

        public static FieldContext ForContainer(GameItem container, int depth)
        {
            return new FieldContext(FieldScope.Container, container, container, depth);
        }
    }

    public interface IFieldProviderV2 : IFieldProvider
    {
        string ProviderId { get; }
        new System.Collections.Generic.IReadOnlyList<FieldDefinition> Fields { get; }
    }

    public interface IFieldProvider
    {
        FieldScope Scope { get; }

        /// <summary>Field names this provider owns. Must not change after registration.</summary>
        System.Collections.Generic.IEnumerable<string> Fields { get; }

        /// <summary>Pure predicate over static identity only (id / type / uid).</summary>
        bool Supports(in FieldContext ctx);

        bool TryGet(in FieldContext ctx, string field, out FieldValue value);
    }
}
