using System;
using System.Collections.Generic;
using System.Linq;

namespace Storehand.Core.Fields
{
    // A field owns the readers. Instances only pair them with the current source.
    public sealed class CompositeValue
    {
        private readonly object source;
        private readonly IReadOnlyDictionary<string, Func<object, FieldValue?>> readers;
        public CompositeValue(object source, IReadOnlyDictionary<string, Func<object, FieldValue?>> readers)
        {
            this.source = source;
            this.readers = readers;
        }
        public FieldValue? Read(string key) => readers.TryGetValue(key, out var read) ? read(source) : null;
    }

    public class CompositeProvider : Provider<CompositeValue>, IMembership
    {
        public override string Kind { get; }
        private string catalog;
        public override string KeyCatalog => catalog ?? "types/" + Kind + "/members";
        public IReadOnlyList<string> Members { get; }
        public string DefaultKey { get; }
        private readonly Dictionary<string, BoundMember> steps = new Dictionary<string, BoundMember>();
        protected override Func<CompositeValue, Number?> ReadNumber { get; }
        protected override Func<CompositeValue, string> ReadString { get; }
        protected override Func<CompositeValue, bool> ReadBool { get; }
        public Func<FieldValue, string, bool> Has => (v, key) => ((CompositeValue)v.Receiver).Read(key).HasValue;
        public override BoundMember Get(string key) => steps.TryGetValue(key, out var member) ? member : null;

        public static CompositeProvider Create(string kind, IReadOnlyDictionary<string, Provider> members, string key,
            string keyCatalog = null, IReadOnlyDictionary<string, string> values = null)
        {
            if (key != null && !members.ContainsKey(key)) throw new ArgumentException("Unknown default " + key);
            var result = key != null && members[key] is IOrdered ordered
                ? new Ordered(kind, members, key, ordered.CompareSame)
                : new CompositeProvider(kind, members, key);
            result.catalog = keyCatalog;
            if (values != null)
                foreach (var entry in values)
                {
                    var step = result.steps[entry.Key];
                    result.steps[entry.Key] = new BoundMember(step.Kind, step.Read, entry.Value);
                }
            return result;
        }

        private CompositeProvider(string kind, IReadOnlyDictionary<string, Provider> members, string key)
        {
            Kind = kind;
            DefaultKey = key;
            Members = Array.AsReadOnly(members.Keys.ToArray());
            foreach (var name in Members) steps.Add(name, Member(members[name].Kind, v => v.Read(name)));
            if (key == null) return;
            var scalar = members[key];
            var number = scalar.AsNumber;
            var text = scalar.AsString;
            var boolean = scalar.AsBool;
            if (number != null) ReadNumber = v => v.Read(key) is FieldValue x ? number(x) : null;
            if (text != null) ReadString = v => v.Read(key) is FieldValue x ? text(x) : null;
            if (boolean != null) ReadBool = v => v.Read(key) is FieldValue x && boolean(x);
        }

        private sealed class Ordered : CompositeProvider, IOrdered
        {
            public Comparison<FieldValue> CompareSame { get; }
            public Ordered(string kind, IReadOnlyDictionary<string, Provider> members, string key,
                Comparison<FieldValue> compare) : base(kind, members, key)
            {
                CompareSame = (a, b) =>
                {
                    var x = ((CompositeValue)a.Receiver).Read(key);
                    var y = ((CompositeValue)b.Receiver).Read(key);
                    return x.HasValue && y.HasValue ? compare(x.Value, y.Value) : x.HasValue.CompareTo(y.HasValue);
                };
            }
        }
    }
}
