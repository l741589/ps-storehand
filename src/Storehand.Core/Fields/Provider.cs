using System;
using System.Collections.Generic;
using Storehand.Core.Lang;

namespace Storehand.Core.Fields
{
    // Opaque event and cache keep the core independent of the game assembly.
    public readonly struct FieldContext
    {
        public readonly int Depth;
        public readonly object Event;
        public readonly object Cache;

        public FieldContext(int depth, object evt = null, object cache = null)
        {
            Depth = depth;
            Event = evt;
            Cache = cache;
        }
    }

    public interface IMembership
    {
        bool Has(FieldValue value, string key);
    }

    public interface IProjection
    {
        IEnumerable<FieldValue> Project(FieldValue value, FieldPath path);
    }

    public interface IOrdered
    {
        int CompareSame(FieldValue left, FieldValue right);
    }

    public abstract class Provider
    {
        public abstract string Kind { get; }
        public virtual string ProviderId => Kind;
        public virtual IReadOnlyList<FieldDefinition> Fields => Array.Empty<FieldDefinition>();
        public virtual string KeyCatalog => null;
        public bool Sortable => this is IOrdered;

        public virtual bool Supports(FieldValue target, in FieldContext context) => target.Kind == Kind;
        public virtual BoundMember Get(string key) => null;
        public virtual Number? AsNumber(FieldValue value) => null;
        public virtual string AsString(FieldValue value) => null;
        public virtual bool AsBool(FieldValue value) => false;
        public virtual bool? Compare(FieldValue value, CompareOp op, ValueLiteral literal) => null;

        public bool ResolveSortable(FieldDefinition field)
        {
            if (field.Kind != Kind || (field.Sortable == true && !Sortable))
                throw new ArgumentException("Invalid sortable field: " + field.Key + " (" + Kind + ")");
            return field.Sortable ?? Sortable;
        }

        public static IEnumerable<Provider> Builtins()
        {
            foreach (string id in new[] { FieldKind.Int, FieldKind.Long, FieldKind.Float, FieldKind.Number })
                yield return new NumberProvider(id);
            yield return new BoolProvider();
            yield return new StringProvider();
            yield return new SetProvider();
            yield return new PercentProvider();
        }

        public static bool Apply(int sign, CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return sign == 0;
                case CompareOp.NotEqual: return sign != 0;
                case CompareOp.Greater: return sign > 0;
                case CompareOp.Less: return sign < 0;
                case CompareOp.GreaterEqual: return sign >= 0;
                case CompareOp.LessEqual: return sign <= 0;
                default: throw new ArgumentOutOfRangeException(nameof(op));
            }
        }
    }

    public abstract class Provider<T> : Provider where T : class
    {
        public sealed override bool Supports(FieldValue target, in FieldContext context) =>
            target.Kind == Kind && target.Receiver is T receiver && Supports(receiver, context);

        protected virtual bool Supports(T receiver, in FieldContext context) => true;

        public override BoundMember Get(string key)
        {
            foreach (var field in Fields)
                if (field.Key == key)
                    return new BoundMember(field.Kind, (value, context) =>
                        TryGet((T)value.Receiver, context, key, out var result) ? result : (FieldValue?)null);
            return null;
        }

        protected virtual bool TryGet(T receiver, in FieldContext context, string key, out FieldValue result)
        {
            result = default;
            return false;
        }

        protected static BoundMember Member(string kind, Func<T, FieldValue?> read) =>
            new BoundMember(kind, (value, _) => read((T)value.Receiver));

        public sealed override Number? AsNumber(FieldValue value) => AsNumber((T)value.Receiver);
        public sealed override string AsString(FieldValue value) => AsString((T)value.Receiver);
        public sealed override bool AsBool(FieldValue value) => AsBool((T)value.Receiver);
        public sealed override bool? Compare(FieldValue value, CompareOp op, ValueLiteral literal) =>
            Compare((T)value.Receiver, op, literal);

        protected virtual Number? AsNumber(T value) => null;
        protected virtual string AsString(T value) => null;
        protected virtual bool AsBool(T value) => false;
        protected virtual bool? Compare(T value, CompareOp op, ValueLiteral literal) => null;
    }

    public abstract class OrderedProvider<T> : Provider<T>, IOrdered where T : class
    {
        int IOrdered.CompareSame(FieldValue left, FieldValue right) =>
            CompareSame((T)left.Receiver, (T)right.Receiver);

        protected abstract int CompareSame(T left, T right);
    }

    public sealed class BoundMember
    {
        public readonly string Kind;
        private readonly Func<FieldValue, FieldContext, FieldValue?> read;

        public BoundMember(string kind, Func<FieldValue, FieldContext, FieldValue?> read)
        {
            Kind = kind;
            this.read = read;
        }

        public FieldValue? Read(FieldValue target, FieldContext context = default)
        {
            var result = read(target, context);
            if (result.HasValue && result.Value.Kind != Kind)
                throw new InvalidOperationException("Getter kind mismatch: " + Kind);
            return result;
        }
    }
}
