using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    public sealed class CompileResult
    {
        public readonly ScriptFile File;
        public readonly List<Diagnostic> Diagnostics;

        internal CompileResult(ScriptFile file, List<Diagnostic> diagnostics)
        {
            File = file;
            Diagnostics = diagnostics ?? new List<Diagnostic>();
        }

        public bool Success
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == DiagnosticSeverity.Error) return false;
                }
                return true;
            }
        }

        public IReadOnlyList<Block> Blocks
        {
            get { return File == null ? (IReadOnlyList<Block>)new Block[0] : File.Blocks; }
        }

        public List<Block> ValidBlocks()
        {
            var list = new List<Block>();
            if (File == null) return list;
            for (int i = 0; i < File.Blocks.Count; i++)
            {
                if (File.Blocks[i].IsValid) list.Add(File.Blocks[i]);
            }
            return list;
        }
    }

    /// <summary>
    /// Load-time validation for SCRIPT_SPEC v0.41: event expansion, address rules, virtual
    /// roots, `cell` placement rules and pour special words.
    /// </summary>
    public sealed class Compiler
    {
        private readonly EventTable _events;
        public Func<string, bool> KnownSelectorField { get; set; }

        public Compiler()
            : this(CreateDefaultTable())
        {
        }

        public Compiler(EventTable events)
        {
            _events = events ?? CreateDefaultTable();
        }

        public EventTable Events
        {
            get { return _events; }
        }

        public static EventTable CreateDefaultTable()
        {
            return EventTable.CreateDefault();
        }

        public CompileResult Compile(string source, string path = null)
        {
            ScriptFile file = Parser.Parse(source, path);
            var diagnostics = new List<Diagnostic>(file.Diagnostics);
            Validate(file, diagnostics);
            return new CompileResult(file, diagnostics);
        }

        public CompileResult Compile(ScriptFile file)
        {
            var diagnostics = new List<Diagnostic>(file.Diagnostics);
            Validate(file, diagnostics);
            return new CompileResult(file, diagnostics);
        }

        // ------------------------------------------------------------- events

        private void Validate(ScriptFile file, List<Diagnostic> diagnostics)
        {
            for (int i = 0; i < file.Blocks.Count; i++)
            {
                Block block = file.Blocks[i];
                bool ok = true;
                ok &= ExpandEvents(block, file.Disabled, diagnostics);
                ok &= ValidateCond(block.When, null, diagnostics);
                for (int s = 0; s < block.Statements.Count; s++)
                {
                    ok &= ValidateStatement(block.Statements[s], file, diagnostics);
                }
                if (!ok) block.IsValid = false;
            }
        }

        private bool ExpandEvents(Block block, bool testOnly, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            for (int i = 0; i < block.Trigger.Events.Count; i++)
            {
                EventRef reference = block.Trigger.Events[i];
                if (reference.KeyText != null)
                {
                    var chord = KeyChord.Parse(reference.KeyText);
                    if (block.Trigger.Timing == TimingWord.Before || chord == null)
                    {
                        diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                            block.Trigger.Timing == TimingWord.Before ? "compile.key_before" : "compile.key_invalid",
                            reference.KeyText));
                        ok = false;
                        continue;
                    }
                    string hook = block.Trigger.Timing == TimingWord.On ? chord.DownHook : chord.UpHook;
                    reference.BaseName = "key";
                    AddHook(reference.Hooks, hook);
                    if (!testOnly) AddHook(block.Hooks, hook);
                    continue;
                }
                EventDef definition;
                string hookName;
                if (!_events.TryResolve(reference.Name, out definition, out hookName, block.Language == null))
                {
                    string replacement;
                    if (_events.TryGetLegacy(reference.Name, out replacement))
                    {
                        if (!string.IsNullOrEmpty(replacement))
                        {
                            diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                                "compile.event_renamed", reference.Name, replacement, _events.BaseNamesText()));
                        }
                        else
                        {
                            diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                                "compile.event_removed", reference.Name, _events.BaseNamesText()));
                        }
                    }
                    else
                    {
                        diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                            "compile.unknown_event", reference.Name, _events.BaseNamesText()));
                    }
                    ok = false;
                    continue;
                }

                if (hookName != null)
                {
                    if (block.Trigger.Timing != TimingWord.On)
                    {
                        diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                            "compile.hook_requires_on", reference.Name, block.Trigger.TimingText));
                        ok = false;
                        continue;
                    }
                    reference.BaseName = hookName;
                    reference.IsFullHookName = true;
                    reference.Hooks.Add(hookName);
                    if (!testOnly || hookName == "test") AddHook(block.Hooks, hookName);
                    continue;
                }

                string[] hooks = definition.HooksFor(block.Trigger.Timing);
                if (hooks.Length == 0)
                {
                    diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                        "compile.timing_unsupported", definition.BaseName, block.Trigger.TimingText,
                        definition.AvailableTimingsText()));
                    ok = false;
                    continue;
                }

                reference.BaseName = definition.BaseName;
                for (int h = 0; h < hooks.Length; h++)
                {
                    AddHook(reference.Hooks, hooks[h]);
                    if (!testOnly || hooks[h] == "test") AddHook(block.Hooks, hooks[h]);
                }
            }
            return ok;
        }

        private static void AddHook(EventMask mask, string hook)
        {
            if (!mask.Contains(hook)) mask.Add(hook);
        }

        // --------------------------------------------------------- statements

        private bool ValidateStatement(Statement statement, ScriptFile file, List<Diagnostic> diagnostics)
        {
            if (statement is IfStatement branch)
            {
                bool valid = true;
                foreach (var arm in branch.Branches)
                {
                    valid &= ValidateCond(arm.Test, statement, diagnostics);
                    foreach (var child in arm.Body) valid &= ValidateStatement(child, file, diagnostics);
                }
                return valid;
            }
            var take = statement as Take;
            if (take != null)
            {
                bool ok = true;
                ok &= ValidateItemRef(take.Source, statement, diagnostics);
                if (take.To != null)
                {
                    ok &= ValidateAddrs(take.To, true, false, statement, diagnostics);
                }
                return ok;
            }

            var put = statement as Put;
            if (put != null)
            {
                return ValidateAddrs(put.To, true, true, statement, diagnostics)
                       & ValidateSelector(put.What, statement, diagnostics)
                       & ValidateCond(put.Where, statement, diagnostics);
            }

            if (statement is Forget) return true;

            var pour = statement as Pour;
            if (pour != null) return ValidatePour(pour, file, diagnostics);

            var within = statement as Within;
            if (within != null)
            {
                bool ok = ValidateAddrs(within.Scope, false, false, statement, diagnostics);
                for (int i = 0; i < within.Body.Count; i++)
                {
                    ok &= ValidateStatement(within.Body[i], file, diagnostics);
                }
                return ok;
            }

            var verb = statement as Verb;
            if (verb != null)
            {
                return ValidateItemRef(verb.Target, statement, diagnostics);
            }

            var pin = statement as Pin;
            if (pin != null) return ValidateItemRef(pin.Target, statement, diagnostics);

            var use = statement as UseOn;
            if (use != null)
            {
                return ValidateItemRef(use.Source, statement, diagnostics)
                       & ValidateItemRef(use.Target, statement, diagnostics);
            }

            return true;
        }

        private bool ValidateItemRef(ItemRef itemRef, Statement statement, List<Diagnostic> diagnostics)
        {
            if (itemRef == null) return true;
            bool ok = ValidateAddrs(itemRef.From, false, false, statement, diagnostics);
            ok &= ValidateSelector(itemRef.What, statement, diagnostics);
            ok &= ValidateCond(itemRef.Where, statement, diagnostics);
            return ok;
        }

        private bool ValidatePour(Pour pour, ScriptFile file, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            if (pour.From == null || pour.To == null)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "compile.pour_operands"));
                return false;
            }

            if (pour.From.Drain)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.From.Line, pour.From.Column, "compile.drain_target_only"));
                ok = false;
            }
            if (pour.To.Faucet)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.To.Line, pour.To.Column, "compile.faucet_source_only"));
                ok = false;
            }
            if (pour.From.Faucet && pour.To.Drain)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "compile.faucet_drain_forbidden"));
                ok = false;
            }

            if (pour.From.Ref != null) ok &= ValidateItemRef(pour.From.Ref, null, diagnostics);
            if (pour.To.Ref != null) ok &= ValidateItemRef(pour.To.Ref, null, diagnostics);

            if (pour.From.Ref != null && pour.To.Ref != null && SamePourOperand(pour.From.Ref, pour.To.Ref))
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "compile.pour_same_container"));
                ok = false;
            }
            return ok;
        }

        private static bool SamePourOperand(ItemRef a, ItemRef b)
        {
            // Ranked lists may select different instances of the same item type.
            bool Ranked(SelectionOptions o) => o.Count.HasValue || o.Sort.Specified;
            if (a.What?.Items.Length == 1 && b.What?.Items.Length == 1 &&
                a.What.Items[0].Kind == NameKind.Backtick && b.What.Items[0].Kind == NameKind.Backtick &&
                a.What.Items[0].Next == null && b.What.Items[0].Next == null &&
                a.What.Items[0].IsUid && a.What.Items[0].Text == b.What.Items[0].Text)
                return true;
            if (Ranked(a.Options) || Ranked(b.Options) || Ranked(a.FromOptions) || Ranked(b.FromOptions))
                return false; // Runtime still skips source == target.
            // `pour `uid` into `uid`` — same explicit instance, no addresses given.
            if (a.From.Length == 0 && b.From.Length == 0 &&
                a.What != null && b.What != null &&
                a.What.Items.Length == 1 && b.What.Items.Length == 1)
            {
                NameSpec left = a.What.Items[0];
                NameSpec right = b.What.Items[0];
                if (left.Next == null && right.Next == null && left.Kind == NameKind.Backtick && right.Kind == NameKind.Backtick &&
                    string.Equals(left.Text, right.Text, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            if (a.What == null || b.What == null || a.What.Items.Length != 1 || b.What.Items.Length != 1) return false;
            var x = a.What.Items[0];
            var y = b.What.Items[0];
            return x.Next == null && y.Next == null && x.Kind == y.Kind && x.Text == y.Text &&
                x.Kind != NameKind.Any && x.Modifiers.Length == 0 && y.Modifiers.Length == 0 &&
                x.Filter == null && y.Filter == null && SameSingleAddress(a, b);
        }

        private static bool SameSingleAddress(ItemRef a, ItemRef b)
        {
            if (a.From.Length != 1 || b.From.Length != 1) return false;
            Addr left = a.From[0];
            Addr right = b.From[0];
            if (left.Memory || right.Memory || left.Name?.Next != null || right.Name?.Next != null) return false;
            if (left.Text != right.Text || left.Pane != right.Pane) return false;
            var x = left.Name;
            var y = right.Name;
            while (x != null && y != null)
            {
                if (x.Pane != y.Pane || x.DeepPane != y.DeepPane || x.QuotedPane != y.QuotedPane ||
                    x.TabCaption != y.TabCaption) return false;
                x = x.BeforePane;
                y = y.BeforePane;
            }
            return x == null && y == null;
        }

        private bool ValidateAddrs(Addr[] addrs, bool isTarget, bool isPutTarget, Statement statement, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            if (addrs == null) return true;
            for (int i = 0; i < addrs.Length; i++)
            {
                ok &= ValidateAddr(addrs[i], isTarget, isPutTarget, statement, diagnostics);
            }
            return ok;
        }

        private bool ValidateAddr(Addr addr, bool isTarget, bool isPutTarget, Statement statement, List<Diagnostic> diagnostics)
        {
            if (addr == null) return true;
            if (addr.Memory)
            {
                if (!isTarget)
                {
                    // memory is a legal item source for item refs and `take * from memory`.
                    return true;
                }
                if (isPutTarget)
                {
                    diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column, "compile.put_memory_target"));
                    return false;
                }
                return true;
            }

            bool ok = ValidateCond(addr.With, statement, diagnostics);
            ok &= ValidatePath(addr.Name, statement, diagnostics);
            if (addr.CellSpecified && (addr.Cell.Kind == CellKind.Auto || addr.Cell.Kind == CellKind.Keep) && !isTarget)
            {
                diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                    "compile.cell_source_only", addr.Cell));
                ok = false;
            }
            if (addr.Name != null && addr.Name.Kind == NameKind.Bare)
            {
                string canonical;
                if (addr.Name.Link == Relation.Inherit && RootNames.TryResolve(addr.Name.Text, out canonical, !addr.Name.LanguageBound))
                {
                    addr.Name.Text = canonical;
                    if (addr.Name.Next == null && addr.Pane != null && !RootNames.Machine(canonical) && canonical != "backpack")
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                            "compile.root_pane", RootNames.Redact(canonical)));
                        ok = false;
                    }
                    if (string.Equals(canonical, "faucet", StringComparison.Ordinal))
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column, "compile.faucet_special"));
                        ok = false;
                    }
                    if (string.Equals(canonical, "drain", StringComparison.Ordinal))
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column, "compile.drain_special"));
                        ok = false;
                    }
                    if (string.Equals(canonical, "default", StringComparison.Ordinal) && isTarget && addr.Name.Next == null)
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column, "compile.default_source_only"));
                        ok = false;
                    }
                }
            }
            return ok;
        }

        private bool ValidateSelector(SelectorSpec spec, Statement statement, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            if (spec != null)
                foreach (var path in spec.Items) ok &= ValidatePath(path, statement, diagnostics);
            return ok;
        }

        private bool ValidatePath(NameSpec path, Statement statement, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            for (var n = path; n != null; n = n.Next)
            {
                ok &= ValidateCond(n.Filter, statement, diagnostics);
                ok &= ValidateSelector(n.Has?.What, statement, diagnostics);
                ok &= ValidateSelector(n.Exclude, statement, diagnostics);
                if (n.BeforePane != null) ok &= ValidatePath(n.BeforePane, statement, diagnostics);
            }
            return ok;
        }

        private bool ValidateAggregate(AggregateCall call, Statement statement, List<Diagnostic> diagnostics)
        {
            if (call == null) return true;
            bool valid = ValidateAddrs(call.From, false, false, statement, diagnostics);
            foreach (var branch in call.Branches)
            {
                valid &= ValidatePath(branch.Selector, statement, diagnostics);
                foreach (var step in branch.Steps) valid &= ValidateCond(step.Filter, statement, diagnostics);
            }
            return valid;
        }

        private bool ValidateCond(Cond cond, Statement statement, List<Diagnostic> diagnostics)
        {
            if (cond == null) return true;
            if (cond is CondAnd both) return ValidateCond(both.Left, statement, diagnostics) & ValidateCond(both.Right, statement, diagnostics);
            if (cond is CondOr either) return ValidateCond(either.Left, statement, diagnostics) & ValidateCond(either.Right, statement, diagnostics);
            if (cond is CondNot neg) return ValidateCond(neg.Inner, statement, diagnostics);
            bool valid = ValidateAggregate(cond.Aggregate, statement, diagnostics);
            if (cond is CondCompare comparison)
            {
                valid &= ValidateAggregate(comparison.RightAggregate, statement, diagnostics);
                valid &= ValidateCond(comparison.RightField, statement, diagnostics);
            }
            if (KnownSelectorField == null || statement == null) return valid;
            var field = (cond as CondCompare)?.Path ?? (cond as CondLike)?.Path ??
                (cond as CondRegexp)?.Path ?? (cond as CondIn)?.Path;
            if (field == null || field.IsEventField || KnownSelectorField(field.Name)) return valid;
            diagnostics.Add(Diagnostic.Error("脚本", field.Line, field.Column, "compile.selector_field", field.Name));
            return false;
        }
    }
}
