using System.Collections.Generic;
using System.Linq;
namespace CoreProbe {
    public static class Hi {
        public static string Run() {
            var xs = new List<int> { 3, 1, 2 };
            return string.Join(",", xs.OrderBy(x => x).Select(x => x * 2));
        }
    }
}
