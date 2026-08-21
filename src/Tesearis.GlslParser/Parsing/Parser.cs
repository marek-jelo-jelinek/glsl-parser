using System;
using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Parsing
{
    /// <summary>
    /// Recursive-descent parser over this library's GLSL grammar (ES 1.00/3.00 plus a compatible
    /// desktop ~1.20/1.50 subset): struct declarations, precision statements, layout-qualified
    /// declarations, interface blocks, global variables, function declarations, the full statement
    /// grammar (blocks, if/else, for/while/do-while, switch/case, return/discard/break/continue,
    /// local declarations), and a one-method-per-precedence-level expression ladder
    /// (assignment → ternary → logical → bitwise → equality → relational → shift → additive →
    /// multiplicative → unary → postfix → primary). There is no unary/cast disambiguation step —
    /// core GLSL has no C-style cast syntax at all.
    /// </summary>
    public partial class Parser
    {
        /// <summary>Caps statement-parsing recursion (unbraced nested if/for/while bodies) so
        /// pathologically nested input reports <see cref="DiagnosticIds.RecursionLimitExceeded"/>
        /// instead of overflowing the stack — mirrors <c>MacroExpander.MaxExpansionDepth</c>, the
        /// analogous guard on the preprocessor side. Kept separate from
        /// <see cref="MaxExpressionRecursionDepth"/>: one level of statement nesting costs far
        /// fewer native stack frames than one level of expression nesting does, so the two need
        /// different budgets to both stay safely below a typical thread's stack size.</summary>
        private const int MaxRecursionDepth = 200;

        /// <summary>Caps expression-parsing recursion (deep parens, chained prefix operators) —
        /// see <see cref="MaxRecursionDepth"/> for why this is a separate, much lower budget. Every
        /// one level of nesting re-enters the *entire* precedence ladder (assignment → … → unary →
        /// postfix → primary and back down through a parenthesized/call/index expression), roughly
        /// 15-20 native stack frames per level, so even a moderate depth here consumes far more
        /// stack than the same depth would in the statement grammar.</summary>
        private const int MaxExpressionRecursionDepth = 64;

        private readonly SourceText _source;
        private readonly List<Token> _tokens;
        private int _index;
        private bool _reportedEndOfFile;
        private int _statementDepth;
        private int _expressionDepth;

        public Parser(SourceText source, List<Token> tokens, DiagnosticSink diagnostics)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
            if (_tokens.Count == 0) throw new ArgumentException("Token list must contain at least an EndOfFile token.", nameof(tokens));
            Diagnostics = diagnostics ?? new DiagnosticSink(source);
        }

        public DiagnosticSink Diagnostics { get; }

        private Token Current => _tokens[_index];

        private Token Peek(int offset)
        {
            var index = _index + offset;
            if (index < 0) index = 0;
            if (index >= _tokens.Count) index = _tokens.Count - 1;
            return _tokens[index];
        }

        private bool AtEnd => Current.Kind == GlslTokenKind.EndOfFile;

        private Token Advance()
        {
            var token = Current;
            if (_index < _tokens.Count - 1) _index++;
            return token;
        }

        private bool Match(GlslTokenKind kind)
        {
            if (Current.Kind != kind) return false;
            Advance();
            return true;
        }

        private Token Expect(GlslTokenKind kind, string description, string diagnosticId = DiagnosticIds.ExpectedToken)
        {
            if (Current.Kind == kind) return Advance();

            if (AtEnd)
            {
                if (!_reportedEndOfFile)
                {
                    _reportedEndOfFile = true;
                    Diagnostics.Error(DiagnosticIds.UnexpectedEndOfFile, Current.Span, "Unexpected end of file; expected " + description + ".");
                }
            }
            else
            {
                Diagnostics.Error(diagnosticId, Current.Span, "Expected " + description + " but found '" + Current.Text + "'.");
            }

            return Token.Missing(kind, new TextSpan(Current.Span.Start, 0), Current.Line, Current.Column);
        }

        private bool IsKeyword(string text)
        {
            return Current.Kind == GlslTokenKind.Keyword && Current.Text == text;
        }

        private TextSpan SpanFrom(int start)
        {
            var last = _tokens[_index > 0 ? _index - 1 : 0];
            return TextSpan.FromBounds(start, Math.Max(start, last.Span.End));
        }

        /// <summary>Advances past tokens until a recovery point (or EOF), consuming a trailing
        /// <c>;</c> into the returned span. Does not consume a trailing <c>}</c> or the token that
        /// starts the next declaration — those are left for the caller's loop to re-dispatch on.</summary>
        private TextSpan SkipToRecoveryPoint()
        {
            var start = Current.Span.Start;
            while (!AtEnd && !IsRecoveryPoint(Current)) Advance();
            if (!AtEnd && Current.Kind == GlslTokenKind.Semicolon) Advance();
            return SpanFrom(start);
        }

        private static bool IsRecoveryPoint(Token token)
        {
            if (token.Kind == GlslTokenKind.Semicolon) return true;
            if (token.Kind == GlslTokenKind.CloseBrace) return true;
            if (token.Kind == GlslTokenKind.Keyword && GlslKeywords.IsDeclarationKeyword(token.Text)) return true;
            // A statement-starting control-flow keyword (if/for/while/...) is also a resync point —
            // needed now that this method doubles as the recovery boundary inside statement blocks,
            // not just at the top level.
            if (token.Kind == GlslTokenKind.Keyword && GlslKeywords.IsControlFlowKeyword(token.Text)) return true;
            return IsTopLevelTypeStart(token);
        }

        /// <summary>Statement-level counterpart of <see cref="SkipToRecoveryPoint"/>: additionally
        /// stops at anything that could start an expression statement. Unlike
        /// <see cref="IsRecoveryPoint"/>, which deliberately doesn't treat a bare identifier as a
        /// resync point (common mid-declaration noise), inside a block a bare identifier routinely
        /// IS the next statement — without this, recovery would swallow it.</summary>
        private TextSpan SkipToStatementRecoveryPoint()
        {
            var start = Current.Span.Start;
            while (!AtEnd && !IsRecoveryPoint(Current) && !CanStartExpression(Current)) Advance();
            if (!AtEnd && Current.Kind == GlslTokenKind.Semicolon) Advance();
            return SpanFrom(start);
        }

        /// <summary>Beyond a recognized declaration keyword, also treats the start of the next
        /// global-variable/function declaration (a type/qualifier keyword) as a resync point,
        /// since that's overwhelmingly the common real-world recovery target.</summary>
        private static bool IsTopLevelTypeStart(Token token)
        {
            if (token.Kind == GlslTokenKind.Keyword) return GlslKeywords.IsTypeKeyword(token.Text) || IsQualifierOrPrecisionKeyword(token.Text);
            return false;
        }

        /// <summary>Whether <paramref name="token"/> could plausibly start a type-or-qualifier-led
        /// declaration. Deliberately admits any bare identifier (the only way to recognize
        /// user-defined type names like <c>MyStruct instance;</c> without a symbol table).</summary>
        private static bool StartsTypeOrQualifier(Token token)
        {
            if (token.Kind == GlslTokenKind.Identifier) return true;
            if (token.Kind == GlslTokenKind.Keyword) return GlslKeywords.IsTypeKeyword(token.Text) || IsQualifierOrPrecisionKeyword(token.Text);
            return false;
        }

        private static bool IsQualifierOrPrecisionKeyword(string text)
        {
            var category = GlslKeywords.GetCategory(text);
            return (category & (GlslKeywordCategory.Qualifier | GlslKeywordCategory.PrecisionQualifier)) != 0;
        }

        public CompilationUnitNode ParseCompilationUnit(IEnumerable<PragmaDirectiveNode> pragmas, VersionDirectiveNode version,
            IEnumerable<ExtensionDirectiveNode> extensions)
        {
            var start = Current.Span.Start;
            var declarations = new List<GlslNode>();
            while (!AtEnd)
            {
                var before = _index;
                declarations.Add(ParseTopLevelDeclaration());
                if (_index == before) Advance();
            }

            return new CompilationUnitNode(SpanFrom(start), declarations, pragmas, version, extensions);
        }

        private GlslNode ParseTopLevelDeclaration()
        {
            var start = Current.Span.Start;

            if (IsKeyword("struct")) return ParseStructDeclaration(start);
            if (IsKeyword("precision")) return ParsePrecisionDeclaration(start);

            LayoutQualifierNode layoutQualifier = null;
            if (IsKeyword("layout")) layoutQualifier = ParseLayoutQualifier();

            if (StartsTypeOrQualifier(Current) || layoutQualifier != null)
            {
                var qualifiers = ParseQualifierList();

                // An interface block is "qualifier(s) NAME {" — distinguished from an ordinary
                // "qualifier(s) TYPE name" declaration purely by the '{' immediately following the
                // name, since GLSL has no separate keyword introducing a block.
                if ((Current.Kind == GlslTokenKind.Identifier || Current.Kind == GlslTokenKind.Keyword) &&
                    Peek(1).Kind == GlslTokenKind.OpenBrace)
                {
                    return ParseInterfaceBlockDeclaration(start, layoutQualifier, qualifiers);
                }

                var type = ParseTypeName();
                var nameToken = Expect(GlslTokenKind.Identifier, "declaration name");

                if (Current.Kind == GlslTokenKind.OpenParen) return ParseFunctionDeclaration(start, type, nameToken);

                var declarators = ParseDeclaratorList(nameToken);
                return new GlobalVariableDeclarationNode(SpanFrom(start), layoutQualifier, qualifiers, type, declarators);
            }

            Diagnostics.Error(DiagnosticIds.ExpectedDeclaration, Current.Span, "Expected a declaration but found '" + Current.Text + "'.");
            return new ErrorNode(SkipToRecoveryPoint(), "Unrecognized top-level content.");
        }

        private PrecisionDeclarationNode ParsePrecisionDeclaration(int start)
        {
            Advance(); // 'precision'

            string precisionQualifier = null;
            if (Current.Kind == GlslTokenKind.Keyword && GlslKeywords.IsPrecisionQualifierKeyword(Current.Text))
            {
                precisionQualifier = Advance().Text;
            }
            else
            {
                Diagnostics.Error(DiagnosticIds.MalformedPrecisionStatement, Current.Span,
                    "Expected 'highp', 'mediump', or 'lowp' after 'precision'.");
            }

            var type = ParseTypeName();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new PrecisionDeclarationNode(SpanFrom(start), precisionQualifier, type);
        }

        /// <summary>An <c>= expression</c> initializer on a declarator or parameter default value.
        /// No terminator tracking needed: an expression production never itself consumes a bare
        /// top-level <c>,</c> or <c>;</c> (call/index argument lists are scoped by their own
        /// brackets), so parsing naturally stops where the declarator/parameter-list terminator
        /// begins.</summary>
        private InitializerNode TryParseInitializerExpression()
        {
            if (!Match(GlslTokenKind.Equals)) return null;

            var start = Current.Span.Start;
            var expression = ParseAssignment();
            return new InitializerNode(SpanFrom(start), expression);
        }
    }
}