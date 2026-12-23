using System;
using Storehand.Core.Fields;

namespace Storehand.Providers
{
    internal sealed class TraitEntry
    {
        public int Rank { get; }
        public TraitEntry(int rank) => Rank = rank;
    }

    internal sealed class TraitEntryProvider : Provider<TraitEntry>
    {
        internal const string KindId = "traits_entry";
        public override string Kind => KindId;
        protected override Func<TraitEntry, Number?> ReadNumber => entry => new Number(entry.Rank);

        public override BoundMember Get(string key) =>
            key == "rank" ? Member(FieldKind.Int, entry => FieldValue.Int(entry.Rank)) : null;
    }
}
