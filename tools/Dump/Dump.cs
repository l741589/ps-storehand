using System;
using System.Collections.Generic;
using System.Linq;
using DseCecil;

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("usage: Dump <assembly> [typeFilter|-l|-il:Type.Method]");
            return 1;
        }

        var asm = AssemblyDefinition.ReadAssembly(args[0]);
        string mode = args.Length > 1 ? args[1] : null;

        var types = new List<TypeDefinition>();
        Collect(asm.MainModule.Types, types);

        if (mode != null && mode.StartsWith("-typeof:"))
        {
            string tn = mode.Substring(8);
            foreach (var t in types)
            {
                foreach (var f in t.Fields)
                {
                    if (f.FieldType.Name == tn || f.FieldType.FullName == tn)
                        Console.WriteLine(t.FullName + "::" + f.Name + " : " + f.FieldType.FullName);
                }
                foreach (var p in t.Properties)
                {
                    if (p.PropertyType.Name == tn || p.PropertyType.FullName == tn)
                        Console.WriteLine(t.FullName + "::" + p.Name + " (prop) : " + p.PropertyType.FullName);
                }
            }
            return 0;
        }

        if (mode != null && mode.StartsWith("-str:"))
        {
            string needle = mode.Substring(5);
            foreach (var t in types)
            {
                foreach (var m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    var hits = new List<string>();
                    foreach (var i in m.Body.Instructions)
                    {
                        var s = i.Operand as string;
                        if (s != null && s.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                            hits.Add("\"" + s + "\"");
                    }
                    if (hits.Count > 0)
                    {
                        Console.WriteLine(t.FullName + "::" + m.Name);
                        Console.WriteLine("    " + string.Join(" | ", hits.ToArray()));
                    }
                }
            }
            return 0;
        }

        if (mode != null && mode.StartsWith("-field:"))
        {
            string needle = mode.Substring(7);
            foreach (var t in types)
            {
                foreach (var m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    var hits = new List<string>();
                    foreach (var i in m.Body.Instructions)
                    {
                        var fr = i.Operand as FieldReference;
                        if (fr != null && fr.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                            hits.Add(i.OpCode + " " + fr.DeclaringType.Name + "::" + fr.Name);
                    }
                    if (hits.Count > 0)
                    {
                        Console.WriteLine(t.FullName + "::" + m.Name);
                        Console.WriteLine("    " + string.Join(" | ", hits.ToArray()));
                    }
                }
            }
            return 0;
        }

        if (mode == "-refs")
        {
            Console.WriteLine("runtime: " + asm.MainModule.RuntimeVersion);
            foreach (var r in asm.MainModule.AssemblyReferences) Console.WriteLine("ref: " + r.FullName);
            return 0;
        }

        if (mode == "-strings")
        {
            var set = new SortedSet<string>();
            foreach (var t in types)
            {
                foreach (var m in t.Methods)
                {
                    if (!m.HasBody) continue;
                    foreach (var i in m.Body.Instructions)
                    {
                        var ld = i.Operand as string;
                        if (ld != null) set.Add(ld);
                    }
                }
            }
            foreach (var s2 in set) Console.WriteLine(s2);
            return 0;
        }

        if (mode == "-l")
        {
            foreach (var t in types.OrderBy(x => x.FullName)) Console.WriteLine(t.FullName);
            return 0;
        }

        if (mode != null && mode.StartsWith("-il:"))
        {
            string spec = mode.Substring(4);
            string typeName;
            string methName;
            int sep = spec.IndexOf("::");
            if (sep >= 0) { typeName = spec.Substring(0, sep); methName = spec.Substring(sep + 2); }
            else
            {
                int dot = spec.LastIndexOf('.');
                typeName = spec.Substring(0, dot);
                methName = spec.Substring(dot + 1);
            }
            foreach (var t in types.Where(x => x.FullName == typeName || x.Name == typeName))
            {
                foreach (var m in t.Methods.Where(x => x.Name == methName))
                {
                    Console.WriteLine("=== " + t.FullName + "::" + m.Name);
                    if (m.HasBody)
                        foreach (var i in m.Body.Instructions) Console.WriteLine("  " + i);
                }
            }
            return 0;
        }

        foreach (var t in types)
        {
            if (mode != null && !Match(t.FullName, mode)) continue;
            Console.WriteLine();
            Console.WriteLine("=== " + t.FullName + " : " + (t.BaseType != null ? t.BaseType.FullName : "-") + (t.IsEnum ? " [enum]" : ""));
            if (t.IsEnum)
            {
                foreach (var f in t.Fields.Where(x => x.IsStatic))
                    Console.WriteLine("  " + f.Name + " = " + f.Constant);
                continue;
            }
            foreach (var f in t.Fields)
                Console.WriteLine("  field " + Vis(f) + f.FieldType.FullName + " " + f.Name);
            foreach (var p in t.Properties)
                Console.WriteLine("  prop  " + p.PropertyType.FullName + " " + p.Name);
            foreach (var m in t.Methods.Where(x => !x.IsGetter && !x.IsSetter && !x.IsAddOn && !x.IsRemoveOn))
                Console.WriteLine("  meth  " + Vis(m) + m.ReturnType.FullName + " " + m.Name + "(" + string.Join(", ", m.Parameters.Select(y => y.ParameterType.FullName + " " + y.Name).ToArray()) + ")");
        }
        return 0;
    }

    static string Vis(MethodDefinition m) { return m.IsPublic ? "public " : m.IsPrivate ? "private " : "protected "; }
    static string Vis(FieldDefinition f) { return f.IsPublic ? "public " : f.IsPrivate ? "private " : "protected "; }

    static bool Match(string fullName, string filter)
    {
        if (fullName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        var shortName = fullName.Substring(fullName.LastIndexOf('.') + 1);
        return shortName.Equals(filter, StringComparison.OrdinalIgnoreCase);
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
