using System;
using System.Collections.Generic;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// One timing slot of one event. The slot tells which concrete ModHook a trigger word binds
    /// to: `very_before` → VeryEarly, `before` → Early, `on` → all slots, `after` → Late,
    /// `very_after` → VeryLate, `init` → Init (spec v0.30, section 8.4).
    /// </summary>
    public enum HookSlot
    {
        Init = 0,
        VeryEarly = 1,
        Early = 2,
        Normal = 3,
        Late = 4,
        VeryLate = 5
    }

    /// <summary>One event of appendix A: base name plus its concrete hook names.</summary>
    public sealed class EventDef
    {
        private static readonly HookSlot[] SlotOrder =
        {
            HookSlot.Init, HookSlot.VeryEarly, HookSlot.Early,
            HookSlot.Normal, HookSlot.Late, HookSlot.VeryLate
        };

        private readonly string[] _slots = new string[6];

        public EventDef(string baseName)
        {
            BaseName = baseName ?? string.Empty;
        }

        public string BaseName { get; private set; }

        public EventDef At(HookSlot slot, string hookName)
        {
            _slots[(int)slot] = hookName;
            return this;
        }

        public string HookAt(HookSlot slot)
        {
            return _slots[(int)slot];
        }

        public bool Has(HookSlot slot)
        {
            return _slots[(int)slot] != null;
        }

        public string[] HooksFor(TimingWord word)
        {
            var hooks = new List<string>();
            switch (word)
            {
                case TimingWord.VeryBefore:
                    Append(hooks, HookSlot.VeryEarly);
                    break;
                case TimingWord.Before:
                    Append(hooks, HookSlot.Early);
                    break;
                case TimingWord.On:
                    for (int i = 0; i < SlotOrder.Length; i++) Append(hooks, SlotOrder[i]);
                    break;
                case TimingWord.After:
                    Append(hooks, HookSlot.Late);
                    break;
                case TimingWord.VeryAfter:
                    Append(hooks, HookSlot.VeryLate);
                    break;
                case TimingWord.Init:
                    Append(hooks, HookSlot.Init);
                    break;
            }
            return hooks.ToArray();
        }

        public bool Supports(TimingWord word)
        {
            return HooksFor(word).Length > 0;
        }

        /// <summary>Available trigger words, ordered like appendix A, e.g. `before / on / after`.</summary>
        public string[] AvailableTimingWords()
        {
            var words = new List<string>();
            if (Has(HookSlot.Init)) words.Add("init");
            if (Has(HookSlot.VeryEarly)) words.Add("very_before");
            if (Has(HookSlot.Early)) words.Add("before");
            words.Add("on");
            if (Has(HookSlot.Late)) words.Add("after");
            if (Has(HookSlot.VeryLate)) words.Add("very_after");
            return words.ToArray();
        }

        public string AvailableTimingsText()
        {
            return Candidates.Join(AvailableTimingWords());
        }

        private void Append(List<string> hooks, HookSlot slot)
        {
            string hook = _slots[(int)slot];
            if (!string.IsNullOrEmpty(hook)) hooks.Add(hook);
        }

        public override string ToString()
        {
            return BaseName;
        }
    }

    /// <summary>
    /// The event table of appendix A (15 groups / 32 hooks). Event names are matched case
    /// sensitively; hook full names may only be used with `on`.
    /// </summary>
    public sealed class EventTable
    {
        private sealed class HookRef
        {
            public EventDef Event;
            public string HookName;
        }

        private readonly List<EventDef> _definitions = new List<EventDef>();
        private readonly Dictionary<string, EventDef> _byBaseName =
            new Dictionary<string, EventDef>(StringComparer.Ordinal);
        private readonly Dictionary<string, HookRef> _byHookName =
            new Dictionary<string, HookRef>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _byChineseName =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<EventDef> Definitions
        {
            get { return _definitions; }
        }

        public void Add(EventDef definition)
        {
            if (definition == null) return;
            _definitions.Add(definition);
            _byBaseName[definition.BaseName] = definition;

            for (int slot = 0; slot < 6; slot++)
            {
                string hook = definition.HookAt((HookSlot)slot);
                if (string.IsNullOrEmpty(hook)) continue;

                var reference = new HookRef { Event = definition, HookName = hook };
                _byHookName[hook] = reference;

                // Script side full name, e.g. `shutter_closed_late` for OnShutterClosedLate.
                string scriptName = ScriptFullName(definition.BaseName, (HookSlot)slot, hook);
                if (!string.IsNullOrEmpty(scriptName)) _byHookName[scriptName] = reference;
            }
        }

        private static string ScriptFullName(string baseName, HookSlot slot, string hookName)
        {
            string suffix;
            switch (slot)
            {
                case HookSlot.Init: suffix = "Init"; break;
                case HookSlot.VeryEarly: suffix = "VeryEarly"; break;
                case HookSlot.Early: suffix = "Early"; break;
                case HookSlot.Normal: suffix = "Normal"; break;
                case HookSlot.Late: suffix = "Late"; break;
                default: suffix = "VeryLate"; break;
            }

            // Only register a suffix alias when the hook really carries that suffix, so that
            // `on new_game_started` (no Normal suffix) keeps working as a base name.
            if (!hookName.EndsWith(suffix, StringComparison.Ordinal)) return null;

            string snake = suffix;
            switch (slot)
            {
                case HookSlot.VeryEarly: snake = "very_early"; break;
                case HookSlot.VeryLate: snake = "very_late"; break;
                case HookSlot.Init:
                case HookSlot.Early:
                case HookSlot.Normal:
                case HookSlot.Late: snake = suffix.ToLowerInvariant(); break;
            }
            return baseName + "_" + snake;
        }

        public void AddChineseName(string chinese, string baseName)
        {
            if (string.IsNullOrEmpty(chinese) || string.IsNullOrEmpty(baseName)) return;
            _byChineseName[chinese] = baseName;
        }

        public string[] BaseNames()
        {
            var names = new string[_definitions.Count];
            for (int i = 0; i < _definitions.Count; i++) names[i] = _definitions[i].BaseName;
            return names;
        }

        public string BaseNamesText()
        {
            return Candidates.Join(BaseNames());
        }

        /// <summary>
        /// Resolves an event token. `hookName` is non-null when the token was a full hook name
        /// (e.g. `shutter_closed_late`) rather than a base name.
        /// </summary>
        public bool TryResolve(string name, out EventDef definition, out string hookName)
        {
            definition = null;
            hookName = null;
            if (string.IsNullOrEmpty(name)) return false;

            EventDef baseDef;
            if (_byBaseName.TryGetValue(name, out baseDef))
            {
                definition = baseDef;
                return true;
            }

            HookRef hook;
            if (_byHookName.TryGetValue(name, out hook))
            {
                definition = hook.Event;
                hookName = hook.HookName;
                return true;
            }

            string chineseBase;
            if (_byChineseName.TryGetValue(name, out chineseBase) &&
                _byBaseName.TryGetValue(chineseBase, out baseDef))
            {
                definition = baseDef;
                return true;
            }

            return false;
        }

        public static EventTable CreateDefault()
        {
            var table = new EventTable();

            table.Add(new EventDef("customer_generate")
                .At(HookSlot.VeryEarly, "OnGenerateCustomerVeryEarly")
                .At(HookSlot.Early, "OnGenerateCustomerEarly")
                .At(HookSlot.Normal, "OnGenerateCustomerNormal")
                .At(HookSlot.Late, "OnGenerateCustomerLate")
                .At(HookSlot.VeryLate, "OnGenerateCustomerVeryLate"));

            table.Add(new EventDef("game_loaded")
                .At(HookSlot.Init, "OnGameLoadedInit")
                .At(HookSlot.Early, "OnGameLoadedEarly")
                .At(HookSlot.Normal, "OnGameLoadedNormal")
                .At(HookSlot.Late, "OnGameLoadedLate"));

            table.Add(new EventDef("shutter_opened")
                .At(HookSlot.Early, "OnShutterOpenedEarly")
                .At(HookSlot.Late, "OnShutterOpenedLate"));

            table.Add(new EventDef("shutter_closed")
                .At(HookSlot.Early, "OnShutterClosedEarly")
                .At(HookSlot.Late, "OnShutterClosedLate"));

            table.Add(new EventDef("going_sleep")
                .At(HookSlot.Early, "OnGoingSleepEarly")
                .At(HookSlot.Late, "OnGoingSleepLate"));

            table.Add(new EventDef("waking_up")
                .At(HookSlot.Early, "OnWakingUpEarly")
                .At(HookSlot.Late, "OnWakingUpLate"));

            table.Add(new EventDef("leaving_store")
                .At(HookSlot.Early, "OnLeavingStoreEarly")
                .At(HookSlot.Late, "OnLeavingStoreLate"));

            table.Add(new EventDef("returning_store")
                .At(HookSlot.Early, "OnReturningStoreEarly")
                .At(HookSlot.Late, "OnReturningStoreLate"));

            table.Add(new EventDef("nightly_services")
                .At(HookSlot.Early, "OnHandlingNightlyServicesEarly")
                .At(HookSlot.Late, "OnHandlingNightlyServicesLate"));

            table.Add(new EventDef("inventor_place_item")
                .At(HookSlot.Early, "OnPlaceInventorInventoryItemEarly")
                .At(HookSlot.Late, "OnPlaceInventorInventoryItemLate"));

            table.Add(new EventDef("new_game_started")
                .At(HookSlot.Normal, "OnNewGameStarted"));

            table.Add(new EventDef("afterhour_arrive")
                .At(HookSlot.Early, "OnAfterhourArriveEarly")
                .At(HookSlot.Late, "OnAfterhourArriveLate"));

            table.Add(new EventDef("afterhour_leave")
                .At(HookSlot.Early, "OnAfterhourLeaveEarly")
                .At(HookSlot.Late, "OnAfterhourLeaveLate"));

            table.Add(new EventDef("afterhour_event_started")
                .At(HookSlot.Normal, "OnAfterhourEventStarted"));

            table.Add(new EventDef("afterhour_event_ended")
                .At(HookSlot.Normal, "OnAfterhourEventEnded"));

            // Appendix F: Chinese event names are aliases, case has no effect on them.
            table.AddChineseName("关店", "shutter_closed");
            table.AddChineseName("开店", "shutter_opened");
            table.AddChineseName("睡觉", "going_sleep");
            table.AddChineseName("起床", "waking_up");
            table.AddChineseName("离店", "leaving_store");
            table.AddChineseName("回店", "returning_store");
            table.AddChineseName("顾客生成", "customer_generate");
            table.AddChineseName("游戏载入", "game_loaded");
            table.AddChineseName("夜间服务", "nightly_services");
            table.AddChineseName("博士生成物品", "inventor_place_item");
            table.AddChineseName("外出到场", "afterhour_arrive");
            table.AddChineseName("外出离场", "afterhour_leave");
            table.AddChineseName("外出事件开始", "afterhour_event_started");
            table.AddChineseName("外出事件结束", "afterhour_event_ended");
            table.AddChineseName("新游戏开始", "new_game_started");

            return table;
        }
    }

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

        public string[] ErrorMessages()
        {
            var list = new List<string>();
            for (int i = 0; i < Diagnostics.Count; i++)
            {
                if (Diagnostics[i].Severity == DiagnosticSeverity.Error) list.Add(Diagnostics[i].Message);
            }
            return list.ToArray();
        }

        public string Describe()
        {
            if (Diagnostics.Count == 0) return "编译成功，无诊断";
            var parts = new string[Diagnostics.Count];
            for (int i = 0; i < Diagnostics.Count; i++) parts[i] = Diagnostics[i].ToString();
            return string.Join(Environment.NewLine, parts);
        }
    }

    /// <summary>
    /// Lightweight compiler: expands trigger words into concrete ModHook name sets using the
    /// appendix A table, rejects unknown events / timings, and performs the load-time address
    /// checks that do not need a field registry (root + pane, illegal `pour` combinations).
    /// </summary>
    public sealed class Compiler
    {
        /// <summary>Root containers (appendix B).</summary>
        private static readonly string[] RootNames =
        {
            "inv", "back", "back_counter", "front", "doc", "showcase", "trash", "hidden",
            "sold", "vending_machine", "vending_fountain", "trashcan", "drain", "faucet",
            "cassette_player", "bazar_left", "swap_buffer", "afterhours"
        };

        /// <summary>Appendix F: Chinese root names → address.</summary>
        private static readonly string[] ChineseRoots =
        {
            "随身", "inv", "后台", "back", "柜台", "back_counter", "前台", "front",
            "单据", "doc", "展示柜", "showcase", "垃圾桶", "trash", "暗格", "hidden",
            "已售", "sold", "自动售货机", "vending_machine", "自动售水机", "vending_fountain",
            "大垃圾桶", "trashcan", "下水道", "drain", "水龙头", "faucet",
            "磁带机", "cassette_player", "集市左侧", "bazar_left",
            "交换缓冲", "swap_buffer", "通宵区", "afterhours"
        };

        private readonly EventTable _events;

        public Compiler()
            : this(EventTable.CreateDefault())
        {
        }

        public Compiler(EventTable events)
        {
            _events = events ?? EventTable.CreateDefault();
        }

        public EventTable Events
        {
            get { return _events; }
        }

        public CompileResult Compile(string source, string path = null)
        {
            return Compile(Parser.Parse(source, path));
        }

        public CompileResult Compile(ScriptFile file)
        {
            var diagnostics = new List<Diagnostic>();
            if (file != null)
            {
                diagnostics.AddRange(file.Diagnostics);
                for (int i = 0; i < file.Blocks.Count; i++)
                {
                    Block block = file.Blocks[i];
                    ResolveTrigger(block, diagnostics);
                    ValidateStatements(block, diagnostics);
                }
            }
            return new CompileResult(file, diagnostics);
        }

        // ---------------------------------------------------------------- trigger expansion

        private void ResolveTrigger(Block block, List<Diagnostic> diagnostics)
        {
            if (block.Trigger == null) return;
            TriggerSpec trigger = block.Trigger;

            for (int i = 0; i < trigger.Events.Count; i++)
            {
                EventRef reference = trigger.Events[i];
                EventDef definition;
                string hookName;

                if (!_events.TryResolve(reference.Name, out definition, out hookName))
                {
                    diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                        "未知事件 " + Quote(reference.Name) + "；" +
                        Candidates.List("可用事件", _events.BaseNames()) +
                        "；也可以写钩子全名（例：on shutter_closed_late）"));
                    block.IsValid = false;
                    continue;
                }

                reference.BaseName = definition.BaseName;

                if (hookName != null)
                {
                    if (trigger.Timing != TimingWord.On)
                    {
                        diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                            "钩子全名 " + Quote(reference.Name) + " 只能配 'on'（例：on " + reference.Name +
                            "）；按时机写请用基名，例：" + trigger.TimingText + " " + definition.BaseName));
                        block.IsValid = false;
                        continue;
                    }

                    reference.IsFullHookName = true;
                    reference.Hooks = new EventMask();
                    reference.Hooks.Add(hookName);
                    block.Hooks.Add(hookName);
                    continue;
                }

                reference.IsFullHookName = false;
                if (!definition.Supports(trigger.Timing))
                {
                    diagnostics.Add(Diagnostic.Error(block.Path, reference.Line, reference.Column,
                        "事件 " + Quote(definition.BaseName) + " 没有 " + Quote(trigger.TimingText) +
                        " 时机；" + Candidates.List("可用时机", definition.AvailableTimingWords())));
                    block.IsValid = false;
                    continue;
                }

                string[] hooks = definition.HooksFor(trigger.Timing);
                reference.Hooks = new EventMask();
                reference.Hooks.AddRange(hooks);
                block.Hooks.AddRange(hooks);
            }
        }

        // ---------------------------------------------------------------- load-time address checks

        private void ValidateStatements(Block block, List<Diagnostic> diagnostics)
        {
            for (int i = 0; i < block.Statements.Count; i++)
            {
                Statement statement = block.Statements[i];

                var take = statement as TakeStatement;
                if (take != null)
                {
                    ValidateAddresses(block, take.From, statement, diagnostics);
                    continue;
                }

                var put = statement as PutStatement;
                if (put != null)
                {
                    ValidateAddresses(block, put.To, statement, diagnostics);
                    continue;
                }

                var pour = statement as PourStatement;
                if (pour != null)
                {
                    ValidateAddresses(block, pour.From, statement, diagnostics);
                    ValidateAddresses(block, pour.To, statement, diagnostics);
                    ValidatePour(block, pour, diagnostics);
                }
            }
        }

        private void ValidateAddresses(Block block, AddressSpec[] addresses, Statement statement,
            List<Diagnostic> diagnostics)
        {
            if (addresses == null) return;
            for (int i = 0; i < addresses.Length; i++)
            {
                AddressSpec address = addresses[i];
                if (address == null || address.Name == null) continue;
                if (string.IsNullOrEmpty(address.Pane)) continue;
                if (address.Name.Kind != NameKind.Bare) continue;

                string root;
                if (!TryResolveRoot(address.Name.Text, out root)) continue;

                diagnostics.Add(Diagnostic.Error(block.Path, statement.Line, statement.Column,
                    "根容器 " + Quote(address.Name.Text) + " 没有栏，不能写栏后缀 " +
                    Quote(address.Pane) + "（栏只能写在物品容器上，例：fridge chill）"));
                block.IsValid = false;
            }
        }

        private void ValidatePour(Block block, PourStatement pour, List<Diagnostic> diagnostics)
        {
            bool sourceFaucet = ContainsRoot(pour.From, "faucet");
            bool sourceDrain = ContainsRoot(pour.From, "drain");
            bool targetFaucet = ContainsRoot(pour.To, "faucet");
            bool targetDrain = ContainsRoot(pour.To, "drain");

            if (sourceFaucet && targetDrain)
            {
                diagnostics.Add(Diagnostic.Error(block.Path, pour.Line, pour.Column,
                    "禁止 'from faucet to drain'：水龙头是生水源、下水道是丢弃目标，两者不能互相倾倒"));
                block.IsValid = false;
            }
            if (targetFaucet)
            {
                diagnostics.Add(Diagnostic.Error(block.Path, pour.Line, pour.Column,
                    "'pour' 的目标不能是 faucet：水龙头只是水源"));
                block.IsValid = false;
            }
            if (sourceDrain)
            {
                diagnostics.Add(Diagnostic.Error(block.Path, pour.Line, pour.Column,
                    "'pour' 的源不能是 drain：下水道只能作为丢弃目标"));
                block.IsValid = false;
            }

            if (pour.From == null || pour.To == null) return;
            for (int s = 0; s < pour.From.Length; s++)
            {
                for (int t = 0; t < pour.To.Length; t++)
                {
                    if (!SameAddress(pour.From[s], pour.To[t])) continue;
                    diagnostics.Add(Diagnostic.Error(block.Path, pour.Line, pour.Column,
                        "'pour' 的源和目标不能是同一个容器"));
                    block.IsValid = false;
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- helpers

        private static string Quote(string text)
        {
            return "'" + (text ?? string.Empty) + "'";
        }

        private static bool ContainsRoot(AddressSpec[] addresses, string root)
        {
            if (addresses == null) return false;
            for (int i = 0; i < addresses.Length; i++)
            {
                AddressSpec address = addresses[i];
                if (address == null || address.Name == null) continue;
                if (!string.IsNullOrEmpty(address.Pane)) continue;
                if (address.Name.Kind != NameKind.Bare) continue;
                if (address.Name.Modifiers != null && address.Name.Modifiers.Length > 0) continue;

                string resolved;
                if (TryResolveRoot(address.Name.Text, out resolved) &&
                    string.Equals(resolved, root, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool SameAddress(AddressSpec left, AddressSpec right)
        {
            if (left == null || right == null) return false;
            if (!string.Equals(left.Pane, right.Pane, StringComparison.Ordinal)) return false;
            if (left.Name == null || right.Name == null) return left.Name == right.Name;
            if (left.Name.Kind != right.Name.Kind) return false;

            string leftCore = NormalizedCore(left.Name);
            string rightCore = NormalizedCore(right.Name);
            if (!string.Equals(leftCore, rightCore, StringComparison.Ordinal)) return false;

            Modifier[] leftModifiers = left.Name.Modifiers ?? new Modifier[0];
            Modifier[] rightModifiers = right.Name.Modifiers ?? new Modifier[0];
            if (leftModifiers.Length != rightModifiers.Length) return false;
            for (int i = 0; i < leftModifiers.Length; i++)
            {
                if (leftModifiers[i].Kind != rightModifiers[i].Kind) return false;
                if (!string.Equals(leftModifiers[i].Value, rightModifiers[i].Value, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private static string NormalizedCore(NameSpec name)
        {
            if (name.Kind == NameKind.Bare)
            {
                string root;
                if (TryResolveRoot(name.Text, out root)) return root;
            }
            return name.Text ?? string.Empty;
        }

        private static bool TryResolveRoot(string text, out string root)
        {
            for (int i = 0; i < RootNames.Length; i++)
            {
                if (string.Equals(RootNames[i], text, StringComparison.Ordinal))
                {
                    root = RootNames[i];
                    return true;
                }
            }

            for (int i = 0; i < ChineseRoots.Length; i += 2)
            {
                if (string.Equals(ChineseRoots[i], text, StringComparison.Ordinal))
                {
                    root = ChineseRoots[i + 1];
                    return true;
                }
            }

            root = null;
            return false;
        }
    }
}
