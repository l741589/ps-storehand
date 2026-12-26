using System;
using System.Collections.Generic;
using Storehand.Core.Lang;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// Recursive-descent parser for SCRIPT_SPEC v0.39. Statements are self-delimiting; no
    /// newlines or semicolons are required. A failed block is dropped and parsing resumes at
    /// the next trigger word, keeping do/end depth.
    /// </summary>
    public sealed partial class Parser
    {
        private readonly List<Token> _tokens;
        private readonly List<Diagnostic> _diagnostics;
        private readonly List<LangDirective> _directives;
        private readonly string _path;

        private int _position;
        private int _doDepth;
        private bool _blockHadError;

        private Parser(LexResult lex, string path)
        {
            _tokens = lex.Tokens;
            _diagnostics = new List<Diagnostic>(lex.Diagnostics);
            _directives = lex.Directives;
            _path = path;
        }

        public static ScriptFile Parse(string source, string path = null)
        {
            LexResult lex = Lexer.Tokenize(source, path);
            var file = new Parser(lex, path).ParseFile(source);
            file.Disabled = lex.Disabled;
            return file;
        }

        private ScriptFile ParseFile(string source)
        {
            var file = new ScriptFile { Path = _path, Source = source };
            ApplyLangDirectives(file);
            foreach (var token in _tokens)
                if (token.IsKeyword("per")) AddErrorCode(token, "parse.per_unsupported");

            while (!AtEnd)
            {
                if (!IsTriggerWord(Current))
                {
                    AddErrorCode(Current, "parse.expected_trigger", Current.Describe());
                    Advance();
                    continue;
                }

                Block block = TryParseBlock();
                if (block != null)
                {
                    file.Blocks.Add(block);
                    AppendBlockDiagnostics(file, block);
                }
            }

            file.Diagnostics.AddRange(_diagnostics);
            return file;
        }

        private void AppendBlockDiagnostics(ScriptFile file, Block block)
        {
            // Block-level diagnostics are already in the global bag; nothing to split out.
        }

        private void ApplyLangDirectives(ScriptFile file)
        {
            int firstBlockOffset = -1;
            for (int i = 0; i < _tokens.Count; i++)
            {
                if (IsTriggerWord(_tokens[i])) { firstBlockOffset = _tokens[i].Start; break; }
            }

            bool declared = false;
            int declaredLine = 0;
            for (int i = 0; i < _directives.Count; i++)
            {
                LangDirective directive = _directives[i];
                if (firstBlockOffset >= 0 && directive.Offset > firstBlockOffset)
                {
                    AddErrorAtCode(directive.Line, directive.Column, "parse.lang_before_block");
                    continue;
                }
                if (declared)
                {
                    AddErrorAtCode(directive.Line, directive.Column, "parse.lang_duplicate", declaredLine);
                    continue;
                }
                declared = true;
                declaredLine = directive.Line;
                if (!directive.IsValid) continue;
                file.LanguageDeclared = true;
                for (int l = 0; l < directive.Languages.Length; l++) file.Languages.Add(directive.Languages[l]);
            }
        }

        // ------------------------------------------------------------- block

        private Block TryParseBlock()
        {
            Token timingToken = Current;
            Storehand.Core.Lang.TimingWord timing;
            bool deprecatedTiming = IsDeprecatedTimingWord(timingToken);
            if (deprecatedTiming)
            {
                AddErrorCode(timingToken, "parse.timing_deprecated", timingToken.Text);
                timing = Storehand.Core.Lang.TimingWord.On;
            }
            else if (!TryTimingWord(timingToken, out timing))
            {
                AddErrorCode(timingToken, "parse.unknown_timing", timingToken.Describe());
                Advance();
                return null;
            }
            Advance();

            var block = new Block
            {
                Path = _path,
                Line = timingToken.Line,
                Column = timingToken.Column,
                Trigger = new TriggerSpec
                {
                    Timing = timing,
                    TimingText = timingToken.Text,
                    Line = timingToken.Line,
                    Column = timingToken.Column
                }
            };

            try
            {
                ParseEventList(block.Trigger);
                if (IsKeyword("when"))
                {
                    Advance();
                    block.Trigger.When = ParseCond();
                }
                ExpectKeyword("do", "parse.block_needs_do");
                _doDepth = 1;
                _blockHadError = false;
                while (!AtEnd && !IsKeyword("end"))
                {
                    Statement statement = TryParseStatement();
                    if (statement != null) block.Statements.Add(statement);
                }
                if (_blockHadError) block.IsValid = false;
                if (AtEnd)
                {
                    AddErrorAtCode(timingToken.Line, timingToken.Column, "parse.block_missing_end", timingToken.Line);
                    block.IsValid = false;
                }
                else
                {
                    Advance(); // end
                    _doDepth = 0;
                }
            }
            catch (ParseError error)
            {
                AddErrorCode(error.Token, error.Code, error.Args);
                block.IsValid = false;
                Recover();
            }
            if (deprecatedTiming) block.IsValid = false;
            return block;
        }

        private void ParseEventList(TriggerSpec trigger)
        {
            while (true)
            {
                Token name = Current;
                if (name.Kind != TokenKind.Identifier)
                {
                    throw Fail(name, "parse.event_name_required", trigger.TimingText);
                }
                Advance();
                string keyText = name.IsKeyword("key") ? Expect(TokenKind.String, "parse.key_string").Text : null;
                trigger.Events.Add(new EventRef
                {
                    Name = name.Text,
                    KeyText = keyText,
                    Line = name.Line,
                    Column = name.Column
                });
                if (Current.Kind != TokenKind.Comma) break;
                Advance();
            }
        }

        // --------------------------------------------------------- statements

        private Statement TryParseStatement()
        {
            int startPosition = _position;
            try
            {
                if (IsKeyword("take")) return ParseTake();
                if (IsKeyword("put")) return ParsePut();
                if (IsKeyword("forget")) return ParseForget();
                if (IsKeyword("pour")) return ParsePour();
                if (IsKeyword("if")) return ParseIf();
                if (IsKeyword("within")) return ParseWithin();
                if (IsKeyword("activate")) return ParseVerb(VerbKind.Activate);
                if (IsKeyword("toggle")) return ParseVerb(VerbKind.Toggle);
                if (IsKeyword("unload")) return ParseVerb(VerbKind.Unload);
                if (IsKeyword("pin")) return ParsePin();
                if (IsKeyword("use")) return ParseUseOn();

                Token token = Current;
                _blockHadError = true;
                AddErrorCode(token, "parse.statement_expected", token.Describe());
                Advance();
                if (_position == startPosition) Advance();
                return null;
            }
            catch (ParseError error)
            {
                AddErrorCode(error.Token, error.Code, error.Args);
                _blockHadError = true;
                SkipFailedStatement();
                return null;
            }
        }

        private void SkipFailedStatement()
        {
            int guard = 0;
            while (!AtEnd && guard++ < 4096)
            {
                if (Current.IsKeyword("do")) _doDepth++;
                else if (Current.IsKeyword("end"))
                {
                    if (_doDepth <= 1) return;
                    _doDepth--;
                }
                else if (IsStatementStart(Current) || IsTriggerWord(Current)) return;
                Advance();
            }
        }

        private Take ParseTake()
        {
            Token start = Current;
            Advance();
            var take = new Take { Line = start.Line, Column = start.Column };

            take.Source = ParseItemRef();

            if (IsKeyword("to"))
            {
                Advance();
                take.ToSpecified = true;
                Addr memory = TryParseMemoryAddr();
                if (memory != null)
                {
                    take.To = new[] { memory };
                }
                else
                {
                    take.To = ParseAddrList(out take.ToOptions, false, true);
                }
                if (IsKeyword("overflow"))
                {
                    Advance();
                    take.Overflow = ParseOverflow(out take.RepeatLimit);
                    take.OverflowSpecified = true;
                }
            }
            return take;
        }

        private Put ParsePut()
        {
            Token start = Current;
            Advance();
            var put = new Put { Line = start.Line, Column = start.Column };

            put.Options = ParseOptions();
            if (CanStartSelectorItem())
            {
                put.What = ParseSelector();
                RequireFlat(put.What);
            }
            if (IsKeyword("where"))
            {
                Advance();
                put.Where = ParseCond();
            }

            ExpectKeyword("to", "parse.put_needs_to");
            put.To = ParseAddrList(out put.ToOptions, false, true);
            if (IsKeyword("overflow"))
            {
                Advance();
                put.Overflow = ParseOverflow(out put.RepeatLimit);
                put.OverflowSpecified = true;
            }
            return put;
        }

        private Forget ParseForget()
        {
            Token start = Current;
            Advance();
            return new Forget { Line = start.Line, Column = start.Column };
        }

        private Pour ParsePour()
        {
            Token start = Current;
            Advance();
            var pour = new Pour { Line = start.Line, Column = start.Column };
            pour.From = ParsePourOperand();
            ExpectKeyword("into", "parse.pour_needs_into");
            pour.To = ParsePourOperand();
            return pour;
        }

        private PourOperand ParsePourOperand()
        {
            Token token = Current;
            if (token.Kind == TokenKind.Identifier && token.IsKeyword("faucet"))
            {
                Advance();
                return new PourOperand { Faucet = true, Line = token.Line, Column = token.Column };
            }
            if (token.Kind == TokenKind.Identifier && token.IsKeyword("drain"))
            {
                Advance();
                return new PourOperand { Drain = true, Line = token.Line, Column = token.Column };
            }
            ItemRef itemRef = ParseItemRef(true);
            return new PourOperand { Ref = itemRef, Line = itemRef.Line, Column = itemRef.Column };
        }

        private Within ParseWithin()
        {
            Token start = Current;
            Advance();
            var within = new Within { Line = start.Line, Column = start.Column };
            within.Scope = ParseAddrList(out within.ScopeOptions, true, true);
            ExpectKeyword("do", "parse.within_needs_do");
            _doDepth++;
            while (!AtEnd && !IsKeyword("end"))
            {
                Statement statement = TryParseStatement();
                if (statement != null) within.Body.Add(statement);
            }
            if (AtEnd)
            {
                throw Fail(start, "parse.within_missing_end");
            }
            Advance();
            _doDepth--;
            return within;
        }

        private Verb ParseVerb(VerbKind kind)
        {
            Token start = Current;
            Advance();
            return new Verb
            {
                VerbKind = kind,
                Target = ParseItemRef(),
                Line = start.Line,
                Column = start.Column
            };
        }

        private Pin ParsePin()
        {
            Token start = Current;
            Advance();
            ItemRef target = ParseItemRef();
            Token state = Current;
            if (!IsKeyword("on") && !IsKeyword("off"))
            {
                throw Fail(state, "parse.pin_state_required");
            }
            Advance();
            return new Pin
            {
                Target = target,
                State = state.IsKeyword("on"),
                Line = start.Line,
                Column = start.Column
            };
        }

        private UseOn ParseUseOn()
        {
            Token start = Current;
            Advance();
            ItemRef source = ParseItemRef();
            ExpectKeyword("on", "parse.use_needs_on");
            ItemRef target = ParseItemRef();
            return new UseOn { Source = source, Target = target, Line = start.Line, Column = start.Column };
        }

        private Storehand.Core.Lang.Overflow ParseOverflow(out int repeatLimit)
        {
            repeatLimit = 0;
            Token token = Current;
            if (token.Kind != TokenKind.Identifier)
            {
                throw Fail(token, "parse.overflow_required");
            }
            if (token.IsKeyword("skip")) { Advance(); return Storehand.Core.Lang.Overflow.Skip; }
            if (token.IsKeyword("stop")) { Advance(); return Storehand.Core.Lang.Overflow.Stop; }
            if (token.IsKeyword("repeat"))
            {
                Advance();
                repeatLimit = 1000;
                if (Current.Kind == TokenKind.Integer)
                {
                    if (!int.TryParse(Current.Text, out repeatLimit) || repeatLimit <= 0)
                        throw Fail(Current, "parse.repeat_limit");
                    Advance();
                }
                return Storehand.Core.Lang.Overflow.Repeat;
            }
            throw Fail(token, "parse.overflow_invalid");
        }

        // ------------------------------------------------------------- itemRef

        private void RequireFlat(SelectorSpec spec)
        {
            if (spec == null) return;
            foreach (var n in spec.Items)
                if (n.Next != null || n.Global || n.Link != Relation.Inherit)
                    throw Fail(Current, "parse.memory_path");
        }

        private SelectionOptions ParseOptions()
        {
            var options = new SelectionOptions();
            if (Current.Kind == TokenKind.Integer)
            {
                if (!int.TryParse(Current.Text, out int count)) throw Fail(Current, "parse.selection_count");
                options.Count = count;
                Advance();
                if (IsKeyword("per")) Advance(); // Already diagnosed.
            }
            if (IsKeyword("max") || IsKeyword("min")) options.Sort = ParseSort();
            return options;
        }

        private ItemRef ParseItemRef(bool pour = false)
        {
            var itemRef = new ItemRef { Line = Current.Line, Column = Current.Column };
            itemRef.Options = ParseOptions();
            if (!CanStartSelectorItem() || (pour && (IsKeyword("faucet") || IsKeyword("drain"))))
                throw Fail(Current, "parse.selector_required");
            itemRef.What = ParseSelector();

            // v0.39 EBNF puts `where` after `from`, but the spec examples also use
            // `where ... from ...`; accept both orders, each clause at most once.
            bool seenFrom = false;
            bool seenWhere = false;
            while (true)
            {
                if (!seenFrom && IsKeyword("from"))
                {
                    seenFrom = true;
                    Advance();
                    Addr memory = TryParseMemoryAddr();
                    if (memory != null)
                    {
                        RequireFlat(itemRef.What);
                        itemRef.FromMemory = true;
                    }
                    else
                    {
                        itemRef.From = ParseAddrList(out itemRef.FromOptions);
                    }
                    continue;
                }
                if (!seenWhere && IsKeyword("where"))
                {
                    seenWhere = true;
                    Advance();
                    itemRef.Where = ParseCond();
                    continue;
                }
                break;
            }
            return itemRef;
        }

        private SortKeySpec ParseSort()
        {
            Token op = Current; // max | min
            Advance();
            ExpectKeyword("by", "parse.sort_key_required", op.Text);
            Token key = Current;
            if (key.Kind != TokenKind.Identifier)
            {
                throw Fail(key, "parse.sort_key_value");
            }
            Advance();
            string path = key.Text;
            if (Current.Kind == TokenKind.Colon)
            {
                Advance();
                Token scoped = Current;
                if (scoped.Kind != TokenKind.Identifier)
                {
                    throw Fail(scoped, "parse.sort_key_scope");
                }
                path = path + ":" + scoped.Text;
                Advance();
            }
            return new SortKeySpec
            {
                Path = path,
                Descending = op.IsKeyword("max"),
                Specified = true,
                Line = op.Line,
                Column = op.Column
            };
        }

        // ------------------------------------------------------------ addresses

        private Addr[] ParseAddrList(out SelectionOptions options, bool scope = true, bool filter = false)
        {
            options = ParseOptions();
            if (Current.Kind == TokenKind.Identifier && IsMemoryWord(Current))
                throw Fail(Current, "parse.selector_required");
            var addrs = new List<Addr>();
            addrs.Add(ParseAddr(scope));
            while (Current.Kind == TokenKind.Comma)
            {
                Advance();
                addrs.Add(ParseAddr(scope));
            }
            if (filter && IsKeyword("where"))
            {
                Advance();
                var cond = ParseCond();
                foreach (var addr in addrs) addr.With = cond;
            }
            return addrs.ToArray();
        }

        /// <summary>`memory` / `暂存` as an address; returns null when the current token is not one.</summary>
        private Addr TryParseMemoryAddr()
        {
            if (Current.Kind == TokenKind.Identifier && IsMemoryWord(Current))
            {
                Token token = Current;
                Advance();
                return new Addr { Memory = true, Line = token.Line, Column = token.Column };
            }
            return null;
        }

        private Addr ParseAddr(bool scope)
        {
            var addr = new Addr { Line = Current.Line, Column = Current.Column };
            addr.Name = ParsePathNode(scope);
            var last = addr.Name;
            while (last.Next != null) last = last.Next;
            for (var n = addr.Name; n != last; n = n.Next)
                if (n.Cell.HasValue && n.Cell.Value.Kind != CellKind.At)
                    throw Fail(Current, "parse.cell_required");
            addr.Pane = last.Pane;
            addr.CellSpecified = last.Cell.HasValue;
            addr.Cell = last.Cell ?? CellSpec.Auto;
            return addr;
        }

        private CellSpec ParseCell()
        {
            Token cell = Current;
            if (IsKeyword("auto")) { Advance(); return CellSpec.Auto; }
            if (IsKeyword("keep")) { Advance(); return CellSpec.Keep; }
            if (Current.Kind != TokenKind.Integer)
            {
                throw Fail(Current, "parse.cell_required");
            }
            int x = (int)Current.IntegerValue;
            Advance();
            if (Current.Kind != TokenKind.Integer)
            {
                throw Fail(Current, "parse.cell_xy_required");
            }
            int y = (int)Current.IntegerValue;
            Advance();
            int rot = 0;
            bool flip = false;
            if (IsKeyword("rot"))
            {
                Advance();
                if (Current.Kind != TokenKind.Integer) throw Fail(Current, "parse.rot_required");
                rot = (int)Current.IntegerValue;
                Advance();
            }
            if (IsKeyword("flip")) { Advance(); flip = true; }
            if (rot != 0 && rot != 90 && rot != 180 && rot != 270)
            {
                throw Fail(cell, "parse.rot_invalid");
            }
            return new CellSpec(CellKind.At, x, y, rot, flip);
        }

        // ------------------------------------------------------------ selector

        private SelectorSpec ParseSelector(bool insideHas = false)
        {
            var spec = new SelectorSpec { Line = Current.Line, Column = Current.Column };
            var items = new List<NameSpec>();
            items.Add(ParsePathNode(false));
            while (Current.Kind == TokenKind.Comma)
            {
                Advance();
                if (insideHas && StartsPanel()) throw Fail(Current, "parse.selector_required");
                items.Add(ParsePathNode(false));
            }
            foreach (var item in items)
                for (var n = item; n != null; n = n.Next)
                    if (n.Cell.HasValue && (n.Cell.Value.Kind != CellKind.At || n.Cell.Value.Flip || n.Cell.Value.Rot != 0))
                        throw Fail(Current, "parse.cell_required");
            spec.Items = items.ToArray();
            return spec;
        }

        private bool StartsPanel() => Current.Kind == TokenKind.Colon && Peek(1).Kind == TokenKind.Colon;

        private Relation ReadRelation()
        {
            if (Current.Kind != TokenKind.Greater) return Relation.Inherit;
            Token first = Advance();
            if (Current.Kind != TokenKind.Greater || first.End != Current.Start) return Relation.Direct;
            Advance();
            return Relation.Deep;
        }

        private NameSpec ParsePathNode(bool scope, bool project = false)
        {
            Relation link = ReadRelation();
            NameSpec head = ParseSelItem(project), node = head;
            if (head.Global && link != Relation.Inherit) throw Fail(Current, "parse.selector_required");
            head.Link = link;
            while (CanStartSelectorItem() && !(project && Current.Kind == TokenKind.Dot))
            {
                if (Current.Kind == TokenKind.Greater && Peek(1).Kind == TokenKind.Integer) break;
                link = ReadRelation();
                if (!CanStartSelectorItem() && scope && link != Relation.Inherit)
                {
                    head.Tail = link;
                    break;
                }
                node.Next = ParseSelItem(project);
                node = node.Next;
                if (node.Global) throw Fail(Current, "parse.selector_required");
                node.Link = link == Relation.Inherit ? Relation.Deep : link;
            }
            return head;
        }

        private NameSpec ParseSelItem(bool project = false)
        {
            int begin = _position;
            var core = CanStartSelectorCore() ? ParseNameCore() : NameSpec.AnyName();
            var mods = new List<Modifier>();
            while (begin == _position || _tokens[_position-1].End == Current.Start)
            {
                if (project && Current.Kind == TokenKind.Dot) break;
                if (Current.Kind == TokenKind.Hash || Current.Kind == TokenKind.At || Current.Kind == TokenKind.Dot)
                    mods.Add(ParseModifier());
                else if (Current.Kind == TokenKind.LBracket)
                {
                    Advance();
                    core.Filter = ParseCond();
                    Expect(TokenKind.RBracket, "parse.selector_required");
                }
                else if (Current.Kind == TokenKind.Colon)
                {
                    Advance();
                    if (Current.Kind == TokenKind.Colon)
                    {
                        Advance();
                        bool deep = Current.Kind == TokenKind.Colon;
                        if (deep) Advance();
                        bool named = Current.Kind == TokenKind.Identifier ||
                            (Current.Kind == TokenKind.String && !string.IsNullOrEmpty(Current.Text));
                        if (!named && (deep || (Current.Kind != TokenKind.Integer && Current.Kind != TokenKind.Star)))
                            throw Fail(Current, deep ? "parse.deep_pane_name" : "parse.selector_required");
                        core.BeforePane = new NameSpec { Pane = core.Pane, BeforePane = core.BeforePane, Filter = core.Filter, Has = core.Has, Exclude = core.Exclude,
                            TabCaption = core.TabCaption, QuotedPane = core.QuotedPane, DeepPane = core.DeepPane,
                            EmptyOnly = core.EmptyOnly, FullOnly = core.FullOnly };
                        core.Filter = null;
                        core.Has = null;
                        core.Exclude = null;
                        core.EmptyOnly = core.FullOnly = false;
                        core.Pane = Current.Kind == TokenKind.Star ? "*" : Current.Text;
                        core.DeepPane = deep;
                        core.QuotedPane = Current.Kind == TokenKind.String;
                        // Keep the spelling before localized panel roles are bound.
                        core.TabCaption = named ? Current.Text : null;
                        Advance();
                        continue;
                    }
                    var pseudo = Expect(TokenKind.Identifier, "parse.selector_required");
                    string kind = pseudo.Text.ToLowerInvariant();
                    switch (kind)
                    {
                        case "root":
                            if (_position != begin + 2) throw Fail(pseudo, "parse.selector_required");
                            core.Global = true;
                            break;
                        case "empty": core.EmptyOnly = true; break;
                        case "full": core.FullOnly = true; break;
                        case "has": case "not": case "at": case "cell":
                            Expect(TokenKind.LParen, "parse.selector_required");
                            if (kind == "has")
                            {
                                bool panels = StartsPanel();
                                var has = new HasSpec { Panels = panels, What = ParseSelector(true) };
                                if (panels && (has.What.Items.Length != 1 || has.What.Items[0].Next != null ||
                                    has.What.Items[0].Modifiers.Length != 0 || has.What.Items[0].Cell.HasValue || has.What.Items[0].At.HasValue))
                                    throw Fail(Current, "parse.selector_required");
                                if (TryCompareOp(Current, out var op))
                                {
                                    Advance();
                                    has.HasComparison = true;
                                    has.Op = op;
                                    has.Count = Expect(TokenKind.Integer, "parse.has_count_required").IntegerValue;
                                }
                                core.Has = has;
                            }
                            else if (kind == "not") core.Exclude = ParseSelector();
                            else if (kind == "at")
                            {
                                if (Current.Kind != TokenKind.Integer) throw Fail(Current, "parse.cell_xy_required");
                                int x = (int)Advance().IntegerValue;
                                int y = (int)Expect(TokenKind.Integer, "parse.cell_xy_required").IntegerValue;
                                core.At = new CellSpec(CellKind.At, x, y, 0, false);
                            }
                            else core.Cell = ParseCell();
                            Expect(TokenKind.RParen, "parse.selector_required");
                            break;
                        default: throw Fail(pseudo, "parse.unknown_pseudo", pseudo.Text);
                    }
                }
                else break;
            }
            if (begin == _position) throw Fail(Current, "parse.selector_required");
            if (mods.Count > 0) core.With(mods.ToArray());
            return core;
        }

        private bool CanStartSelectorItem()
        {
            Token token = Current;
            if (token.Kind == TokenKind.String || token.Kind == TokenKind.Backtick ||
                token.Kind == TokenKind.Star || token.Kind == TokenKind.Hash ||
                token.Kind == TokenKind.At || token.Kind == TokenKind.Dot ||
                token.Kind == TokenKind.Greater || token.Kind == TokenKind.Colon || token.Kind == TokenKind.LBracket) return true;
            if (token.Kind != TokenKind.Identifier) return false;
            if (IsReservedWord(token.Text)) return false;
            if (IsClauseWord(token.Text)) return false;
            return true;
        }

        private bool CanStartSelectorCore()
        {
            Token token = Current;
            if (token.Kind == TokenKind.String || token.Kind == TokenKind.Backtick || token.Kind == TokenKind.Star) return true;
            if (token.Kind != TokenKind.Identifier) return false;
            return !IsReservedWord(token.Text) && !IsClauseWord(token.Text);
        }

        private NameSpec ParseNameCore()
        {
            Token token = Current;
            switch (token.Kind)
            {
                case TokenKind.String:
                    Advance();
                    return NameSpec.Quoted(token.Text);
                case TokenKind.Backtick:
                    Advance();
                    return NameSpec.Backtick(token.Text, IsAllDigits(token.Text));
                case TokenKind.Star:
                    Advance();
                    return NameSpec.AnyName();
                case TokenKind.Identifier:
                    Advance();
                    return NameSpec.Bare(token.Text);
                default:
                    throw Fail(token, "parse.name_required");
            }
        }

        private Modifier ParseModifier()
        {
            Token symbol = Current;
            if (symbol.Kind == TokenKind.Dot) throw Fail(symbol, "parse.category_removed");
            Advance();
            Token value = Current;
            if (value.Kind != TokenKind.Identifier && value.Kind != TokenKind.String)
            {
                throw Fail(value, "parse.modifier_name_required", symbol.Text);
            }
            Advance();
            return new Modifier(symbol.Kind == TokenKind.Hash ? ModifierKind.Tag : ModifierKind.Type, value.Text);
        }

        // ----------------------------------------------------------- conditions

        private Cond ParseCond()
        {
            return ParseOr();
        }

        private Cond ParseOr()
        {
            Cond left = ParseAnd();
            while (IsKeyword("or"))
            {
                Token op = Advance();
                Cond right = ParseAnd();
                left = new CondOr { Left = left, Right = right, Line = op.Line, Column = op.Column };
            }
            return left;
        }

        private Cond ParseAnd()
        {
            Cond left = ParseNot();
            while (IsKeyword("and") || Current.Kind == TokenKind.Comma)
            {
                Token op = Advance();
                Cond right = ParseNot();
                left = new CondAnd { Left = left, Right = right, Line = op.Line, Column = op.Column };
            }
            return left;
        }

        private Cond ParseNot()
        {
            if (IsKeyword("not"))
            {
                Token op = Advance();
                return new CondNot { Inner = ParseNot(), Line = op.Line, Column = op.Column };
            }
            if (Current.Kind == TokenKind.LParen)
            {
                Advance();
                Cond inner = ParseOr();
                Expect(TokenKind.RParen, "parse.rparen_expected");
                return inner;
            }
            return ParsePredicate();
        }

        private Cond ParsePredicate()
        {
            if (IsKeyword("has"))
            {
                throw Fail(Current, "parse.has_not_allowed");
            }

            Token start = Current;
            AggregateCall aggregate = IsCall() ? ParseAggregate() : null;
            FieldPath path = aggregate == null ? ParsePath() : null;
            CompareOp op;
            if (TryCompareOp(Current, out op))
            {
                Token opToken = Current;
                Advance();
                var cmp = new CondCompare { Path = path, Aggregate = aggregate, Op = op, Line = start.Line, Column = start.Column };
                if (IsCall()) cmp.RightAggregate = ParseAggregate();
                else if (Current.Kind == TokenKind.Dot || (Current.Kind == TokenKind.Identifier &&
                    (Peek(1).Kind == TokenKind.Dot || Peek(1).Kind == TokenKind.Colon)))
                    cmp.RightField = new CondCompare { Line = Current.Line, Column = Current.Column, Path = ParsePath() };
                else cmp.Value = ParseValue("parse.compare_value", opToken.Describe());
                return cmp;
            }

            if (aggregate != null && !IsKeyword("like") && !IsKeyword("regexp") && !IsKeyword("in"))
                return new CondCompare { Aggregate = aggregate, ImplicitTrue = true, Op = CompareOp.Equal,
                    Value = ValueLiteral.BoolLiteral(true, start.Line, start.Column), Line = start.Line, Column = start.Column };
            if (IsKeyword("like"))
            {
                Advance();
                Token pattern = Expect(TokenKind.String, "parse.like_string");
                return new CondLike { Path = path, Aggregate = aggregate, Pattern = pattern.Text, Line = start.Line, Column = start.Column };
            }

            if (IsKeyword("regexp"))
            {
                Advance();
                Token pattern = Expect(TokenKind.String, "parse.regexp_string");
                return new CondRegexp { Path = path, Aggregate = aggregate, Pattern = pattern.Text, Line = start.Line, Column = start.Column };
            }

            if (IsKeyword("has") || IsKeyword("not") || IsKeyword("in"))
            {
                Membership mode = Membership.In;
                if (IsKeyword("in")) Advance();
                else
                {
                    bool negate = IsKeyword("not");
                    if (negate) Advance();
                    if (!IsKeyword("has")) throw Fail(Current, "parse.field_name_required", Current.Describe());
                    Advance();
                    if (!negate && (IsKeyword("any") || IsKeyword("all") || IsKeyword("none")) &&
                        Peek(1).Kind == TokenKind.LParen)
                    {
                        mode = IsKeyword("any") ? Membership.Any : IsKeyword("all") ? Membership.All : Membership.None;
                        Advance();
                    }
                    else
                    {
                        return new CondIn { Path = path, Mode = negate ? Membership.None : Membership.Any,
                            Values = new[] { ParseValue("parse.in_value") }, Line = path.Line, Column = path.Column };
                    }
                }
                Expect(TokenKind.LParen, "parse.in_list");
                var values = new List<ValueLiteral>();
                if (Current.Kind != TokenKind.RParen)
                {
                    while (true)
                    {
                        values.Add(ParseValue("parse.in_value"));
                        if (Current.Kind != TokenKind.Comma) break;
                        Advance();
                    }
                }
                if (values.Count == 0) throw Fail(Current, "parse.in_values_required");
                Expect(TokenKind.RParen, "parse.in_close");
                return new CondIn { Path = path, Aggregate = aggregate, Mode = mode, Values = values.ToArray(), Line = start.Line, Column = start.Column };
            }

            return new CondCompare
            {
                Path = path,
                Op = CompareOp.Equal,
                Value = ValueLiteral.BoolLiteral(true, path.Line, path.Column),
                ImplicitTrue = true,
                Line = path.Line,
                Column = path.Column
            };
        }

        private FieldPath ParsePath()
        {
            if (Current.Kind == TokenKind.Dot) Advance();
            Token first = Current;
            if (first.Kind != TokenKind.Identifier)
            {
                throw Fail(first, "parse.field_name_required", first.Describe());
            }

            if (first.IsKeyword("event") && Peek(1).Kind == TokenKind.Dot)
            {
                Advance();
                Advance();
                Token field = Current;
                if (field.Kind != TokenKind.Identifier) throw Fail(field, "parse.event_field_required");
                Advance();
                return new FieldPath { Name = field.Text, IsEventField = true, Line = field.Line, Column = field.Column };
            }

            if (IsReservedWord(first.Text))
            {
                throw Fail(first, "parse.reserved_field", first.Text);
            }

            Advance();
            string scope = null;
            string name = first.Text;
            if (Current.Kind == TokenKind.Colon)
            {
                Advance();
                Token scoped = Current;
                if (scoped.Kind != TokenKind.Identifier) throw Fail(scoped, "parse.path_scope_required");
                scope = name;
                name = scoped.Text;
                Advance();
            }
            var path = new FieldPath { Namespace = scope, Name = name, Line = first.Line, Column = first.Column };
            while (Current.Kind == TokenKind.Dot)
            {
                Advance();
                if (Current.Kind != TokenKind.Identifier && Current.Kind != TokenKind.String)
                    throw Fail(Current, "parse.field_name_required", Current.Describe());
                path.Segments.Add(Current.Text);
                Advance();
            }
            return path;
        }

        private ValueLiteral ParseValue(string code, params object[] args)
        {
            Token token = Current;
            switch (token.Kind)
            {
                case TokenKind.Minus:
                    Advance();
                    Token n = Current;
                    if (n.Kind != TokenKind.Integer && n.Kind != TokenKind.Decimal) throw Fail(n, code, args);
                    Advance();
                    return n.Kind == TokenKind.Integer
                        ? ValueLiteral.Int(-n.IntegerValue, "-" + n.Text, token.Line, token.Column)
                        : ValueLiteral.Decimal(-n.NumericValue, "-" + n.Text, token.Line, token.Column);
                case TokenKind.Integer:
                    Advance();
                    return ValueLiteral.Int(token.IntegerValue, token.Text, token.Line, token.Column);
                case TokenKind.Decimal:
                    Advance();
                    return ValueLiteral.Decimal(token.NumericValue, token.Text, token.Line, token.Column);
                case TokenKind.Volume:
                    Advance();
                    return ValueLiteral.Volume(token.NumericValue, token.Unit, token.Text, token.Line, token.Column);
                case TokenKind.Percent:
                    Advance();
                    return ValueLiteral.Percent(token.NumericValue, token.Text, token.Line, token.Column);
                case TokenKind.String:
                    Advance();
                    return ValueLiteral.String(token.Text, token.Line, token.Column);
                case TokenKind.Identifier:
                    Advance();
                    if (token.IsKeyword("true")) return ValueLiteral.BoolLiteral(true, token.Line, token.Column);
                    if (token.IsKeyword("false")) return ValueLiteral.BoolLiteral(false, token.Line, token.Column);
                    return ValueLiteral.IdentifierValue(token.Text, token.Line, token.Column);
                default:
                    throw Fail(token, code, args);
            }
        }

        // -------------------------------------------------------------- tokens

        private Token Current
        {
            get { return AtEnd ? _tokens[_tokens.Count - 1] : _tokens[_position]; }
        }

        private bool AtEnd
        {
            get { return _position >= _tokens.Count || _tokens[_position].Kind == TokenKind.EndOfFile; }
        }

        private Token Peek(int offset)
        {
            int index = _position + offset;
            if (index >= _tokens.Count) return _tokens[_tokens.Count - 1];
            return _tokens[index];
        }

        private Token Advance()
        {
            Token token = Current;
            if (!AtEnd) _position++;
            return token;
        }

        private bool IsKeyword(string keyword)
        {
            return Current.Kind == TokenKind.Identifier && Current.IsKeyword(keyword);
        }

        private bool IsMemoryWord(Token token)
        {
            return token.IsKeyword("memory") || token.IsName("暂存");
        }

        private Token Expect(TokenKind kind, string code, params object[] args)
        {
            Token token = Current;
            if (token.Kind != kind) throw Fail(token, code, args);
            Advance();
            return token;
        }

        private void ExpectKeyword(string keyword, string code, params object[] args)
        {
            if (!IsKeyword(keyword)) throw Fail(Current, code, args);
            Advance();
        }

        private static bool TryCompareOp(Token token, out CompareOp op)
        {
            op = CompareOp.Equal;
            switch (token.Kind)
            {
                case TokenKind.Equal: op = CompareOp.Equal; return true;
                case TokenKind.NotEqual: op = CompareOp.NotEqual; return true;
                case TokenKind.Less: op = CompareOp.Less; return true;
                case TokenKind.LessEqual: op = CompareOp.LessEqual; return true;
                case TokenKind.Greater: op = CompareOp.Greater; return true;
                case TokenKind.GreaterEqual: op = CompareOp.GreaterEqual; return true;
                default: return false;
            }
        }

        private static bool IsAllDigits(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsDigit(text[i])) return false;
            }
            return true;
        }

        // ----------------------------------------------------------- reserved

        private static readonly string[] TimingWords =
        {
            "on", "before", "after"
        };

        private static readonly string[] DeprecatedTimingWords =
        {
            "very_before", "very_after", "init"
        };

        private static readonly string[] StatementWords =
        {
            "if", "take", "put", "forget", "pour", "within", "activate", "toggle", "unload", "pin", "use"
        };

        private static readonly string[] ClauseWords =
        {
            "from", "to", "where", "with", "has", "cell", "overflow", "into",
            "by", "per", "max", "min", "do", "then", "elseif", "else", "end", "when", "and", "or", "not",
            "on", "off", "auto", "keep", "rot", "flip", "skip", "stop",
            "memory"
        };

        private static readonly HashSet<string> Reserved = BuildReserved();

        private static HashSet<string> BuildReserved()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < TimingWords.Length; i++) set.Add(TimingWords[i]);
            for (int i = 0; i < StatementWords.Length; i++) set.Add(StatementWords[i]);
            for (int i = 0; i < ClauseWords.Length; i++) set.Add(ClauseWords[i]);
            return set;
        }

        private static bool IsTriggerWord(Token token)
        {
            if (token.Kind != TokenKind.Identifier) return false;
            for (int i = 0; i < TimingWords.Length; i++)
            {
                if (token.IsKeyword(TimingWords[i])) return true;
            }
            return IsDeprecatedTimingWord(token);
        }

        private static bool IsDeprecatedTimingWord(Token token)
        {
            if (token.Kind != TokenKind.Identifier) return false;
            for (int i = 0; i < DeprecatedTimingWords.Length; i++)
            {
                if (token.IsKeyword(DeprecatedTimingWords[i])) return true;
            }
            return false;
        }

        private static bool TryTimingWord(Token token, out Storehand.Core.Lang.TimingWord timing)
        {
            timing = Storehand.Core.Lang.TimingWord.On;
            if (token.Kind != TokenKind.Identifier) return false;
            if (token.IsKeyword("before")) { timing = Storehand.Core.Lang.TimingWord.Before; return true; }
            if (token.IsKeyword("on")) { timing = Storehand.Core.Lang.TimingWord.On; return true; }
            if (token.IsKeyword("after")) { timing = Storehand.Core.Lang.TimingWord.After; return true; }
            return false;
        }

        private static bool IsStatementStart(Token token)
        {
            if (token.Kind != TokenKind.Identifier) return false;
            for (int i = 0; i < StatementWords.Length; i++)
            {
                if (token.IsKeyword(StatementWords[i])) return true;
            }
            return false;
        }

        private static bool IsClauseWord(string text)
        {
            for (int i = 0; i < ClauseWords.Length; i++)
            {
                if (string.Equals(ClauseWords[i], text, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool IsReservedWord(string text)
        {
            return text != null && Reserved.Contains(text);
        }

        // ---------------------------------------------------------- recovery

        private void Recover()
        {
            _doDepth = 0;
            while (!AtEnd)
            {
                if (IsTriggerWord(Current) && _doDepth <= 0) return;
                if (Current.IsKeyword("do")) _doDepth++;
                else if (Current.IsKeyword("end") && _doDepth > 0) _doDepth--;
                Advance();
            }
        }

        // -------------------------------------------------------- diagnostics

        private void AddErrorCode(Token token, string code, params object[] args)
        {
            _diagnostics.Add(Diagnostic.Error(_path, token.Line, token.Column, code, args));
        }

        private void AddErrorAtCode(int line, int column, string code, params object[] args)
        {
            _diagnostics.Add(Diagnostic.Error(_path, line, column, code, args));
        }

        private ParseError Fail(Token token, string code, params object[] args)
        {
            return new ParseError(token, code, args);
        }

        private sealed class ParseError : Exception
        {
            public readonly Token Token;
            public readonly string Code;
            public readonly object[] Args;

            public ParseError(Token token, string code, object[] args)
            {
                Token = token;
                Code = code;
                Args = args ?? new object[0];
            }
        }
    }
}
