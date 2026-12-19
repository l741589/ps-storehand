using System;

namespace Storehand.Core.Lang
{
    public enum TokenKind
    {
        Identifier = 0,
        String,
        Integer,
        Decimal,
        Volume,
        Percent,
        Backtick,
        Minus,
        Star,
        Hash,
        At,
        Dot,
        Comma,
        Colon,
        LBracket, RBracket,
        LParen,
        RParen,
        Equal,
        NotEqual,
        Less,
        LessEqual,
        Greater,
        GreaterEqual,
        EndOfFile
    }

    /// <summary>
    /// Volume units used by the script language. The scale factors are the game units:
    /// 1 L = 10^6, 1 ml = 10^3, 1 ul = 1 (spec v0.30, section 7.4).
    /// </summary>
    public enum VolumeUnit
    {
        None = 0,
        Microliter = 1,
        Milliliter = 2,
        Liter = 3
    }

    /// <summary>
    /// One lexical token. Line and column are 1-based, offsets are 0-based into the source
    /// string, End is exclusive. Comments are not tokens (they are collected separately by
    /// the lexer for the `-- lang:` directive).
    /// </summary>
    public sealed class Token
    {
        public TokenKind Kind;
        /// <summary>Decoded payload: identifier text, string value, backtick content or number source text.</summary>
        public string Text;
        public int Line;
        public int Column;
        public int Start;
        public int End;
        /// <summary>For Integer tokens.</summary>
        public long IntegerValue;
        /// <summary>For Decimal / Volume / Percent tokens: the number before the unit.</summary>
        public double NumericValue;
        /// <summary>For Volume tokens.</summary>
        public VolumeUnit Unit;

        public Token(TokenKind kind, string text)
        {
            Kind = kind;
            Text = text ?? string.Empty;
        }

        public bool Is(TokenKind kind)
        {
            return Kind == kind;
        }

        /// <summary>Keyword comparison, case insensitive (spec 5.4).</summary>
        public bool IsKeyword(string keyword)
        {
            return Kind == TokenKind.Identifier &&
                   string.Equals(Text, keyword, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Name comparison, case sensitive (event names, tags, ids).</summary>
        public bool IsName(string name)
        {
            return Kind == TokenKind.Identifier && string.Equals(Text, name, StringComparison.Ordinal);
        }

        public string Describe()
        {
            switch (Kind)
            {
                case TokenKind.EndOfFile:
                    return "文件末尾";
                case TokenKind.String:
                    return "字符串 \"" + Text + "\"";
                case TokenKind.Backtick:
                    return "反引号 `" + Text + "`";
                case TokenKind.Integer:
                case TokenKind.Decimal:
                case TokenKind.Volume:
                case TokenKind.Percent:
                    return "数字 " + Text;
                default:
                    return "'" + Text + "'";
            }
        }

        public override string ToString()
        {
            return Kind + "(" + Text + ")@" + Line + ":" + Column;
        }
    }
}
