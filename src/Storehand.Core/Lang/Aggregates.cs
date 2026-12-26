using System.Collections.Generic;
using Storehand.Core.Select;
using Storehand.Core.Fields;

namespace Storehand.Core.Lang
{
    public sealed class IfStatement : Statement
    {
        public override string Keyword => "if";
        public readonly List<Branch> Branches = new List<Branch>();
        public sealed class Branch
        {
            public Cond Test;
            public readonly List<Statement> Body = new List<Statement>();
        }
    }

    public sealed class AggregateCall
    {
        public string Name;
        public string[] ResultKinds;
        public int Line, Column;
        public bool Memory, Relative;
        public Addr[] From;
        public readonly List<SequenceBranch> Branches = new List<SequenceBranch>();
    }

    public sealed class SequenceBranch
    {
        public NameSpec Selector;
        public (string Receiver, string Key)[] Sources;
        public string[] ResultKinds, TerminalKinds;
        public string ValueCatalog;
        public readonly List<SequenceStep> Steps = new List<SequenceStep>();
    }

    public sealed class SequenceStep
    {
        // A null field denotes [] or [condition].
        public FieldPath Field;
        public Cond Filter;
        public BoundMember Reader;
        public string ElementKind;
        public System.Func<FieldValue, IEnumerable<FieldValue>> Enumerate;
        public int Line, Column;
    }
}
