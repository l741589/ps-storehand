using System;
using System.Collections.Generic;
using System.Text;

namespace Storehand.Core.Lang
{
    /// <summary>
    /// A `-- lang: zh, en` declaration recovered from a comment (spec v0.30, section 5.5).
    /// The parser decides whether it is legal where it appears (before the first block, once).
    /// </summary>
    public sealed class LangDirective
    {
        public string Raw;
        public string[] Languages = EmptyLanguages;
        public int Line;
        public int Column;
        public int Offset;
        public bool IsValid;

        public static readonly string[] EmptyLanguages = new string[0];
    }

    public sealed class LexResult
    {
        public bool Disabled;
        public readonly List<Token> Tokens = new List<Token>();
        public readonly List<Diagnostic> Diagnostics = new List<Diagnostic>();
        public readonly List<LangDirective> Directives = new List<LangDirective>();

        public string[] Messages()
        {
            var parts = new string[Diagnostics.Count];
            for (int i = 0; i < Diagnostics.Count; i++) parts[i] = Diagnostics[i].Message;
            return parts;
        }
    }

    /// <summary>
    /// Hand written scanner for the Storehand script language (spec v0.30, section 5).
    ///
    /// Lexical notes:
    ///  - `--` starts a line comment; a `--` inside a quoted string is data.
    ///  - `#`, `@`, `.` are symbols and cut identifiers directly, so `fridge#FRIDGE_TAG`
    ///    scans as three tokens without requiring whitespace.
    ///  - `1.2L`, `120ml`, `5ul` are Volume tokens; unit matching is case insensitive.
    ///  - `10%` is a Percent token.
    ///  - Comments are not tokens; only `-- lang:` comments are kept as directives.
    /// </summary>
    public sealed class Lexer
    {
        /// <summary>Language codes accepted by the `-- lang:` declaration (spec 5.5).</summary>
        public static readonly string[] KnownLocales =
        {
            "en", "zh", "ja", "de", "ru", "es", "pl", "fr", "ptBR", "ko", "it"
        };

        public static string KnownLocalesText
        {
            get { return Candidates.Join(KnownLocales); }
        }

        private readonly string _text;
        private readonly string _path;
        private readonly LexResult _result = new LexResult();
        private int _pos;
        private int _line = 1;
        private int _column = 1;

        public Lexer(string text, string path)
        {
            _text = text ?? string.Empty;
            _path = string.IsNullOrEmpty(path) ? "<script>" : path;
        }

        public static LexResult Tokenize(string text, string path = null)
        {
            return new Lexer(text, path).Scan();
        }

        public static bool IsDisabled(string source) => new Lexer(source, null).Scan(true).Disabled;

        private List<(int Start, int End, int Value, bool Disabled)> _headerEdits;

        public static string ToggleDisabled(string source)
        {
            source = source ?? "";
            var lexer = new Lexer(source, null)
            {
                _headerEdits = new List<(int, int, int, bool)>()
            };
            bool disabled = lexer.Scan(true).Disabled;
            if (lexer._headerEdits.Count == 0)
            {
                int firstBreak = source.IndexOfAny(new[] { '\r', '\n' });
                string newline = firstBreak < 0 ? "\n" : source[firstBreak] == '\n' ? "\n" :
                    firstBreak + 1 < source.Length && source[firstBreak + 1] == '\n' ? "\r\n" : "\r";
                return source.Insert(source.StartsWith("\uFEFF", StringComparison.Ordinal) ? 1 : 0,
                    "-- disabled: true" + newline);
            }
            var result = new StringBuilder(source);
            for (int i = lexer._headerEdits.Count - 1; i >= 0; i--)
            {
                var edit = lexer._headerEdits[i];
                if (edit.Disabled) result.Remove(edit.Start, edit.End - edit.Start);
                else if (!disabled) result.Remove(edit.Value, 5).Insert(edit.Value, "true");
            }
            return result.ToString();
        }

        public LexResult Scan() => Scan(false);

