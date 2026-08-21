using System;
using System.Collections.Generic;
using System.Globalization;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Lexing
{
    /// <summary>
    /// Turns GLSL/GLSL ES source text into a flat token stream.
    /// </summary>
    public sealed class Lexer
    {
        private readonly SourceText _source;
        private readonly string _text;
        private int _position; // LOCAL cursor into _text
        private bool _isFirstToken = true;

        public Lexer(SourceText source, DiagnosticSink diagnostics)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _text = source.Text;
            Diagnostics = diagnostics ?? new DiagnosticSink(source);
        }

        public DiagnosticSink Diagnostics { get; }

        public List<Token> Tokenize()
        {
            var tokens = new List<Token>(Math.Max(16, _text.Length / 6));
            Token token;
            do
            {
                token = NextToken();
                tokens.Add(token);
            } while (token.Kind != GlslTokenKind.EndOfFile);

            return tokens;
        }

        private Token NextToken()
        {
            var atLineStart = SkipTrivia() || _isFirstToken;
            _isFirstToken = false;

            var start = _position;
            Token token;
            if (_position >= _text.Length)
            {
                token = Make(GlslTokenKind.EndOfFile, start, start);
            }
            else
            {
                var c = Peek();
                if (IsIdentifierStart(c)) token = ReadIdentifierOrKeyword();
                else if (char.IsDigit(c) || (c == '.' && char.IsDigit(Peek(1)))) token = ReadNumericLiteral();
                else if (c == '"') token = ReadStringLiteral();
                else token = ReadPunctuation();
            }

            token.IsAtStartOfLine = atLineStart;
            return token;
        }

        /// <summary>
        /// Consumes whitespace, comments and backslash-newline line-continuations. Returns true
        /// iff a genuine, un-spliced physical line break was consumed (used by
        /// <see cref="NextToken"/> to stamp <see cref="Token.IsAtStartOfLine"/> — a splice joins
        /// two physical lines into one logical line, so it must not count as a line break).
        /// </summary>
        private bool SkipTrivia()
        {
            var sawNewline = false;

            while (true)
            {
                var c = Peek();

                // Backslash-newline line splicing: consumed as trivia everywhere, not just inside
                // preprocessor directives, and deliberately does NOT count as a line break — the
                // spliced line is one logical line. Token spans are untouched (the lexer indexes
                // _text in place), so no offset-map bookkeeping is needed here, unlike a scanner
                // that copies/rewrites text.
                if (c == '\\')
                {
                    var breakLength = LineBreakLength(Peek(1), Peek(2));
                    if (breakLength > 0)
                    {
                        _position += 1 + breakLength;
                        continue;
                    }
                }

                if (c == '\n' || c == '\r')
                {
                    _position += LineBreakLength(c, Peek(1));
                    sawNewline = true;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    _position++;
                    continue;
                }

                if (c == '/' && Peek(1) == '/')
                {
                    _position += 2;
                    while (_position < _text.Length && _text[_position] != '\n' && _text[_position] != '\r') _position++;
                    continue;
                }

                if (c == '/' && Peek(1) == '*')
                {
                    var start = _position;
                    _position += 2;
                    var closed = false;
                    while (_position < _text.Length)
                    {
                        if (_text[_position] == '*' && Peek(1) == '/')
                        {
                            _position += 2;
                            closed = true;
                            break;
                        }

                        if (_text[_position] == '\n' || _text[_position] == '\r') sawNewline = true;
                        _position++;
                    }

                    if (!closed)
                    {
                        Diagnostics.Warning(DiagnosticIds.UnterminatedBlockComment, MakeSpan(start, _position), "Unterminated block comment.");
                    }

                    continue;
                }

                return sawNewline;
            }
        }

        /// <summary>Length of the line-break sequence starting at <paramref name="first"/>
        /// (0 if <paramref name="first"/> isn't a line-break character); treats <c>\r\n</c> as
        /// one two-character break.</summary>
        private static int LineBreakLength(char first, char second)
        {
            if (first == '\r') return second == '\n' ? 2 : 1;
            if (first == '\n') return 1;
            return 0;
        }

        private Token ReadIdentifierOrKeyword()
        {
            var start = _position;
            _position++;
            while (_position < _text.Length && IsIdentifierPart(_text[_position])) _position++;
            var text = _text.Substring(start, _position - start);

            Token token;
            if (GlslKeywords.TryGetCanonical(text, out var canonical, out _))
            {
                token = Make(GlslTokenKind.Keyword, start, _position);
                token.CachedText = canonical;
            }
            else
            {
                token = Make(GlslTokenKind.Identifier, start, _position);
                token.CachedText = text;
            }

            return token;
        }

        private Token ReadNumericLiteral()
        {
            var start = _position;

            if (Peek() == '0' && (Peek(1) == 'x' || Peek(1) == 'X')) return ReadHexIntegerLiteral(start);

            var isFloat = false;

            while (_position < _text.Length && char.IsDigit(_text[_position])) _position++;

            if (_position < _text.Length && _text[_position] == '.')
            {
                isFloat = true;
                _position++;
                while (_position < _text.Length && char.IsDigit(_text[_position])) _position++;
            }

            if (_position < _text.Length && (_text[_position] == 'e' || _text[_position] == 'E'))
            {
                var lookahead = _position + 1;
                if (lookahead < _text.Length && (_text[lookahead] == '+' || _text[lookahead] == '-')) lookahead++;
                if (lookahead < _text.Length && char.IsDigit(_text[lookahead]))
                {
                    isFloat = true;
                    _position = lookahead;
                    while (_position < _text.Length && char.IsDigit(_text[_position])) _position++;
                }
            }

            var digitsText = _text.Substring(start, _position - start);

            if (isFloat)
            {
                if (!double.TryParse(digitsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatValue))
                {
                    Diagnostics.Error(DiagnosticIds.InvalidNumericLiteral, MakeSpan(start, _position), "Malformed floating-point literal.");
                    floatValue = 0;
                }

                // Unlike HLSL/C, core GLSL floating-point literals carry no suffix at all — a
                // trailing 'f'/'h' (a common HLSL-porting mistake) is deliberately left for the
                // next token to pick up as its own identifier, rather than being consumed here.
                var token = Make(GlslTokenKind.FloatLiteral, start, _position);
                token.FloatValue = floatValue;
                return token;
            }
            else
            {
                if (!ulong.TryParse(digitsText, NumberStyles.None, CultureInfo.InvariantCulture, out var integerValue))
                {
                    Diagnostics.Error(DiagnosticIds.InvalidNumericLiteral, MakeSpan(start, _position), "Malformed integer literal.");
                    integerValue = 0;
                }

                var suffix = ReadIntegerSuffix();
                var token = Make(GlslTokenKind.IntegerLiteral, start, _position);
                token.IntegerValue = integerValue;
                token.NumericSuffix = suffix;
                return token;
            }
        }

        private Token ReadHexIntegerLiteral(int start)
        {
            _position += 2;
            var digitsStart = _position;

            // Hex-digit scanning is greedy and happens before suffix scanning: the 'F' in
            // "0x1F" is a hex digit, not a suffix — hex integers have no separate suffix form.
            while (_position < _text.Length && IsHexDigit(_text[_position])) _position++;

            var hexDigits = _text.Substring(digitsStart, _position - digitsStart);
            ulong integerValue = 0;
            if (hexDigits.Length == 0)
            {
                Diagnostics.Error(DiagnosticIds.InvalidNumericLiteral, MakeSpan(start, _position), "Hexadecimal literal has no digits.");
            }
            else
            {
                try
                {
                    integerValue = Convert.ToUInt64(hexDigits, 16);
                }
                catch (Exception)
                {
                    Diagnostics.Error(DiagnosticIds.InvalidNumericLiteral, MakeSpan(start, _position), "Malformed hexadecimal literal.");
                }
            }

            var suffix = ReadIntegerSuffix();
            var token = Make(GlslTokenKind.IntegerLiteral, start, _position);
            token.IsHex = true;
            token.IntegerValue = integerValue;
            token.NumericSuffix = suffix;
            return token;
        }

        private NumericLiteralSuffix ReadIntegerSuffix()
        {
            var c = Peek();
            if (c is 'u' or 'U')
            {
                _position++;
                return NumericLiteralSuffix.Unsigned;
            }

            return NumericLiteralSuffix.None;
        }

        private Token ReadStringLiteral()
        {
            var start = _position;
            _position++; // opening quote
            var valueStart = _position;
            var terminated = false;

            while (_position < _text.Length)
            {
                var c = _text[_position];
                if (c == '"')
                {
                    terminated = true;
                    break;
                }

                if (c is '\n' or '\r') break;

                if (c == '\\' && _position + 1 < _text.Length && _text[_position + 1] != '\n' && _text[_position + 1] != '\r')
                {
                    _position += 2;
                    continue;
                }

                _position++;
            }

            var valueEnd = _position;
            if (terminated) _position++; // closing quote

            var token = Make(GlslTokenKind.StringLiteral, start, _position);
            token.ValueSpan = MakeSpan(valueStart, valueEnd);

            if (!terminated)
            {
                Diagnostics.Error(DiagnosticIds.UnterminatedString, token.Span, "Unterminated string literal.");
            }

            return token;
        }

        private Token ReadPunctuation()
        {
            var start = _position;
            var c = Peek();

            switch (c)
            {
                case '{':
                    _position++;
                    return Make(GlslTokenKind.OpenBrace, start, _position);
                case '}':
                    _position++;
                    return Make(GlslTokenKind.CloseBrace, start, _position);
                case '(':
                    _position++;
                    return Make(GlslTokenKind.OpenParen, start, _position);
                case ')':
                    _position++;
                    return Make(GlslTokenKind.CloseParen, start, _position);
                case '[':
                    _position++;
                    return Make(GlslTokenKind.OpenBracket, start, _position);
                case ']':
                    _position++;
                    return Make(GlslTokenKind.CloseBracket, start, _position);
                case ';':
                    _position++;
                    return Make(GlslTokenKind.Semicolon, start, _position);
                case ',':
                    _position++;
                    return Make(GlslTokenKind.Comma, start, _position);
                case '.':
                    _position++;
                    return Make(GlslTokenKind.Dot, start, _position);
                case '?':
                    _position++;
                    return Make(GlslTokenKind.Question, start, _position);
                case ':':
                    _position++;
                    return Make(GlslTokenKind.Colon, start, _position);
                case '~':
                    _position++;
                    return Make(GlslTokenKind.Tilde, start, _position);

                case '=':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.EqualsEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Equals, start, _position);

                case '!':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.ExclamationEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Exclamation, start, _position);

                case '+':
                    if (Peek(1) == '+')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.PlusPlus, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.PlusEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Plus, start, _position);

                case '-':
                    if (Peek(1) == '-')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.MinusMinus, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.MinusEquals, start, _position);
                    }

                    // '-' is always its own token here, never folded into a following numeric
                    // literal — GLSL unary/binary expression grammar needs '-' as a real
                    // operator token.
                    _position++;
                    return Make(GlslTokenKind.Minus, start, _position);

                case '*':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.StarEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Star, start, _position);

                case '/':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.SlashEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Slash, start, _position);

                case '%':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.PercentEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Percent, start, _position);

                case '&':
                    if (Peek(1) == '&')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.AmpersandAmpersand, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.AmpersandEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Ampersand, start, _position);

                case '|':
                    if (Peek(1) == '|')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.PipePipe, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.PipeEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Pipe, start, _position);

                case '^':
                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.CaretEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Caret, start, _position);

                case '<':
                    if (Peek(1) == '<' && Peek(2) == '=')
                    {
                        _position += 3;
                        return Make(GlslTokenKind.LessThanLessThanEquals, start, _position);
                    }

                    if (Peek(1) == '<')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.LessThanLessThan, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.LessThanEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.LessThan, start, _position);

                case '>':
                    if (Peek(1) == '>' && Peek(2) == '=')
                    {
                        _position += 3;
                        return Make(GlslTokenKind.GreaterThanGreaterThanEquals, start, _position);
                    }

                    if (Peek(1) == '>')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.GreaterThanGreaterThan, start, _position);
                    }

                    if (Peek(1) == '=')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.GreaterThanEquals, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.GreaterThan, start, _position);

                case '#':
                    if (Peek(1) == '#')
                    {
                        _position += 2;
                        return Make(GlslTokenKind.HashHash, start, _position);
                    }

                    _position++;
                    return Make(GlslTokenKind.Hash, start, _position);

                default:
                {
                    _position++;
                    var token = Make(GlslTokenKind.Unknown, start, _position);
                    Diagnostics.Error(DiagnosticIds.UnrecognizedCharacter, token.Span,
                        "Unrecognized character '" + c + "'.");
                    return token;
                }
            }
        }

        private char Peek(int offset = 0)
        {
            var index = _position + offset;
            return index >= 0 && index < _text.Length ? _text[index] : '\0';
        }

        private Token Make(GlslTokenKind kind, int localStart, int localEnd)
        {
            var span = MakeSpan(localStart, localEnd);
            return new Token
            {
                Kind = kind,
                Span = span,
                ValueSpan = span,
                Source = _source
            };
        }

        private TextSpan MakeSpan(int localStart, int localEnd)
        {
            return new TextSpan(_source.BaseOffset + localStart, localEnd - localStart);
        }

        private static bool IsIdentifierStart(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        private static bool IsIdentifierPart(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static bool IsHexDigit(char c)
        {
            return c >= '0' && c <= '9' || c >= 'a' && c <= 'f' || c >= 'A' && c <= 'F';
        }
    }
}
