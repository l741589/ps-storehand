using System;
using Storehand.Scripts;
using Storehand.Select;

namespace Storehand.Game
{
    // Read-only in a loaded store. All take operations use block-local memory.
    internal static class AggregateSmoke
    {
        internal static void Run(Action<string, bool, string> report)
        {
            var fields = FieldRegistryFactory.Build();
            var binder = new ScriptBinder(fields);
            var compiler = new BlockExecutor.Compiler(fields);
            void Probe(string name, string script, int taken)
            {
                try
                {
                    var result = binder.Compile("-- lang: en\n" + script, "aggregate.pssh");
                    if (!result.Success) throw new Exception(string.Join(" / ", result.Diagnostics));
                    var runtime = new BlockExecutor(new Selector(false), new Mover());
                    var run = runtime.Run(compiler.Compile(result.File.Blocks[0]));
                    report(name, run.Error == null && !run.Skipped && run.Stats.Taken == taken,
                        run.Error ?? "taken=" + run.Stats.Taken + " skipped=" + run.Skipped);
                }
                catch (Exception e) { report(name, false, e.ToString()); }
            }
            Probe("branch", @"on test when exists(* from default) do
                take 1 * from default
                if count(* from memory) = 0 then forget
                elseif count(* from memory) = 1 then
                    if exists(* from memory) then forget take 1 * from default end
                else forget end
                end", 2);
            Probe("projection", @"on test do take 1 * from default
                if avg(*.uid, *.uid from memory) = max(*.uid from memory)
                and count(*.uid, *.uid from memory) = 2 and count(*, * from memory) = 1 then
                    forget take 1 * from default end end", 2);
            Probe("fields", @"on test do take 1 *[value = .item:value and uid = uid
                and count(feature) = count(feature[]) and count(type) = count(type[])] from default end", 1);
            Probe("extrema", @"on test do if max(*.value from default) >= avg(*.value from default)
                and min(*.value from default) <= avg(*.value from default)
                and max(*.name from default) = max(*.name from default)
                then take 1 * from default end end", 1);
            Probe("relative", @"on test when count(*:has(*) from default) = count(*[exists(>> *)] from default)
                and count(*:has(> *) from default) = count(*[count(> *) > 0] from default)
                do take 1 * from default end", 1);
            Probe("filter", @"on test do if count(*[count(type[it != '']) > 0] from default)
                = count(*[exists(type[it != ''])] from default) and count(* from memory) in (0, 1)
                then take 1 * from default end end", 1);
            Probe("empty", @"on test when count(* from ground) = 0 do
                if not exists(* from memory) and sum(*.uid from memory) = 0
                and not (avg(*.uid from memory) != 0) then take 1 * from default end end", 1);
        }
    }
}
