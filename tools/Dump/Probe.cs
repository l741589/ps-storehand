using System;
using System.Linq;
using System.Reflection;

static class Probe
{
    static void Main(string[] args)
    {
        var asm = Assembly.LoadFrom(args[0]);
        Console.WriteLine(asm.FullName);
        Type[] types;
        try { types = asm.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
        Console.WriteLine("count=" + types.Length);
        foreach (var ns in types.Select(t => t.Namespace).Distinct().OrderBy(x => x))
            Console.WriteLine("ns: " + ns);
        foreach (var t in types.Take(30)) Console.WriteLine("  " + t.FullName);
    }
}
