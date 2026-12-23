using System;
using System.Collections.Generic;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    // Mixed units leave both members missing. Overflow leaves the unit readable.
    internal sealed class IngredientEntry
    {
        public int? Count;
        public bool? InUses;
    }

    internal sealed class IngredientEntryProvider : Provider<IngredientEntry>, IEntryMembers
    {
        public IReadOnlyList<string> AdditionalMembers { get; } = Array.AsReadOnly(new[] { "in_uses" });
        internal const string KindId = "ingredients_entry";
        public override string Kind => KindId;
        protected override Func<IngredientEntry, Number?> ReadNumber =>
            entry => entry.Count is int n ? new Number(n) : (Number?)null;

        public override BoundMember Get(string key)
        {
            switch (key)
            {
                case "count": return Member(FieldKind.Int, e => e.Count is int n ? FieldValue.Int(n) : (FieldValue?)null);
                case "in_uses": return Member(FieldKind.Bool, e => e.InUses is bool b ? FieldValue.Bool(b) : (FieldValue?)null);
                default: return null;
            }
        }
    }
}
