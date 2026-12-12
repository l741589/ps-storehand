using System;
using System.Collections.Generic;
using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    /// <summary>Internal control-flow exception: a diagnostic has already been recorded.</summary>
    internal sealed class ParseError : Exception
    {
    }

    /// <summary>
    /// Recursive descent parser for the Storehand script language (spec v0.30, section 4.4).
    ///
    /// Design notes:
    ///  - Newlines, indentation and semicolons carry no meaning: every statement is delimited
    ///    by its leading keyword, every clause by its clause keyword, every block by do/end.
    ///  - One broken block never prevents other blocks from being produced (spec 9.3): any
    ///    error inside a block abandons that block only, then recovery scans forward to the
    ///    next trigger word at do/end depth zero.
    ///  - `when` is only accepted on the trigger line, `where` / `with` only on statements.
    /// </summary>
    public sealed class Parser
    {
        private static readonly string[] TriggerWords =
        {
            "very_before", "before", "on", "after", "very_after", "init"
        };

        /// <summary>Reserved words (spec 5.3). They may not appear as bare names.</summary>
        private static readonly string[] ReservedWords =
        {
            "on", "before", "after", "very_before", "very_after", "init",
            "do", "end", "when",
            "take", "put", "forget", "pour",
            "from", "to", "where", "with", "per", "slot", "auto", "keep",
            "index", "at", "overflow", "skip", "stop",
            "order", "by", "asc", "desc",
            "and", "or", "not", "has",
            "true", "false",
            "like", "regexp", "in", "event"
        };

        private static readonly string[] StatementWords = { "take", "put", "forget", "pour" };
        private static readonly string[] ClauseWords =
        {
            "where", "order", "by", "from", "to", "with", "per", "slot", "overflow", "asc", "desc"
        };

        private static readonly string[] SortKeyNames =
        {
            "value", "base_value", "size", "id", "uid", "name"
        };

        private readonly string _path;
        private readonly string _source;
        private readonly List<Token> _tokens;
        private readonly List<Diagnostic> _diagnostics = new List<Diagnostic>();
        private readonly List<LangDirective> _directives;

        private int _position;
        private int _doDepth;
        private bool _inWithCondition;

        private Parser(string source, string path)
        {
            _source = source ?? string.Empty;
            _path = string.IsNullOrEmpty(path) ? "<script>" : path;

            LexResult lex = Lexer.Tokenize(_source, _path);
            _tokens = lex.Tokens;
            _directives = lex.Directives;
            _diagnostics.AddRange(lex.Diagnostics);
        }

        public static ScriptFile Parse(string source, string path = null)
        {
            return new Parser(source, path).ParseFile();
        }

        // ================================================================ file level

        private ScriptFile ParseFile()
        {
            var file = new ScriptFile { Path = _path, Source = _source };
            ApplyLangDirectives(file);

            while (!AtEnd)
            {
                Token token = Current;
                if (!IsTriggerWord(token))
                {
                    if (token.IsKeyword("end"))
                    {
                        Error(token, "多余的 'end'：没有匹配的 'do'");
                    }
                    else
                    {
                        Error(token, "这里应该开始一个新块：触发词只能是 on / before / after / " +
                                     "very_before / very_after / init；实际是 " + token.Describe());
                    }
                    SkipToNextTrigger();
                    continue;
                }

                try
                {
                    file.Blocks.Add(ParseBlock());
                }
                catch (ParseError)
                {
                    Recover();
                }
            }

            file.Diagnostics.AddRange(_diagnostics);
            return file;
        }

        private void ApplyLangDirectives(ScriptFile file)
        {
            int firstBlockOffset = -1;
            for (int i = 0; i < _tokens.Count; i++)
            {
                if (IsTriggerWord(_tokens[i]))
                {
                    firstBlockOffset = _tokens[i].Start;
                    break;
                }
            }

            bool declared = false;
            int declaredLine = 0;
            for (int i = 0; i < _directives.Count; i++)
            {
                LangDirective directive = _directives[i];
                if (firstBlockOffset >= 0 && directive.Offset > firstBlockOffset)
                {
                    _diagnostics.Add(Diagnostic.Error(_path, directive.Line, directive.Column,
                        "'lang' 声明必须写在第一个块之前"));
                    continue;
                }

                if (declared)
                {
                    _diagnostics.Add(Diagnostic.Error(_path, directive.Line, directive.Column,
                        "重复的 'lang' 声明（第 " + declaredLine + " 行已经声明过）"));
                    continue;
                }

                declared = true;
                declaredLine = directive.Line;

                if (!directive.IsValid) continue; // the lexer already reported the bad locale
                file.LanguageDeclared = true;
                for (int l = 0; l < directive.Languages.Length; l++)
                {
                    file.Languages.Add(directive.Languages[l]);
                }
            }
        }

        private void SkipToNextTrigger()
        {
            while (!AtEnd && !IsTriggerWord(Current)) Advance();
        }

        /// <summary>
        /// After a failed block: skip to the next trigger word, keeping do/end depth so that
        /// inner `do`/`end` pairs are not mistaken for a block start.
        /// </summary>
        private void Recover()
        {
            while (!AtEnd)
            {
                if (IsTriggerWord(Current) && _doDepth <= 0) return;
                if (Current.IsKeyword("do")) _doDepth++;
                else if (Current.IsKeyword("end") && _doDepth > 0) _doDepth--;
                Advance();
            }
        }

        // ================================================================ blocks

        private Block ParseBlock()
        {
            Token triggerToken = Current;
            TriggerSpec trigger = ParseTrigger(triggerToken);

            if (!IsKeyword("do"))
            {
                throw Fail(Current, "触发行后面缺少 'do'（例：" + trigger.TimingText +
                                    " waking_up do … end）；实际是 " + Current.Describe());
            }
            Advance();
            _doDepth = 1;

            var statements = new List<Statement>();
            while (true)
            {
                if (AtEnd)
                {
                    _doDepth = 0;
                    throw Fail(triggerToken, "块缺少 'end'（块开始于第 " + triggerToken.Line + " 行）");
                }

                if (IsKeyword("end"))
                {
                    Advance();
                    _doDepth = 0;
                    break;
                }

                if (IsTriggerWord(Current))
                {
                    _doDepth = 0;
                    throw Fail(triggerToken, "块缺少 'end'（块开始于第 " + triggerToken.Line +
                                             " 行；下一个块从第 " + Current.Line + " 行开始）");
                }

                if (!IsStatementStart(Current))
                {
                    throw Fail(Current, "块里只能是 take / put / forget / pour 语句或 'end'；实际是 " +
                                        Current.Describe());
                }

                statements.Add(ParseStatement());
            }

            return new Block
            {
                Path = _path,
                Line = triggerToken.Line,
                Column = triggerToken.Column,
                Trigger = trigger,
                Statements = statements
            };
        }

        private TriggerSpec ParseTrigger(Token triggerToken)
        {
            TimingWord timing = ParseTimingWord(triggerToken);
            Advance();

            var spec = new TriggerSpec
            {
                Timing = timing,
                TimingText = triggerToken.Text,
                Line = triggerToken.Line,
                Column = triggerToken.Column
            };

            if (!CanStartEventName(Current))
            {
                throw Fail(Current, "'" + triggerToken.Text + "' 后面缺少事件名（例：" +
                                    triggerToken.Text + " shutter_closed）");
            }

            while (true)
            {
                Token eventToken = Current;
                Advance();
                spec.Events.Add(new EventRef
                {
                    Name = eventToken.Text,
                    Line = eventToken.Line,
                    Column = eventToken.Column
                });

                if (Current.Kind != TokenKind.Comma) break;
                Advance();
                if (!CanStartEventName(Current))
                {
                    throw Fail(Current, "',' 后面缺少事件名");
                }
            }

            if (IsKeyword("when"))
            {
                Advance();
                if (!CanStartPredicate())
                {
                    throw Fail(Current, "'when' 后面缺少条件");
                }
                spec.When = ParseCond();
            }

            return spec;
        }

        // ================================================================ statements

        private Statement ParseStatement()
        {
            Token token = Current;
            if (token.IsKeyword("take"))
            {
                Advance();
                return ParseTake(token);
            }
            if (token.IsKeyword("put"))
            {
                Advance();
                return ParsePut(token);
            }
            if (token.IsKeyword("forget"))
            {
                Advance();
                return ParseForget(token);
            }
            if (token.IsKeyword("pour"))
            {
                Advance();
                return ParsePour(token);
            }
            throw Fail(token, "这里应该是一条语句（take / put / forget / pour）或 'end'；实际是 " +
                              token.Describe());
        }

        private Statement ParseTake(Token keyword)
        {
            var statement = new TakeStatement { Line = keyword.Line, Column = keyword.Column };

            ParseCountAndPer(statement, "take");

            if (CanStartSelectorItem()) statement.What = ParseSelector();
            else ThrowIfUnexpectedReservedName(Current);

            if (IsKeyword("where"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'where' 后面缺少条件");
                statement.Where = ParseCond();
            }

            if (IsKeyword("order"))
            {
                statement.Sort = ParseOrderBy();
                statement.SortSpecified = true;
            }

            if (!IsKeyword("from"))
            {
                throw Fail(Current, "take 缺少 'from' 子句" + OrderingHint("take", Current) +
                                    "（语法：take [数量[per]] [选择器] [where …] [order by …] " +
                                    "from <地址>[, …] [with …]）");
            }
            Advance();
            statement.From = ParseAddressList();

            if (IsKeyword("with"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'with' 后面缺少条件");
                statement.With = ParseWithCondition();
            }

            FinishStatement(statement, "take");
            return statement;
        }

        private Statement ParsePut(Token keyword)
        {
            var statement = new PutStatement { Line = keyword.Line, Column = keyword.Column };

            ParseCountAndPer(statement, "put");

            if (CanStartSelectorItem()) statement.What = ParseSelector();
            else ThrowIfUnexpectedReservedName(Current);

            if (IsKeyword("where"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'where' 后面缺少条件");
                statement.Where = ParseCond();
            }

            if (!IsKeyword("to"))
            {
                throw Fail(Current, "put 缺少 'to' 子句" + OrderingHint("put", Current) +
                                    "（语法：put [数量[per]] [选择器] [where …] to <地址>[, …] " +
                                    "[with …] [slot …] [overflow skip|stop]）");
            }
            Advance();
            statement.To = ParseAddressList();

            if (IsKeyword("with"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'with' 后面缺少条件");
                statement.With = ParseWithCondition();
            }

            if (IsKeyword("slot"))
            {
                Advance();
                statement.Slot = ParseSlot();
                statement.SlotSpecified = true;
            }

            if (IsKeyword("overflow"))
            {
                Advance();
                statement.Overflow = ParseOverflow();
                statement.OverflowSpecified = true;
            }

            FinishStatement(statement, "put");
            return statement;
        }

        private Statement ParseForget(Token keyword)
        {
            var statement = new ForgetStatement { Line = keyword.Line, Column = keyword.Column };
            FinishStatement(statement, "forget");
            return statement;
        }

        private Statement ParsePour(Token keyword)
        {
            var statement = new PourStatement { Line = keyword.Line, Column = keyword.Column };

            if (!IsKeyword("from"))
            {
                throw Fail(Current, "pour 缺少 'from'（语法：pour from <地址>[, …] [with …] " +
                                    "to <地址>[, …] [with …]；倒掉液体也必须显式写 to drain）");
            }
            Advance();
            statement.From = ParseAddressList();

            if (IsKeyword("with"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'with' 后面缺少条件");
                statement.FromCond = ParseWithCondition();
            }

            if (!IsKeyword("to"))
            {
                throw Fail(Current, "pour 缺少 'to'：目标不能省略，倒掉液体也必须显式写 to drain");
            }
            Advance();
            statement.To = ParseAddressList();

            if (IsKeyword("with"))
            {
                Advance();
                if (!CanStartPredicate()) throw Fail(Current, "'with' 后面缺少条件");
                statement.ToCond = ParseWithCondition();
            }

            FinishStatement(statement, "pour");
            return statement;
        }

        private void ParseCountAndPer(Statement statement, string verb)
        {
            int? count = null;
            bool per = false;

            if (Current.Kind == TokenKind.Integer)
            {
                Token number = Current;
                if (number.IntegerValue > int.MaxValue)
                {
                    throw Fail(number, "数量太大：" + number.Text);
                }
                Advance();
                count = (int)number.IntegerValue;
                if (IsKeyword("per"))
                {
                    Advance();
                    per = true;
                }
            }
            else if (Current.Kind == TokenKind.Decimal ||
                     Current.Kind == TokenKind.Volume ||
                     Current.Kind == TokenKind.Percent)
            {
                throw Fail(Current, verb + " 的数量必须是整数，实际是 " + Current.Describe());
            }
            else if (IsKeyword("per"))
            {
                throw Fail(Current, "'per' 只能紧跟在数量后面（例：" + verb + " 5 per …）");
            }

            var take = statement as TakeStatement;
            if (take != null)
            {
                take.Count = count;
                take.Per = per;
                return;
            }
            var put = statement as PutStatement;
            if (put != null)
            {
                put.Count = count;
                put.Per = per;
            }
        }

        private SelectorSpec ParseSelector()
        {
            Token start = Current;
            var items = new List<NameSpec>();
            items.Add(ParseNameSpec(true, "选择器"));

            while (Current.Kind == TokenKind.Comma)
            {
                Advance();
                if (!CanStartSelectorItem())
                {
                    ThrowIfUnexpectedReservedName(Current);
                    throw Fail(Current, "',' 后面缺少选择器");
                }
                items.Add(ParseNameSpec(true, "选择器"));
            }

            return new SelectorSpec
            {
                Items = items.ToArray(),
                Line = start.Line,
                Column = start.Column
            };
        }

        private AddressSpec[] ParseAddressList()
        {
            var list = new List<AddressSpec>();
            if (!CanStartAddress())
            {
                ThrowIfUnexpectedReservedName(Current);
                throw Fail(Current, "这里缺少地址（例：from front / from #BACKPACK_TAG）");
            }
            list.Add(ParseAddress());

            while (Current.Kind == TokenKind.Comma)
            {
                Advance();
                if (!CanStartAddress())
                {
                    ThrowIfUnexpectedReservedName(Current);
                    throw Fail(Current, "',' 后面缺少地址");
                }
                list.Add(ParseAddress());
            }

            return list.ToArray();
        }

        private AddressSpec ParseAddress()
        {
            NameSpec name = ParseNameSpec(true, "地址");
            string pane = null;
            if (CanBePane(Current))
            {
                pane = Current.Text;
                Advance();
            }
            AddressSpec address = AddressSpec.Of(name);
            address.Pane = pane;
            return address;
        }

        // ---------------------------------------------------------------- clauses

        private SortSpec ParseOrderBy()
        {
            Advance(); // 'order'
            if (!IsKeyword("by"))
            {
                throw Fail(Current, "'order' 后面必须跟 'by'（例：order by value desc）");
            }
            Advance();

            Token keyToken = Current;
            SortKey key;
            if (keyToken.Kind != TokenKind.Identifier ||
                !TrySortKey(keyToken.Text, out key))
            {
                throw Fail(keyToken, "未知的排序键 " + keyToken.Describe() +
                                     "；" + Candidates.List("可用排序键", SortKeyNames));
            }
            Advance();

            bool descending = false;
            if (IsKeyword("asc"))
            {
                Advance();
            }
            else if (IsKeyword("desc"))
            {
                descending = true;
                Advance();
            }

            return new SortSpec(key, descending);
        }

        private SlotSpec ParseSlot()
        {
            if (IsKeyword("auto"))
            {
                Advance();
                return SlotSpec.Default;
            }
            if (IsKeyword("keep"))
            {
                Advance();
                return SlotSpec.Keep;
            }
            if (IsKeyword("index"))
            {
                Advance();
                Token index = ExpectInteger("'slot index' 后面缺少格子序号");
                return SlotSpec.AtIndex((int)index.IntegerValue);
            }
            if (IsKeyword("at"))
            {
                Advance();
                Token x = ExpectInteger("'slot at' 后面缺少 x 坐标");
                Token y = ExpectInteger("'slot at' 后面缺少 y 坐标");
                return SlotSpec.AtCell((int)x.IntegerValue, (int)y.IntegerValue);
            }
            throw Fail(Current, "'slot' 后面只能是 auto / keep / index <序号> / at <x> <y>；实际是 " +
                                Current.Describe());
        }

        private Overflow ParseOverflow()
        {
            if (IsKeyword("skip"))
            {
                Advance();
                return Overflow.Skip;
            }
            if (IsKeyword("stop"))
            {
                Advance();
                return Overflow.Stop;
            }
            throw Fail(Current, "'overflow' 后面只能是 skip 或 stop；实际是 " + Current.Describe());
        }

        private void FinishStatement(Statement statement, string verb)
        {
            if (AtEnd) return;
            if (IsKeyword("end")) return;
            if (IsTriggerWord(Current)) return;
            if (IsStatementStart(Current)) return;

            Token token = Current;
            if (token.IsKeyword("when"))
            {
                throw Fail(token, "'when' 只能写在触发行；语句里请用 'where'（物品条件）或 " +
                                  "'with'（容器条件）");
            }
            if (token.IsKeyword("do"))
            {
                throw Fail(token, "'do' 不能出现在语句里；块只由 take / put / forget / pour 组成，" +
                                  "用 'end' 结束");
            }

            throw Fail(token, "语句 '" + verb + "' 里出现意外的 " + token.Describe() +
                              OrderingHint(verb, token));
        }

        private static string OrderingHint(string verb, Token token)
        {
            if (token.Kind != TokenKind.Identifier) return string.Empty;
            bool isClause = false;
            for (int i = 0; i < ClauseWords.Length; i++)
            {
                if (string.Equals(ClauseWords[i], token.Text, StringComparison.OrdinalIgnoreCase))
                {
                    isClause = true;
                    break;
                }
            }
            if (!isClause) return string.Empty;

            string order;
            if (verb == "take")
                order = "数量 → 选择器 → where → order by → from → with";
            else if (verb == "put")
                order = "数量 → 选择器 → where → to → with → slot → overflow";
            else if (verb == "pour")
                order = "from → with → to → with";
            else
                order = "（forget 不接受子句）";

            return "；'" + token.Text + "' 是子句关键字。" + verb + " 的子句顺序固定为：" + order +
                   "（不能乱序或重复）";
        }

        // ================================================================ conditions

        private Cond ParseCond()
        {
            return ParseOr();
        }

        private Cond ParseWithCondition()
        {
            bool previous = _inWithCondition;
            _inWithCondition = true;
            try
            {
                return ParseOr();
            }
            finally
            {
                _inWithCondition = previous;
            }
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
            while (IsKeyword("and"))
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
                Cond inner = ParseNot();
                return new CondNot { Inner = inner, Line = op.Line, Column = op.Column };
            }

            if (Current.Kind == TokenKind.LParen)
            {
                Advance();
                Cond inner = ParseOr();
                Expect(TokenKind.RParen, "'(' 缺少匹配的 ')'");
                return inner;
            }

            return ParsePredicate();
        }

        private Cond ParsePredicate()
        {
            if (IsKeyword("has"))
            {
                return ParseHas(null, Current);
            }

            Cond has = TryParseHasWithSubject();
            if (has != null) return has;

            FieldPath path = ParsePath();

            CompareOp op;
            if (TryCompareOp(Current, out op))
            {
                Token opToken = Current;
                Advance();
                ValueLiteral value = ParseValue("比较符 " + opToken.Describe() + " 后面缺少值");
                return new CondCompare
                {
                    Path = path,
                    Op = op,
                    Value = value,
                    Line = path.Line,
                    Column = path.Column
                };
            }

            if (IsKeyword("like"))
            {
                Advance();
                Token pattern = Current;
                if (pattern.Kind != TokenKind.String)
                {
                    throw Fail(pattern, "'like' 后面需要一个字符串（例：name like \"%背包\"）");
                }
                Advance();
                return new CondLike
                {
                    Path = path,
                    Pattern = pattern.Text,
                    Line = path.Line,
                    Column = path.Column
                };
            }

            if (IsKeyword("regexp"))
            {
                Advance();
                Token pattern = Current;
                if (pattern.Kind != TokenKind.String)
                {
                    throw Fail(pattern, "'regexp' 后面需要一个字符串（例：id regexp \"^kids_.*$\"）");
                }
                Advance();
                return new CondRegexp
                {
                    Path = path,
                    Pattern = pattern.Text,
                    Line = path.Line,
                    Column = path.Column
                };
            }

            if (IsKeyword("in"))
            {
                Advance();
                if (Current.Kind != TokenKind.LParen)
                {
                    throw Fail(Current, "'in' 后面必须是括号列表（例：type in (FOOD, MEDICAL)）");
                }
                Advance();

                var values = new List<ValueLiteral>();
                if (Current.Kind != TokenKind.RParen)
                {
                    while (true)
                    {
                        values.Add(ParseValue("'in (...)' 里缺少值"));
                        if (Current.Kind != TokenKind.Comma) break;
                        Advance();
                    }
                }
                if (values.Count == 0)
                {
                    throw Fail(Current, "'in (...)' 里至少需要一个值");
                }
                Expect(TokenKind.RParen, "'in (...)' 缺少 ')'");
                return new CondIn
                {
                    Path = path,
                    Values = values.ToArray(),
                    Line = path.Line,
                    Column = path.Column
                };
            }

            // A bare path is shorthand for `path = true` (spec 8.2).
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

        private Cond TryParseHasWithSubject()
        {
            if (!CanStartAddress()) return null;

            int savedPosition = _position;
            int savedDiagnostics = _diagnostics.Count;
            AddressSpec subject = null;
            bool resolved = false;

            try
            {
                subject = ParseAddress();
                resolved = IsKeyword("has");
            }
            catch (ParseError)
            {
                resolved = false;
            }

            if (resolved)
            {
                return ParseHas(subject, Current);
            }

            _position = savedPosition;
            while (_diagnostics.Count > savedDiagnostics)
            {
                _diagnostics.RemoveAt(_diagnostics.Count - 1);
            }
            return null;
        }

        private Cond ParseHas(AddressSpec subject, Token hasToken)
        {
            Advance(); // 'has'

            bool hasComparison = false;
            CompareOp op = CompareOp.Equal;
            long count = 0;

            CompareOp parsedOp;
            if (TryCompareOp(Current, out parsedOp))
            {
                op = parsedOp;
                Advance();
                Token number = Current;
                if (number.Kind != TokenKind.Integer)
                {
                    throw Fail(number, "'has' 的比较符后面需要一个整数（例：front has >= 3 违禁品）");
                }
                count = number.IntegerValue;
                hasComparison = true;
                Advance();
            }

            SelectorSpec what = null;
            if (CanStartSelectorItem()) what = ParseSelector();

            if (subject == null && !_inWithCondition)
            {
                throw Fail(hasToken, "'has' 在 when / where 里必须带容器地址主体（例：" +
                                     "front has 违禁品）；只有在 with 里才能省略主体");
            }
            if (subject == null && what == null)
            {
                throw Fail(hasToken, "'has' 后面需要选择器（例：with free >= 4 and has 违禁品）");
            }

            return new CondHas
            {
                Subject = subject,
                HasComparison = hasComparison,
                Op = op,
                Count = count,
                What = what,
                Line = hasToken.Line,
                Column = hasToken.Column
            };
        }

        private FieldPath ParsePath()
        {
            Token first = Current;
            if (first.Kind != TokenKind.Identifier)
            {
                throw Fail(first, "这里需要一个字段名，实际是 " + first.Describe());
            }

            if (first.IsKeyword("event") && Peek(1).Kind == TokenKind.Dot)
            {
                Advance();
                Advance();
                Token field = Current;
                if (field.Kind != TokenKind.Identifier)
                {
                    throw Fail(field, "'event.' 后面缺少字段名");
                }
                Advance();
                return new FieldPath
                {
                    Name = field.Text,
                    IsEventField = true,
                    Line = field.Line,
                    Column = field.Column
                };
            }

            if (IsReservedWord(first.Text))
            {
                throw Fail(first, ReservedWordMessage(first.Text));
            }

            Advance();
            string scope = null;
            string name = first.Text;
            if (Current.Kind == TokenKind.Colon)
            {
                Advance();
                Token scopedName = Current;
                if (scopedName.Kind != TokenKind.Identifier)
                {
                    throw Fail(scopedName, "':' 后面缺少字段名");
                }
                scope = name;
                name = scopedName.Text;
                Advance();
            }

            return new FieldPath
            {
                Scope = scope,
                Name = name,
                Line = first.Line,
                Column = first.Column
            };
        }

        private ValueLiteral ParseValue(string missingMessage)
        {
            Token token = Current;
            switch (token.Kind)
            {
                case TokenKind.Integer:
                    Advance();
                    return ValueLiteral.Int(token.IntegerValue, token.Text, token.Line, token.Column);
                case TokenKind.Decimal:
                    Advance();
                    return ValueLiteral.Decimal(token.NumericValue, token.Text, token.Line, token.Column);
                case TokenKind.Volume:
                    Advance();
                    return ValueLiteral.Volume(token.NumericValue, token.Unit, token.Text,
                        token.Line, token.Column);
                case TokenKind.Percent:
                    Advance();
                    return ValueLiteral.Percent(token.NumericValue, token.Text, token.Line, token.Column);
                case TokenKind.String:
                    Advance();
                    return ValueLiteral.String(token.Text, token.Line, token.Column);
                case TokenKind.Identifier:
                    if (token.IsKeyword("true"))
                    {
                        Advance();
                        return ValueLiteral.BoolLiteral(true, token.Line, token.Column);
                    }
                    if (token.IsKeyword("false"))
                    {
                        Advance();
                        return ValueLiteral.BoolLiteral(false, token.Line, token.Column);
                    }
                    if (IsReservedWord(token.Text))
                    {
                        throw Fail(token, "保留字 '" + token.Text + "' 不能作为值；需要时加引号");
                    }
                    Advance();
                    return ValueLiteral.IdentifierValue(token.Text, token.Line, token.Column);
                default:
                    throw Fail(token, missingMessage);
            }
        }

        // ================================================================ names

        private NameSpec ParseNameSpec(bool allowOmittedCore, string context)
        {
            Token core = Current;
            NameSpec spec;
            bool hasCore = true;
            int previousEnd;

            switch (core.Kind)
            {
                case TokenKind.Identifier:
                    if (IsReservedWord(core.Text))
                    {
                        throw Fail(core, ReservedWordMessage(core.Text));
                    }
                    Advance();
                    spec = NameSpec.Bare(core.Text);
                    previousEnd = core.End;
                    break;
                case TokenKind.String:
                    Advance();
                    spec = NameSpec.Quoted(core.Text);
                    previousEnd = core.End;
                    break;
                case TokenKind.Backtick:
                    Advance();
                    spec = NameSpec.Backtick(core.Text, IsAllDigits(core.Text));
                    previousEnd = core.End;
                    break;
                case TokenKind.Star:
                    Advance();
                    spec = NameSpec.AnyName();
                    previousEnd = core.End;
                    break;
                case TokenKind.Hash:
                case TokenKind.At:
                case TokenKind.Dot:
                    if (!allowOmittedCore)
                    {
                        throw Fail(core, "这里缺少" + context + "的核心词（裸词 / \"显示名\" / `内部名` / *）");
                    }
                    spec = NameSpec.AnyName();
                    hasCore = false;
                    previousEnd = -1;
                    break;
                default:
                    throw Fail(core, "这里需要一个名字（裸词 / \"显示名\" / `内部名` / *），实际是 " +
                                     core.Describe());
            }

            Modifier[] modifiers = ParseModifiers(previousEnd, hasCore);
            if (modifiers.Length > 0) spec.With(modifiers);
            return spec;
        }

        private Modifier[] ParseModifiers(int previousEnd, bool hasCore)
        {
            var modifiers = new List<Modifier>();
            while (true)
            {
                Token symbol = Current;
                ModifierKind kind;
                if (symbol.Kind == TokenKind.Hash) kind = ModifierKind.Tag;
                else if (symbol.Kind == TokenKind.At) kind = ModifierKind.Type;
                else if (symbol.Kind == TokenKind.Dot) kind = ModifierKind.Category;
                else break;

                if (previousEnd >= 0 && symbol.Start != previousEnd)
                {
                    throw Fail(symbol, "修饰词 " + SymbolOf(kind) + " 必须紧贴核心词（中间不能有空格）：" +
                                       "写 fridge#TAG，不写 fridge #TAG");
                }
                Advance();

                Token value = Current;
                if (kind == ModifierKind.Category)
                {
                    if (value.Kind != TokenKind.Identifier && value.Kind != TokenKind.String)
                    {
                        throw Fail(value, "'.' 后面缺少分类名（例：.食物）");
                    }
                }
                else if (value.Kind != TokenKind.Identifier)
                {
                    throw Fail(value, "修饰词 " + SymbolOf(kind) + " 后面缺少名字");
                }

                modifiers.Add(new Modifier(kind, value.Text));
                Advance();
                previousEnd = value.End;
            }
            return modifiers.ToArray();
        }

        private static string SymbolOf(ModifierKind kind)
        {
            if (kind == ModifierKind.Tag) return "#";
            if (kind == ModifierKind.Type) return "@";
            return ".";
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

        // ================================================================ classification helpers

        private bool CanStartSelectorItem()
        {
            switch (Current.Kind)
            {
                case TokenKind.Identifier:
                    return !IsReservedWord(Current.Text);
                case TokenKind.String:
                case TokenKind.Backtick:
                case TokenKind.Star:
                case TokenKind.Hash:
                case TokenKind.At:
                case TokenKind.Dot:
                    return true;
                default:
                    return false;
            }
        }

        private bool CanStartAddress()
        {
            switch (Current.Kind)
            {
                case TokenKind.Identifier:
                    return !IsReservedWord(Current.Text);
                case TokenKind.String:
                case TokenKind.Backtick:
                case TokenKind.Star:
                case TokenKind.Hash:
                case TokenKind.At:
                case TokenKind.Dot:
                    return true;
                default:
                    return false;
            }
        }

        private bool CanStartPredicate()
        {
            if (Current.Kind == TokenKind.LParen) return true;
            if (IsKeyword("not") || IsKeyword("has")) return true;
            if (Current.Kind != TokenKind.Identifier) return false;
            if (Current.IsKeyword("event")) return true;
            return !IsReservedWord(Current.Text);
        }

        private bool CanStartEventName(Token token)
        {
            return token.Kind == TokenKind.Identifier && !IsReservedWord(token.Text);
        }

        private bool CanBePane(Token token)
        {
            if (token.Kind == TokenKind.Integer) return true;
            if (token.Kind != TokenKind.Identifier) return false;
            return !IsReservedWord(token.Text);
        }

        private static bool IsStatementStart(Token token)
        {
            for (int i = 0; i < StatementWords.Length; i++)
            {
                if (token.IsKeyword(StatementWords[i])) return true;
            }
            return false;
        }

        private static bool IsClauseKeyword(string text)
        {
            for (int i = 0; i < ClauseWords.Length; i++)
            {
                if (string.Equals(ClauseWords[i], text, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// A reserved word that is not a structural keyword can only have been written as a name
        /// (e.g. `take at from front`). Give the reserved-word diagnostic instead of a generic
        /// "missing clause" one (spec 5.3).
        /// </summary>
        private void ThrowIfUnexpectedReservedName(Token token)
        {
            if (token.Kind != TokenKind.Identifier) return;
            if (!IsReservedWord(token.Text)) return;
            if (IsClauseKeyword(token.Text)) return;
            if (IsStatementStart(token)) return;
            if (token.IsKeyword("when") || token.IsKeyword("do") || token.IsKeyword("end")) return;
            throw Fail(token, ReservedWordMessage(token.Text));
        }

        private static bool IsReservedWord(string text)
        {
            for (int i = 0; i < ReservedWords.Length; i++)
            {
                if (string.Equals(ReservedWords[i], text, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string ReservedWordMessage(string text)
        {
            return "保留字 '" + text + "' 不能作为名字裸写；需要时用 `" + text + "` 或 \"" + text + "\"";
        }

        private static bool IsTriggerWord(Token token)
        {
            if (token.Kind != TokenKind.Identifier) return false;
            for (int i = 0; i < TriggerWords.Length; i++)
            {
                if (string.Equals(TriggerWords[i], token.Text, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static TimingWord ParseTimingWord(Token token)
        {
            if (token.IsKeyword("very_before")) return TimingWord.VeryBefore;
            if (token.IsKeyword("before")) return TimingWord.Before;
            if (token.IsKeyword("on")) return TimingWord.On;
            if (token.IsKeyword("after")) return TimingWord.After;
            if (token.IsKeyword("very_after")) return TimingWord.VeryAfter;
            return TimingWord.Init;
        }

        private static bool TrySortKey(string text, out SortKey key)
        {
            if (string.Equals(text, "value", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.Value;
                return true;
            }
            if (string.Equals(text, "base_value", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.BaseValue;
                return true;
            }
            if (string.Equals(text, "size", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.Size;
                return true;
            }
            if (string.Equals(text, "id", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.Id;
                return true;
            }
            if (string.Equals(text, "uid", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.Uid;
                return true;
            }
            if (string.Equals(text, "name", StringComparison.OrdinalIgnoreCase))
            {
                key = SortKey.Name;
                return true;
            }
            key = SortKey.Uid;
            return false;
        }

        private static bool TryCompareOp(Token token, out CompareOp op)
        {
            switch (token.Kind)
            {
                case TokenKind.Equal:
                    op = CompareOp.Equal;
                    return true;
                case TokenKind.NotEqual:
                    op = CompareOp.NotEqual;
                    return true;
                case TokenKind.Less:
                    op = CompareOp.Less;
                    return true;
                case TokenKind.LessEqual:
                    op = CompareOp.LessEqual;
                    return true;
                case TokenKind.Greater:
                    op = CompareOp.Greater;
                    return true;
                case TokenKind.GreaterEqual:
                    op = CompareOp.GreaterEqual;
                    return true;
                default:
                    op = CompareOp.Equal;
                    return false;
            }
        }

        // ================================================================ token plumbing

        private Token Current
        {
            get { return _tokens[_position]; }
        }

        private bool AtEnd
        {
            get { return Current.Kind == TokenKind.EndOfFile; }
        }

        private Token Peek(int offset)
        {
            int index = _position + offset;
            if (index < 0) index = 0;
            if (index >= _tokens.Count) index = _tokens.Count - 1;
            return _tokens[index];
        }

        private Token Advance()
        {
            Token token = Current;
            if (token.Kind != TokenKind.EndOfFile) _position++;
            return token;
        }

        private bool IsKeyword(string keyword)
        {
            return Current.IsKeyword(keyword);
        }

        private Token Expect(TokenKind kind, string message)
        {
            if (Current.Kind != kind) throw Fail(Current, message);
            return Advance();
        }

        private Token ExpectInteger(string message)
        {
            if (Current.Kind != TokenKind.Integer) throw Fail(Current, message);
            return Advance();
        }

        private void Error(Token token, string message)
        {
            _diagnostics.Add(Diagnostic.Error(_path, token.Line, token.Column, message));
        }

        private ParseError Fail(Token token, string message)
        {
            Error(token, message);
            return new ParseError();
        }
    }
}
