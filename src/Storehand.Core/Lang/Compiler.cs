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
    /// Load-time validation for SCRIPT_SPEC v0.39: event expansion, address rules, virtual
    /// roots, `cell` placement rules and pour special words.
    /// </summary>
    public sealed class Compiler
    {
        private readonly EventTable _events;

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
            EventTable table = EventTable.CreateDefault();

            // The MOD-dispatched test event binds to a single synthetic hook regardless of the
            // timing word (spec 8.4).
            var test = new EventDef("test");
            test.At(HookSlot.Init, "test");
            test.At(HookSlot.VeryEarly, "test");
            test.At(HookSlot.Early, "test");
            test.At(HookSlot.Normal, "test");
            test.At(HookSlot.Late, "test");
            test.At(HookSlot.VeryLate, "test");
            table.Add(test);
            return table;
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
                ok &= ExpandEvents(block, diagnostics);
                for (int s = 0; s < block.Statements.Count; s++)
                {
                    ok &= ValidateStatement(block.Statements[s], file, diagnostics);
                }
                if (!ok) block.IsValid = false;
            }
        }

        private bool ExpandEvents(Block block, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            for (int i = 0; i < block.Trigger.Events.Count; i++)
            {
                EventRef reference = block.Trigger.Events[i];
                EventDef definition;
                string hookName;
                if (!_events.TryResolve(reference.Name, out definition, out hookName))
                {
                    diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                        "未知事件 '" + reference.Name + "'，可用：" + _events.BaseNamesText()));
                    ok = false;
                    continue;
                }

                if (hookName != null)
                {
                    if (block.Trigger.Timing != TimingWord.On)
                    {
                        diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                            "钩子全名 '" + reference.Name + "' 只能配 on，不能配 " + block.Trigger.TimingText));
                        ok = false;
                        continue;
                    }
                    reference.BaseName = definition.BaseName;
                    reference.IsFullHookName = true;
                    reference.Hooks.Add(hookName);
                    AddHook(block.Hooks, hookName);
                    continue;
                }

                string[] hooks = definition.HooksFor(block.Trigger.Timing);
                if (hooks.Length == 0)
                {
                    diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                        "事件 '" + definition.BaseName + "' 没有时机 '" + block.Trigger.TimingText + "'；可用：" +
                        definition.AvailableTimingsText()));
                    ok = false;
                    continue;
                }

                reference.BaseName = definition.BaseName;
                for (int h = 0; h < hooks.Length; h++)
                {
                    AddHook(reference.Hooks, hooks[h]);
                    AddHook(block.Hooks, hooks[h]);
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
            var take = statement as Take;
            if (take != null)
            {
                bool ok = true;
                ok &= ValidateAddrs(take.Source.From, false, false, statement, diagnostics);
                ok &= ValidateCond(take.Source.Where, statement, diagnostics);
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
            ok &= ValidateCond(itemRef.Where, statement, diagnostics);
            return ok;
        }

        private bool ValidatePour(Pour pour, ScriptFile file, List<Diagnostic> diagnostics)
        {
            bool ok = true;
            if (pour.From == null || pour.To == null)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "'pour' 需要源和目标"));
                return false;
            }

            if (pour.From.Drain)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.From.Line, pour.From.Column, "'drain' 只能作 pour 的目标"));
                ok = false;
            }
            if (pour.To.Faucet)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.To.Line, pour.To.Column, "'faucet' 只能作 pour 的来源"));
                ok = false;
            }
            if (pour.From.Faucet && pour.To.Drain)
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "禁止 'pour faucet into drain'"));
                ok = false;
            }

            if (pour.From.Ref != null) ok &= ValidateItemRef(pour.From.Ref, null, diagnostics);
            if (pour.To.Ref != null) ok &= ValidateItemRef(pour.To.Ref, null, diagnostics);

            if (pour.From.Ref != null && pour.To.Ref != null && SamePourOperand(pour.From.Ref, pour.To.Ref))
            {
                diagnostics.Add(Diagnostic.Error(file.Path, pour.Line, pour.Column, "pour 的源和目标不能是同一个容器"));
                ok = false;
            }
            return ok;
        }

        private static bool SamePourOperand(ItemRef a, ItemRef b)
        {
            // `pour `uid` into `uid`` — same explicit instance, no addresses given.
            if (a.From.Length == 0 && b.From.Length == 0 &&
                a.What != null && b.What != null &&
                a.What.Items.Length == 1 && b.What.Items.Length == 1)
            {
                NameSpec left = a.What.Items[0];
                NameSpec right = b.What.Items[0];
                if (left.Kind == NameKind.Backtick && right.Kind == NameKind.Backtick &&
                    string.Equals(left.Text, right.Text, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return SameSingleAddress(a, b);
        }

        private static bool SameSingleAddress(ItemRef a, ItemRef b)
        {
            if (a.From.Length != 1 || b.From.Length != 1) return false;
            Addr left = a.From[0];
            Addr right = b.From[0];
            if (left.Memory || right.Memory) return false;
            return string.Equals(left.Text, right.Text, StringComparison.Ordinal)
                   && left.Pane == right.Pane;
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
                    // memory is a legal item source for item refs and `take from memory`.
                    return true;
                }
                if (isPutTarget)
                {
                    diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column, "'put' 不能以 memory 为目标（memory 是暂存）"));
                    return false;
                }
                return true;
            }

            bool ok = ValidateCond(addr.With, statement, diagnostics);
            if (addr.CellSpecified && (addr.Cell.Kind == CellKind.Auto || addr.Cell.Kind == CellKind.Keep) && !isTarget)
            {
                diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                    "cell " + addr.Cell + " 只用于目标地址，不能写在来源上"));
                ok = false;
            }
            if (addr.CellSpecified && addr.Cell.Kind == CellKind.At && addr.Name != null &&
                addr.Name.Kind != NameKind.Any && IsRootName(addr.Name.Text))
            {
                // Roots have no panes but do have grids; allowed. No check here.
            }

            if (addr.Name != null && addr.Name.Kind == NameKind.Bare)
            {
                string canonical;
                if (TryCanonicalRoot(addr.Name.Text, out canonical))
                {
                    addr.Name.Text = canonical;
                    if (addr.Pane != null)
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                            "根容器 '" + canonical + "' 没有栏，不能写栏后缀"));
                        ok = false;
                    }
                    if (string.Equals(canonical, "faucet", StringComparison.Ordinal))
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                            "faucet 只能作为 pour 的来源特判词"));
                        ok = false;
                    }
                    if (string.Equals(canonical, "drain", StringComparison.Ordinal))
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                            "drain 只能作为 pour 的目标特判词"));
                        ok = false;
                    }
                    if (string.Equals(canonical, "default", StringComparison.Ordinal) && isTarget)
                    {
                        diagnostics.Add(Diagnostic.Error("脚本", addr.Line, addr.Column,
                            "默认/default 只能作为来源"));
                        ok = false;
                    }
                }
            }
            return ok;
        }

        private bool ValidateCond(Cond cond, Statement statement, List<Diagnostic> diagnostics)
        {
            // Field existence is checked by the provider registry at runtime (see
            // PROVIDER_SPEC); arity/type checks are a later stage.
            return true;
        }

        // ------------------------------------------------------------ roots

        private static readonly Dictionary<string, string> Roots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "inv", "inv" }, { "back", "back" }, { "back_counter", "back_counter" }, { "front", "front" },
            { "doc", "doc" }, { "showcase", "showcase" }, { "trash", "trash" }, { "hidden", "hidden" },
            { "sold", "sold" }, { "vending_machine", "vending_machine" },
            { "vending_fountain", "vending_fountain" }, { "trashcan", "trashcan" },
            { "drain", "drain" }, { "faucet", "faucet" }, { "cassette_player", "cassette_player" },
            { "bazar_left", "bazar_left" }, { "swap_buffer", "swap_buffer" }, { "afterhours", "afterhours" }
        };

        private static readonly Dictionary<string, string> ChineseRoots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "随身", "inv" }, { "后台", "back" }, { "后仓", "back" }, { "柜台", "back_counter" },
            { "前台", "front" }, { "单据", "doc" }, { "展示柜", "showcase" }, { "小垃圾桶", "trash" },
            { "暗格", "hidden" }, { "已售", "sold" }, { "自动售货机", "vending_machine" },
            { "自动售水机", "vending_fountain" }, { "大垃圾桶", "trashcan" },
            { "下水道", "drain" }, { "水龙头", "faucet" }, { "磁带机", "cassette_player" },
            { "集市左侧", "bazar_left" }, { "交换缓冲", "swap_buffer" }, { "通宵区", "afterhours" },
            { "默认", "default" }, { "垃圾桶", "trashbin" }
        };

        private static bool IsRootName(string text)
        {
            string canonical;
            return TryCanonicalRoot(text, out canonical);
        }

        private static bool TryCanonicalRoot(string text, out string canonical)
        {
            if (string.IsNullOrEmpty(text))
            {
                canonical = null;
                return false;
            }
            if (string.Equals(text, "default", StringComparison.OrdinalIgnoreCase)) { canonical = "default"; return true; }
            if (string.Equals(text, "trashbin", StringComparison.OrdinalIgnoreCase)) { canonical = "trashbin"; return true; }
            if (Roots.TryGetValue(text, out canonical)) return true;
            if (ChineseRoots.TryGetValue(text, out canonical)) return true;
            return false;
        }

        private static readonly Dictionary<string, string> ChineseEvents = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "关店", "shutter_closed" }, { "开店", "shutter_opened" },
            { "睡觉", "going_sleep" }, { "起床", "waking_up" },
            { "离店", "leaving_store" }, { "回店", "returning_store" },
            { "顾客生成", "customer_generate" }, { "游戏载入", "game_loaded" },
            { "夜间服务", "nightly_services" }, { "博士生成物品", "inventor_place_item" },
            { "外出到场", "afterhour_arrive" }, { "外出离场", "afterhour_leave" },
            { "外出事件开始", "afterhour_event_started" }, { "外出事件结束", "afterhour_event_ended" },
            { "新游戏开始", "new_game_started" }
        };
    }
}
