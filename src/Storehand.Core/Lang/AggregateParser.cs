using Storehand.Core.Select;

namespace Storehand.Core.Lang
{
    public sealed partial class Parser
    {
        private IfStatement ParseIf()
        {
            var result = new IfStatement { Line = Current.Line, Column = Current.Column };
            _doDepth++;
            while (true)
            {
                bool fallback = IsKeyword("else");
                Advance();
                var branch = new IfStatement.Branch();
                result.Branches.Add(branch);
                if (!fallback)
                {
                    branch.Test = ParseCond();
                    ExpectKeyword("then", "parse.if_then");
                }
                while (!AtEnd && !IsKeyword("end") && !IsKeyword("else") && !IsKeyword("elseif"))
                {
                    var statement = TryParseStatement();
                    if (statement != null) branch.Body.Add(statement);
                }
                if (fallback || AtEnd || IsKeyword("end")) break;
            }
            ExpectKeyword("end", "parse.if_end");
            _doDepth--;
            return result;
        }

        private bool IsCall() => Current.Kind == TokenKind.Identifier && Peek(1).Kind == TokenKind.LParen;

        private bool HasOuterFrom()
        {
            int depth = 0;
            for (int i = _position; i < _tokens.Count; i++)
            {
                var t = _tokens[i];
                if (t.Kind == TokenKind.LParen || t.Kind == TokenKind.LBracket) depth++;
                else if (t.Kind == TokenKind.RParen || t.Kind == TokenKind.RBracket)
                {
                    if (depth-- == 0) return false;
                }
                else if (depth == 0 && t.IsKeyword("from")) return true;
            }
            return false;
        }

        private AggregateCall ParseAggregate()
        {
            var name = Advance();
            Advance();
            var call = new AggregateCall { Name = name.Text, Line = name.Line, Column = name.Column };
            bool scoped = HasOuterFrom();
            call.Relative = !scoped && Current.Kind == TokenKind.Greater;
            while (true)
            {
                var branch = new SequenceBranch();
                call.Branches.Add(branch);
                if (scoped || call.Relative)
                {
                    if (call.Relative && Current.Kind != TokenKind.Greater) throw Fail(Current, "parse.selector_required");
                    branch.Selector = ParsePathNode(false, true);
                    for (var n = branch.Selector; n != null; n = n.Next)
                        if (n.Cell.HasValue && (n.Cell.Value.Kind != CellKind.At || n.Cell.Value.Flip || n.Cell.Value.Rot != 0))
                            throw Fail(Current, "parse.cell_required");
                }
                else
                {
                    if (Current.Kind == TokenKind.Dot) Advance();
                    ParseSequenceField(branch);
                }
                while (Current.Kind == TokenKind.Dot || (branch.Steps.Count > 0 && Current.Kind == TokenKind.LBracket))
                {
                    if (_tokens[_position - 1].End != Current.Start) throw Fail(Current, "parse.aggregate");
                    var step = Advance();
                    if (step.Kind == TokenKind.Dot) ParseSequenceField(branch);
                    else
                    {
                        var filter = Current.Kind == TokenKind.RBracket ? null : ParseCond();
                        Expect(TokenKind.RBracket, "parse.aggregate");
                        branch.Steps.Add(new SequenceStep { Filter = filter, Line = step.Line, Column = step.Column });
                    }
                }
                if (Current.Kind != TokenKind.Comma || (!scoped && !call.Relative)) break;
                Advance();
            }
            if (scoped)
            {
                ExpectKeyword("from", "parse.aggregate");
                call.Memory = TryParseMemoryAddr() != null;
                if (call.Memory)
                {
                    foreach (var b in call.Branches) RequireFlat(new SelectorSpec { Items = new[] { b.Selector } });
                }
                else
                {
                    call.From = ParseAddrList(out var options);
                    if (options.Count.HasValue || options.Sort.Specified) throw Fail(name, "parse.aggregate");
                }
            }
            Expect(TokenKind.RParen, "parse.aggregate");
            return call;
        }

        private void ParseSequenceField(SequenceBranch branch)
        {
            var token = Current;
            if (token.Kind != TokenKind.Identifier && !(branch.Steps.Count > 0 && token.Kind == TokenKind.String))
                throw Fail(token, "parse.field_name_required");
            Advance();
            var path = new FieldPath { Name = token.Text, Line = token.Line, Column = token.Column };
            if (Current.Kind == TokenKind.Colon)
            {
                Advance();
                path.Namespace = path.Name;
                path.Name = Expect(TokenKind.Identifier, "parse.path_scope_required").Text;
            }
            branch.Steps.Add(new SequenceStep { Field = path, Line = token.Line, Column = token.Column });
        }
    }
}