        private LexResult Scan(bool headersOnly)
        {
            while (!AtEnd)
            {
                int start = _pos;
                int line = _line;
                int column = _column;
                char c = Current;

                if (c == '\uFEFF')
                {
                    AdvanceChar();
                    continue;
                }

                if (c == ' ' || c == '\t' || c == '\n' || c == '\r' || c == '\f' || c == '\v')
                {
                    AdvanceChar();
                    continue;
                }

                if (c == '-' && Peek(1) == '-')
                {
                    ScanComment(line, column, start);
                    continue;
                }

                if (headersOnly) break;
                if (c == ';')
                {
                    ErrorCode(line, column, "lex.semicolon");
                    AdvanceChar();
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    ScanString(c, start, line, column);
                    continue;
                }

                if (c == '`')
                {
                    ScanBacktick(start, line, column);
                    continue;
                }

                if (char.IsDigit(c))
                {
                    ScanNumber(start, line, column);
                    continue;
                }

                if (IsIdentStart(c))
                {
                    ScanIdentifier(start, line, column);
                    continue;
                }

                switch (c)
                {
                    case '-':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Minus, "-", start, line, column));
                        break;
                    case '*':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Star, "*", start, line, column));
                        break;
                    case '#':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Hash, "#", start, line, column));
                        break;
                    case '@':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.At, "@", start, line, column));
                        break;
                    case '.':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Dot, ".", start, line, column));
                        break;
                    case ',':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Comma, ",", start, line, column));
                        break;
                    case ':':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Colon, ":", start, line, column));
                        break;
                    case '[':
                    case ']':
                        AdvanceChar();
                        AddToken(MakeToken(c == '[' ? TokenKind.LBracket : TokenKind.RBracket, c.ToString(), start, line, column));
                        break;
                    case '(':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.LParen, "(", start, line, column));
                        break;
                    case ')':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.RParen, ")", start, line, column));
                        break;
                    case '=':
                        AdvanceChar();
                        AddToken(MakeToken(TokenKind.Equal, "=", start, line, column));
                        break;
                    case '!':
                        if (Peek(1) == '=')
                        {
                            AdvanceChar();
                            AdvanceChar();
                            AddToken(MakeToken(TokenKind.NotEqual, "!=", start, line, column));
                        }
                        else
                        {
                            ErrorCode(line, column, "lex.bang");
                            AdvanceChar();
                        }
                        break;
                    case '<':
                        if (Peek(1) == '=')
                        {
                            AdvanceChar();
                            AdvanceChar();
                            AddToken(MakeToken(TokenKind.LessEqual, "<=", start, line, column));
                        }
                        else
                        {
                            AdvanceChar();
                            AddToken(MakeToken(TokenKind.Less, "<", start, line, column));
                        }
                        break;
                    case '>':
                        if (Peek(1) == '=')
                        {
                            AdvanceChar();
                            AdvanceChar();
                            AddToken(MakeToken(TokenKind.GreaterEqual, ">=", start, line, column));
                        }
                        else
                        {
                            AdvanceChar();
                            AddToken(MakeToken(TokenKind.Greater, ">", start, line, column));
                        }
                        break;
                    default:
                        ErrorCode(line, column, "lex.unknown_char", c);
                        AdvanceChar();
                        break;
                }
            }

            AddToken(MakeToken(TokenKind.EndOfFile, string.Empty, _pos, _line, _column));
            return _result;
        }

        // ---------------------------------------------------------------- scanning

        private void ScanComment(int line, int column, int start)
        {
            AdvanceChar();
            AdvanceChar();
            int contentStart = _pos;
            while (!AtEnd && Current != '\n' && Current != '\r') AdvanceChar();
            string raw = _text.Substring(contentStart, _pos - contentStart);
            TryReadHeader(raw, line, column, start);
        }

        // Only registered header names consume comments. Value syntax belongs to each handler.
        private void TryReadHeader(string raw, int line, int column, int start)
        {
            string trimmed = raw.Trim();
            int colon = trimmed.IndexOf(':');
            if (colon < 1) return;
            switch (trimmed.Substring(0, colon).TrimEnd(' ', '\t').ToLowerInvariant())
            {
                case "lang":
                    ReadLangDirective(trimmed, colon, line, column, start);
                    break;
                case "disabled":
                    if (_result.Tokens.Count != 0) break;
                    string value = trimmed.Substring(colon + 1).Trim();
                    bool disabled = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    if (!disabled && !value.Equals("false", StringComparison.OrdinalIgnoreCase)) break;
                    _result.Disabled |= disabled;
                    if (_headerEdits != null)
                    {
                        int begin = start;
                        while (begin > 0 && (_text[begin - 1] == ' ' || _text[begin - 1] == '\t')) begin--;
                        int end = _pos;
                        if (end < _text.Length && _text[end] == '\r') end++;
                        if (end < _text.Length && _text[end] == '\n') end++;
                        int valueStart = _pos - (raw.Length - raw.TrimEnd().Length) - value.Length;
                        _headerEdits.Add((begin, end, valueStart, disabled));
                    }
                    break;
            }
        }

        private void ReadLangDirective(string trimmed, int colon, int line, int column, int start)
        {
            var directive = new LangDirective
            {
                Raw = trimmed,
                Line = line,
                Column = column,
                Offset = start,
                IsValid = true
            };

            string rest = trimmed.Substring(colon + 1);
            string[] pieces = rest.Split(',');
            var languages = new List<string>();
            for (int p = 0; p < pieces.Length; p++)
            {
                string code = pieces[p].Trim();
                if (code.Length == 0)
                {
                    directive.IsValid = false;
                    ErrorCode(line, column, "lex.lang_empty");
                    continue;
                }

                string canonical = CanonicalLocale(code);
                if (canonical == null)
                {
                    directive.IsValid = false;
                    ErrorCode(line, column, "lex.lang_unknown", code,
                        Candidates.List("Available", KnownLocales));
                    continue;
                }
                languages.Add(canonical);
            }

            if (languages.Count == 0) directive.IsValid = false;
            directive.Languages = languages.ToArray();
            _result.Directives.Add(directive);
        }

        private static string CanonicalLocale(string code)
        {
            for (int i = 0; i < KnownLocales.Length; i++)
            {
                if (string.Equals(KnownLocales[i], code, StringComparison.OrdinalIgnoreCase))
                    return KnownLocales[i];
            }
            return null;
        }

        private void ScanString(char quote, int start, int line, int column)
        {
            AdvanceChar();
            var sb = new StringBuilder();
            bool closed = false;

            while (!AtEnd)
            {
                char c = Current;
                if (c == quote)
                {
                    AdvanceChar();
                    closed = true;
                    break;
                }

                if (c == '\\')
                {
                    int escapeLine = _line;
                    int escapeColumn = _column;
                    AdvanceChar();
                    if (AtEnd) break;
                    char escaped = Current;
                    switch (escaped)
                    {
                        case '%':
                        case '_':
                            sb.Append('\\').Append(escaped);
                            AdvanceChar();
                            break;
                        case '\\':
                            sb.Append('\\');
                            AdvanceChar();
                            break;
                        case '"':
                            sb.Append('"');
                            AdvanceChar();
                            break;
                        case '\'':
                            sb.Append('\'');
                            AdvanceChar();
                            break;
                        case 'n':
                            sb.Append('\n');
                            AdvanceChar();
                            break;
                        case 't':
                            sb.Append('\t');
                            AdvanceChar();
                            break;
                        case 'r':
                            sb.Append('\r');
                            AdvanceChar();
                            break;
                        default:
                            ErrorCode(escapeLine, escapeColumn, "lex.bad_escape", escaped);
                            sb.Append(escaped);
                            AdvanceChar();
                            break;
                    }
                    continue;
                }

                sb.Append(c);
                AdvanceChar();
            }

            if (!closed) ErrorCode(line, column, "lex.unclosed_string");
            AddToken(MakeToken(TokenKind.String, sb.ToString(), start, line, column));
        }

        private void ScanBacktick(int start, int line, int column)
        {
            AdvanceChar();
            int contentStart = _pos;
            while (!AtEnd && Current != '`') AdvanceChar();
            string text = _text.Substring(contentStart, _pos - contentStart).Trim();
            bool closed = false;
            if (!AtEnd && Current == '`')
            {
                AdvanceChar();
                closed = true;
            }
            if (!closed) ErrorCode(line, column, "lex.unclosed_backtick");
            AddToken(MakeToken(TokenKind.Backtick, text, start, line, column));
        }

        private void ScanNumber(int start, int line, int column)
        {
            long intPart = 0;
            while (!AtEnd && char.IsDigit(Current))
            {
                if (intPart < 900000000000000000L) intPart = intPart * 10 + (Current - '0');
                AdvanceChar();
            }

            bool hasFraction = false;
            double fraction = 0;
            double scale = 1;
            if (!AtEnd && Current == '.' && char.IsDigit(Peek(1)))
            {
                hasFraction = true;
                AdvanceChar();
                while (!AtEnd && char.IsDigit(Current))
                {
                    fraction = fraction * 10 + (Current - '0');
                    scale *= 10;
                    AdvanceChar();
                }
            }

            double number = intPart + (hasFraction ? fraction / scale : 0d);
            VolumeUnit unit = VolumeUnit.None;
            bool percent = false;

            if (!AtEnd && Current == '%')
            {
                percent = true;
                AdvanceChar();
            }
            else
            {
                char c0 = Current;
                char c1 = Peek(1);
                char c2 = Peek(2);
                if ((c0 == 'l' || c0 == 'L') && !IsIdentPart(c1))
                {
                    unit = VolumeUnit.Liter;
                    AdvanceChar();
                }
                else if ((c0 == 'm' || c0 == 'M') && (c1 == 'l' || c1 == 'L') && !IsIdentPart(c2))
                {
                    unit = VolumeUnit.Milliliter;
                    AdvanceChar();
                    AdvanceChar();
                }
                else if ((c0 == 'u' || c0 == 'U') && (c1 == 'l' || c1 == 'L') && !IsIdentPart(c2))
                {
                    unit = VolumeUnit.Microliter;
                    AdvanceChar();
                    AdvanceChar();
                }
            }

            TokenKind kind;
            if (percent) kind = TokenKind.Percent;
            else if (unit != VolumeUnit.None) kind = TokenKind.Volume;
            else if (hasFraction) kind = TokenKind.Decimal;
            else kind = TokenKind.Integer;

            Token token = MakeToken(kind, _text.Substring(start, _pos - start), start, line, column);
            token.IntegerValue = intPart;
            token.NumericValue = number;
            token.Unit = unit;
            AddToken(token);
        }

        private void ScanIdentifier(int start, int line, int column)
        {
            while (!AtEnd && IsIdentPart(Current)) AdvanceChar();
            AddToken(MakeToken(TokenKind.Identifier, _text.Substring(start, _pos - start), start, line, column));
        }

        // ---------------------------------------------------------------- plumbing

        private bool AtEnd
        {
            get { return _pos >= _text.Length; }
        }

        private char Current
        {
            get { return _pos < _text.Length ? _text[_pos] : '\0'; }
        }

        private char Peek(int offset)
        {
            int p = _pos + offset;
            return p >= 0 && p < _text.Length ? _text[p] : '\0';
        }

        private void AdvanceChar()
        {
            if (AtEnd) return;
            char c = _text[_pos++];
            if (c == '\n')
            {
                _line++;
                _column = 1;
            }
            else if (c == '\r')
            {
                if (!AtEnd && _text[_pos] == '\n') _pos++;
                _line++;
                _column = 1;
            }
            else
            {
                _column++;
            }
        }

        private Token MakeToken(TokenKind kind, string text, int start, int line, int column)
        {
            return new Token(kind, text)
            {
                Start = start,
                End = _pos,
                Line = line,
                Column = column
            };
        }

        private void AddToken(Token token)
        {
            _result.Tokens.Add(token);
        }

        private void ErrorCode(int line, int column, string code, params object[] args)
        {
            _result.Diagnostics.Add(Diagnostic.Error(_path, line, column, code, args));
        }

        public static bool IsIdentifier(string value)
        {
            if (string.IsNullOrEmpty(value) || !IsIdentStart(value[0])) return false;
            for (int i = 1; i < value.Length; i++)
                if (!IsIdentPart(value[i])) return false;
            return true;
        }

        private static bool IsIdentStart(char c)
        {
            return c == '_' || char.IsLetter(c);
        }

        private static bool IsIdentPart(char c)
        {
            return c == '_' || char.IsLetterOrDigit(c);
        }
    }
}
