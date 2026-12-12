using System;
using System.Collections.Generic;
using DseCecil;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: IlScan <assembly> <needle>");
            return 1;
        }

        var asm = AssemblyDefinition.ReadAssembly(args[0]);
        var needle = args[1];
        int intNeedle = 0;
        bool wantInt = needle.StartsWith("int:", StringComparison.Ordinal) &&
                       int.TryParse(needle.Substring(4), out intNeedle);
        var types = new List<TypeDefinition>();
        Collect(asm.MainModule.Types, types);

        foreach (var t in types)
        {
            foreach (var m in t.Methods)
            {
                if (!m.HasBody) continue;
                var hits = new List<string>();
                foreach (var i in m.Body.Instructions)
                {
                    if (wantInt && i.Operand is int iv && iv == intNeedle)
                    {
                        hits.Add("int:" + iv);
                    }
                    else if (!wantInt && i.Operand is string s &&
                        s.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hits.Add("str:" + s);
                    }
                    else if (!wantInt && i.Operand is MethodReference mr)
                    {
                        var decl = mr.DeclaringType != null ? mr.DeclaringType.Name : "?";
                        if (mr.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            decl.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            hits.Add("call:" + decl + "." + mr.Name);
                        }
                    }
                }
                if (hits.Count > 0)
                {
                    Console.WriteLine(t.FullName + "::" + m.Name);
                    Console.WriteLine("    " + string.Join(" | ", hits));
                }
            }
        }
        return 0;
    }

    static void Collect(IEnumerable<TypeDefinition> types, List<TypeDefinition> outList)
    {
        foreach (var t in types)
        {
            outList.Add(t);
            if (t.HasNestedTypes) Collect(t.NestedTypes, outList);
        }
    }
}
