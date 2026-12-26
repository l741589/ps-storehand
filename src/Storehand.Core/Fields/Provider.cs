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

    public interface ISequenceProvider
    {
        string ElementKind { get; }
        Func<FieldValue, IEnumerable<FieldValue>> Enumerate { get; }
    }

    public interface IMembership
    {
        Func<FieldValue, string, bool> Has { get; }
    }

    public readonly struct ProjectionKey
    {
        public readonly string Key, Member;
        public readonly ScriptLanguage Language;

        public ProjectionKey(FieldPath path)
        {
            Key = path.Key;
            Member = path.Member;
            Language = path.Language;
        }
    }

    public interface IProjection
    {
        Func<FieldValue, ProjectionKey, IEnumerable<FieldValue>> Project { get; }
    }

    public interface IOrdered
    {
        Comparison<FieldValue> CompareSame { get; }
    }

    public abstract class Provider
    {
        public abstract string Kind { get; }
        public virtual string ProviderId => Kind;
        public virtual IReadOnlyList<FieldDefinition> Fields => Array.Empty<FieldDefinition>();
        public virtual string FieldCatalog => "providers/" + ProviderId + "/fields";
        public virtual string KeyCatalog => null;
        public bool Sortable => this is IOrdered;

        // The compiler copies these delegates. Their targets must not retain the provider.
        public virtual Func<FieldValue, FieldContext, bool> Supports
        {
            get
            {
                var kind = Kind;
                return (value, _) => value.Kind == kind;
            }
        }
        public virtual BoundMember Get(string key) => null;
        public virtual Func<FieldValue, Number?> AsNumber => null;
        public virtual Func<FieldValue, string> AsString => null;
        public virtual Func<FieldValue, bool> AsBool => null;
        public virtual Func<FieldValue, bool> CompileCompare(CompareOp op, ValueLiteral right) => null;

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
            yield return new GeneNumberProvider();
        }

        public static Func<int, bool> CompileOperator(CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return sign => sign == 0;
                case CompareOp.NotEqual: return sign => sign != 0;
                case CompareOp.Greater: return sign => sign > 0;
                case CompareOp.Less: return sign => sign < 0;
                case CompareOp.GreaterEqual: return sign => sign >= 0;
                case CompareOp.LessEqual: return sign => sign <= 0;
                default: throw new ArgumentOutOfRangeException(nameof(op));
            }
        }
    }

    public abstract class Provider<T> : Provider where T : class
    {
        public sealed override Func<FieldValue, FieldContext, bool> Supports
        {
            get
            {
                var kind = Kind;
                var check = SupportsReceiver;
                return (target, ctx) => target.Kind == kind && target.Receiver is T receiver &&
                    (check == null || check(receiver, ctx));
            }
        }

        protected virtual Func<T, FieldContext, bool> SupportsReceiver => null;

        protected static FieldDefinition Field(string key, string kind, Func<T, FieldContext, FieldValue?> read,
            bool? sortable = null, string valueCatalog = null, bool translate = true,
            string labelTable = null, string labelKey = null) =>
            new FieldDefinition(key, kind, sortable, valueCatalog, translate, labelTable, labelKey,
                (value, ctx) => read((T)value.Receiver, ctx));

        protected static BoundMember Member(string kind, Func<T, FieldValue?> read) =>
            new BoundMember(kind, (value, _) => read((T)value.Receiver));

        private static Func<FieldValue, TResult> Adapt<TResult>(Func<T, TResult> read)
        {
            if (read == null) return null;
            return value => read((T)value.Receiver);
        }

        public sealed override Func<FieldValue, Number?> AsNumber => Adapt(ReadNumber);
        public sealed override Func<FieldValue, string> AsString => Adapt(ReadString);
        public sealed override Func<FieldValue, bool> AsBool => Adapt(ReadBool);
        public sealed override Func<FieldValue, bool> CompileCompare(CompareOp op, ValueLiteral right)
        {
            var predicate = CompileTypedCompare(op, right);
            if (predicate == null) return null;
            return value => predicate((T)value.Receiver);
        }

        protected virtual Func<T, Number?> ReadNumber => null;
        protected virtual Func<T, string> ReadString => null;
        protected virtual Func<T, bool> ReadBool => null;
        protected virtual Func<T, bool> CompileTypedCompare(CompareOp op, ValueLiteral literal) => null;
    }

    public abstract class OrderedProvider<T> : Provider<T>, IOrdered where T : class
    {
        public Comparison<FieldValue> CompareSame
        {
            get
            {
                var compare = CompareReceivers;
                return (left, right) => compare((T)left.Receiver, (T)right.Receiver);
            }
        }

        protected abstract Comparison<T> CompareReceivers { get; }
    }

    public sealed class BoundMember
    {
        public readonly string Kind;
        public string ValueCatalog { get; }
        private readonly Func<FieldValue, FieldContext, FieldValue?> read;

        public BoundMember(string kind, Func<FieldValue, FieldContext, FieldValue?> read, string valueCatalog = null)
        {
            ValueCatalog = valueCatalog;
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
