namespace Tesearis.GlslParser.Lexing
{
    /// <summary>
    /// The flat set of lexical token kinds produced by <see cref="Lexer"/> — punctuation/operators,
    /// literals, and the two identifier-shaped kinds. GLSL shares its full operator/punctuation set
    /// with the wider C family.
    /// Preprocessor-only kinds (<see cref="Hash"/>/<see cref="HashHash"/>) only appear in the raw
    /// token stream the lexer produces; <see cref="Preprocessing.Preprocessor"/> consumes them and
    /// they never reach the parser.
    /// </summary>
    public enum GlslTokenKind
    {
        /// <summary>An unrecognized character; the lexer never throws, so this plus an Error
        /// diagnostic is emitted instead, and the cursor still advances.</summary>
        Unknown,
        EndOfFile,

        Identifier,

        /// <summary>An identifier-shaped lexeme found in the <see cref="GlslKeywords"/> table; the
        /// specific keyword text and category are read from <see cref="Token.Text"/> and
        /// <see cref="GlslKeywords.GetCategory"/> rather than from separate enum members.
        /// </summary>
        Keyword,

        IntegerLiteral,
        FloatLiteral,

        /// <summary>Core GLSL has no string type or string-literal expression syntax; this exists
        /// purely so directive lines (e.g. a non-standard <c>#include "..."</c>) can still be
        /// lexed uniformly rather than needing bespoke raw-text scanning.</summary>
        StringLiteral,

        OpenBrace,
        CloseBrace,
        OpenParen,
        CloseParen,
        OpenBracket,
        CloseBracket,
        Semicolon,
        Comma,
        Dot,
        Question,
        Colon,

        Equals,
        PlusEquals,
        MinusEquals,
        StarEquals,
        SlashEquals,
        PercentEquals,
        AmpersandEquals,
        PipeEquals,
        CaretEquals,
        LessThanLessThanEquals,
        GreaterThanGreaterThanEquals,

        EqualsEquals,
        ExclamationEquals,
        LessThan,
        GreaterThan,
        LessThanEquals,
        GreaterThanEquals,

        AmpersandAmpersand,
        PipePipe,
        Exclamation,

        Ampersand,
        Pipe,
        Caret,
        Tilde,
        LessThanLessThan,
        GreaterThanGreaterThan,

        PlusPlus,
        MinusMinus,
        Plus,
        Minus,
        Star,
        Slash,
        Percent,

        /// <summary>A standalone <c>#</c>. Only meaningful pre-preprocessing: outside a macro
        /// replacement list it starts a directive line, inside one it's the stringize operator.</summary>
        Hash,

        /// <summary>A standalone <c>##</c> (token-paste), meaningful only inside a function-like macro replacement list.</summary>
        HashHash
    }
}
