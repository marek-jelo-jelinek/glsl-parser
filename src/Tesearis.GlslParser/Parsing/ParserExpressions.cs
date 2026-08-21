using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private GlslNode ParseExpression()
        {
            return ParseAssignment();
        }

        private static bool IsAssignmentOperator(GlslTokenKind kind)
        {
            return kind is GlslTokenKind.Equals or GlslTokenKind.PlusEquals or GlslTokenKind.MinusEquals or GlslTokenKind.StarEquals
                or GlslTokenKind.SlashEquals or GlslTokenKind.PercentEquals or GlslTokenKind.AmpersandEquals or GlslTokenKind.PipeEquals
                or GlslTokenKind.CaretEquals or GlslTokenKind.LessThanLessThanEquals or GlslTokenKind.GreaterThanGreaterThanEquals;
        }

        private GlslNode ParseAssignment()
        {
            var start = Current.Span.Start;
            var target = ParseConditional();
            if (!IsAssignmentOperator(Current.Kind)) return target;

            var op = Advance();
            var value = ParseAssignment(); // right-associative: a = b = c
            return new AssignmentExpressionNode(SpanFrom(start), target, op.Kind, value);
        }

        private GlslNode ParseConditional()
        {
            var start = Current.Span.Start;
            var condition = ParseLogicalOr();
            if (!Match(GlslTokenKind.Question)) return condition;

            var whenTrue = ParseExpression(); // full expression, matching C's ?: grammar
            Expect(GlslTokenKind.Colon, "':'");
            var whenFalse = ParseConditional(); // right-associative: nested ternaries chain on the else-branch
            return new ConditionalExpressionNode(SpanFrom(start), condition, whenTrue, whenFalse);
        }

        private GlslNode ParseLogicalOr()
        {
            var start = Current.Span.Start;
            var left = ParseLogicalAnd();
            while (Current.Kind == GlslTokenKind.PipePipe)
            {
                var op = Advance();
                var right = ParseLogicalAnd();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseLogicalAnd()
        {
            var start = Current.Span.Start;
            var left = ParseBitwiseOr();
            while (Current.Kind == GlslTokenKind.AmpersandAmpersand)
            {
                var op = Advance();
                var right = ParseBitwiseOr();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseBitwiseOr()
        {
            var start = Current.Span.Start;
            var left = ParseBitwiseXor();
            while (Current.Kind == GlslTokenKind.Pipe)
            {
                var op = Advance();
                var right = ParseBitwiseXor();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseBitwiseXor()
        {
            var start = Current.Span.Start;
            var left = ParseBitwiseAnd();
            while (Current.Kind == GlslTokenKind.Caret)
            {
                var op = Advance();
                var right = ParseBitwiseAnd();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseBitwiseAnd()
        {
            var start = Current.Span.Start;
            var left = ParseEquality();
            while (Current.Kind == GlslTokenKind.Ampersand)
            {
                var op = Advance();
                var right = ParseEquality();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseEquality()
        {
            var start = Current.Span.Start;
            var left = ParseRelational();
            while (Current.Kind == GlslTokenKind.EqualsEquals || Current.Kind == GlslTokenKind.ExclamationEquals)
            {
                var op = Advance();
                var right = ParseRelational();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseRelational()
        {
            var start = Current.Span.Start;
            var left = ParseShift();
            while (Current.Kind is GlslTokenKind.LessThan or GlslTokenKind.GreaterThan or GlslTokenKind.LessThanEquals
                   or GlslTokenKind.GreaterThanEquals)
            {
                var op = Advance();
                var right = ParseShift();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseShift()
        {
            var start = Current.Span.Start;
            var left = ParseAdditive();
            while (Current.Kind is GlslTokenKind.LessThanLessThan or GlslTokenKind.GreaterThanGreaterThan)
            {
                var op = Advance();
                var right = ParseAdditive();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseAdditive()
        {
            var start = Current.Span.Start;
            var left = ParseMultiplicative();
            while (Current.Kind is GlslTokenKind.Plus or GlslTokenKind.Minus)
            {
                var op = Advance();
                var right = ParseMultiplicative();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private GlslNode ParseMultiplicative()
        {
            var start = Current.Span.Start;
            var left = ParseUnary();
            while (Current.Kind is GlslTokenKind.Star or GlslTokenKind.Slash or GlslTokenKind.Percent)
            {
                var op = Advance();
                var right = ParseUnary();
                left = new BinaryExpressionNode(SpanFrom(start), left, op.Kind, right);
            }

            return left;
        }

        private static bool IsUnaryPrefixOperator(GlslTokenKind kind)
        {
            return kind is GlslTokenKind.Exclamation or GlslTokenKind.Tilde or GlslTokenKind.Minus or GlslTokenKind.Plus or GlslTokenKind.PlusPlus
                or GlslTokenKind.MinusMinus;
        }

        /// <summary>This never branches into a cast — core GLSL
        /// has no <c>(Type)operand</c> syntax at all, so a prefix operator always leads straight
        /// to another unary/postfix expression.
        ///
        /// Every recursive path through the expression grammar — parenthesized nesting, call/
        /// index-argument nesting, and this method's own chained-prefix-operator self-recursion —
        /// passes back through here on each nesting level, which makes this the single choke
        /// point for bounding total expression-parsing stack depth; see
        /// <see cref="MaxExpressionRecursionDepth"/>.</summary>
        private GlslNode ParseUnary()
        {
            if (_expressionDepth >= MaxExpressionRecursionDepth)
            {
                Diagnostics.Error(DiagnosticIds.RecursionLimitExceeded, Current.Span,
                    "Expression nesting too deep; parsing stopped to avoid a stack overflow.");
                return new ErrorNode(new TextSpan(Current.Span.Start, 0), "Expression nesting limit exceeded.");
            }

            _expressionDepth++;
            try
            {
                var start = Current.Span.Start;
                if (!IsUnaryPrefixOperator(Current.Kind)) return ParsePostfix();

                var op = Advance();
                var operand = ParseUnary(); // right-associative: !!x, --x, -(-x)
                return new UnaryExpressionNode(SpanFrom(start), op.Kind, operand, isPostfix: false);
            }
            finally
            {
                _expressionDepth--;
            }
        }

        private GlslNode ParsePostfix()
        {
            var start = Current.Span.Start;
            var expression = ParsePrimary();

            while (true)
            {
                if (Current.Kind == GlslTokenKind.OpenParen)
                {
                    expression = ParseInvocation(start, expression);
                }
                else if (Current.Kind == GlslTokenKind.OpenBracket)
                {
                    expression = ParseElementAccess(start, expression);
                }
                else if (Current.Kind == GlslTokenKind.Dot)
                {
                    Advance();
                    var nameToken = Expect(GlslTokenKind.Identifier, "member name");
                    expression = new MemberAccessExpressionNode(SpanFrom(start), expression, nameToken.Text);
                }
                else if (Current.Kind is GlslTokenKind.PlusPlus or GlslTokenKind.MinusMinus)
                {
                    var op = Advance();
                    expression = new UnaryExpressionNode(SpanFrom(start), op.Kind, expression, isPostfix: true);
                }
                else
                {
                    break;
                }
            }

            return expression;
        }

        private GlslNode ParseInvocation(int start, GlslNode callee)
        {
            Advance();
            var arguments = new List<GlslNode>();
            if (Current.Kind != GlslTokenKind.CloseParen)
            {
                while (true)
                {
                    var before = _index;
                    arguments.Add(ParseAssignment()); // args exclude the comma operator (GLSL has none anyway)
                    if (!Match(GlslTokenKind.Comma)) break;
                    if (_index == before) Advance();
                }
            }

            Expect(GlslTokenKind.CloseParen, "')'");
            return new InvocationExpressionNode(SpanFrom(start), callee, arguments);
        }

        private GlslNode ParseElementAccess(int start, GlslNode target)
        {
            Advance();
            var index = ParseExpression();
            Expect(GlslTokenKind.CloseBracket, "']'");
            return new ElementAccessExpressionNode(SpanFrom(start), target, index);
        }

        /// <summary>Whether <paramref name="token"/> could start a primary/unary expression — used
        /// by the statement dispatcher to tell an expression statement from garbage.</summary>
        private static bool CanStartExpression(Token token)
        {
            if (token.Kind is GlslTokenKind.Identifier or GlslTokenKind.IntegerLiteral or GlslTokenKind.FloatLiteral or GlslTokenKind.OpenParen)
            {
                return true;
            }

            if (IsUnaryPrefixOperator(token.Kind)) return true;
            return token.Kind == GlslTokenKind.Keyword && GlslKeywords.IsTypeKeyword(token.Text);
        }

        private GlslNode ParsePrimary()
        {
            var start = Current.Span.Start;

            if (Current.Kind is GlslTokenKind.IntegerLiteral or GlslTokenKind.FloatLiteral)
            {
                var token = Advance();
                return new LiteralExpressionNode(token.Span, token.Kind, token.Text, token.IntegerValue, token.FloatValue,
                    token.NumericSuffix, token.IsHex);
            }

            if (Current.Kind == GlslTokenKind.Identifier)
            {
                if (Current.Text is "true" or "false")
                {
                    var token = Advance();
                    return new LiteralExpressionNode(token.Span, token.Kind, token.Text, 0, 0, NumericLiteralSuffix.None, false);
                }

                var identifier = Advance();
                return new IdentifierExpressionNode(identifier.Span, identifier.Text);
            }

            // A built-in type keyword used bare is only ever a constructor-call callee, e.g. the
            // `vec4` in `vec4(1.0, 2.0, 3.0, 4.0)` — this is ALSO how GLSL spells an explicit type
            // conversion (there's no separate cast syntax), e.g. `float(intValue)`.
            if (Current.Kind == GlslTokenKind.Keyword && GlslKeywords.IsTypeKeyword(Current.Text))
            {
                var typeToken = Advance();
                return new IdentifierExpressionNode(typeToken.Span, typeToken.Text);
            }

            if (Current.Kind == GlslTokenKind.OpenParen) return ParseParenthesized(start);

            Diagnostics.Error(DiagnosticIds.ExpectedExpression, Current.Span, "Expected an expression but found '" + Current.Text + "'.");

            // Don't eat a boundary token the caller needs to see (')', ']', '}', ';', ',', ':', EOF);
            // otherwise consume exactly one poison token so callers always make forward progress.
            if (IsExpressionBoundary(Current)) return new ErrorNode(new TextSpan(Current.Span.Start, 0), "Missing expression.");
            var poison = Advance();
            return new ErrorNode(TextSpan.FromBounds(start, poison.Span.End), "Unexpected token in expression position.");
        }

        private static bool IsExpressionBoundary(Token token)
        {
            return token.Kind is GlslTokenKind.CloseParen or GlslTokenKind.CloseBracket or GlslTokenKind.CloseBrace or GlslTokenKind.Semicolon
                or GlslTokenKind.Comma or GlslTokenKind.Colon or GlslTokenKind.EndOfFile;
        }

        /// <summary>A parenthesized expression. There's no cast-vs-parenthesized-expression
        /// ambiguity to resolve here at all, since core GLSL has no C-style cast syntax.</summary>
        private GlslNode ParseParenthesized(int start)
        {
            Advance();
            var inner = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");
            return new ParenthesizedExpressionNode(SpanFrom(start), inner);
        }
    }
}
