using System.Collections.Generic;

namespace Storehand.Exec
{
    /// <summary>Per-run counters surfaced by `pssh run` and the self-test suites.</summary>
    internal sealed class ExecStats
    {
        public int Taken;
        public int Moved;
        public int Failed;
        public int SkippedStatements;
        public readonly List<string> Notes = new List<string>();

        public string Summary
        {
            get
            {
                return "taken=" + Taken + " moved=" + Moved + " failed=" + Failed + " skipped=" + SkippedStatements;
            }
        }
    }
}
