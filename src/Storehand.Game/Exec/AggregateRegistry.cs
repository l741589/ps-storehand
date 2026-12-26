using System;
using System.Collections.Generic;
using System.Linq;
using Storehand.Core.Fields;

namespace Storehand.Game
{
    internal readonly struct AggregateElement
    {
        public readonly FieldValue Value, SortKey;
        public AggregateElement(FieldValue value, FieldValue? key = null)
        {
            Value = value;
            SortKey = key ?? value;
        }
    }

    internal delegate FieldValue? Reduce(IEnumerable<AggregateElement> elements);

    internal sealed class AggregateDefinition
    {
        internal string ResultKind; // null preserves the winning kind
        internal bool Ordered, Numeric;
        internal Func<Provider[], Reduce> Compile;
    }

    internal sealed class AggregateRegistry
    {
        private readonly Dictionary<string, AggregateDefinition> definitions =
            new Dictionary<string, AggregateDefinition>(StringComparer.OrdinalIgnoreCase);

        public void Register(string name, AggregateDefinition definition) => definitions.Add(name, definition);
        public AggregateDefinition Find(string name) => definitions.TryGetValue(name, out var d) ? d : null;

        public AggregateRegistry()
        {
            Register("exists", new AggregateDefinition { ResultKind = FieldKind.Bool,
                Compile = _ => rows => FieldValue.Bool(rows.Any()) });
            Register("count", new AggregateDefinition { ResultKind = FieldKind.Long,
                Compile = _ => rows => FieldValue.Long(rows.LongCount()) });
            Register("sum", Total(false));
            Register("avg", Total(true));
            Register("max", Extreme(true));
            Register("min", Extreme(false));
        }

        private static AggregateDefinition Total(bool average) => new AggregateDefinition
        {
            ResultKind = FieldKind.Number, Numeric = true,
            Compile = kinds =>
            {
                var readers = kinds.ToDictionary(k => k.Kind, k => k.AsNumber);
                return rows =>
                {
                    long count = 0, integer = 0;
                    double real = 0;
                    bool floating = false;
                    foreach (var row in rows)
                    {
                        if (!(readers[row.Value.Kind](row.Value) is Number n)) continue;
                        count++;
                        if (!floating && !n.Floating)
                        {
                            try { integer = checked(integer + n.Integer); continue; }
                            catch (OverflowException) { }
                        }
                        if (!floating) { real = integer; floating = true; }
                        real += n.Real;
                    }
                    if (average && count == 0) return null;
                    if (!average && !floating) return FieldValue.Numeric(integer);
                    return FieldValue.Numeric(average ? (floating ? real : integer) / count : real);
                };
            }
        };

        private static AggregateDefinition Extreme(bool max) => new AggregateDefinition
        {
            Ordered = true,
            Compile = kinds =>
            {
                var compare = BlockExecutor.Compiler.Ordering(kinds);
                return rows =>
                {
                    AggregateElement? best = null;
                    foreach (var row in rows)
                    {
                        if (!best.HasValue) { best = row; continue; }
                        int order = compare(row.SortKey, best.Value.SortKey);
                        if (max ? order > 0 : order < 0) best = row;
                    }
                    return best?.Value;
                };
            }
        };
    }
}
