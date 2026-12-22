using Storehand.Core.Fields;

namespace Storehand.Providers
{
    // Frozen field-name dispatch used only by the reference interpreter.
    public abstract class LegacyProvider<T> : Provider<T> where T : class
    {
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
    }
}
