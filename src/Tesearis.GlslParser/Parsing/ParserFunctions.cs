using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private FunctionDeclarationNode ParseFunctionDeclaration(int start, TypeNameNode returnType, Token nameToken)
        {
            var parameters = ParseParameterList();
            var body = ParseFunctionBody();
            return new FunctionDeclarationNode(SpanFrom(start), returnType, nameToken.Text, parameters, body);
        }

        private List<GlslNode> ParseParameterList()
        {
            Expect(GlslTokenKind.OpenParen, "'('");
            var result = new List<GlslNode>();

            if (Current.Kind != GlslTokenKind.CloseParen)
            {
                // A single bare "void" parameter (e.g. "void main(void)") means "no parameters" —
                // normalize it away here rather than producing a spurious ParameterNode.
                if (IsKeyword("void") && Peek(1).Kind == GlslTokenKind.CloseParen)
                {
                    Advance();
                }
                else
                {
                    while (true)
                    {
                        var before = _index;
                        result.Add(ParseParameter());
                        if (!Match(GlslTokenKind.Comma)) break;
                        if (_index == before) Advance();
                    }
                }
            }

            if (AtEnd)
            {
                Diagnostics.Error(DiagnosticIds.UnterminatedParameterList, Current.Span, "Unterminated parameter list; expected ')'.");
            }
            else
            {
                Expect(GlslTokenKind.CloseParen, "')'");
            }

            return result;
        }

        private GlslNode ParseParameter()
        {
            var start = Current.Span.Start;
            var qualifiers = ParseQualifierList();

            if (!StartsTypeOrQualifier(Current))
            {
                Diagnostics.Error(DiagnosticIds.MalformedFunctionDeclaration, Current.Span, "Expected a parameter but found '" + Current.Text + "'.");

                // Narrower local skip than SkipToRecoveryPoint — ')' (not just ';'/'}'/decl-keyword) is the natural boundary for "give up on this one parameter" here.
                var depth = 0;
                while (!AtEnd)
                {
                    if (Current.Kind == GlslTokenKind.OpenParen)
                    {
                        depth++;
                    }
                    else if (Current.Kind == GlslTokenKind.CloseParen)
                    {
                        if (depth == 0) break;
                        depth--;
                    }
                    else if (depth == 0 && Current.Kind == GlslTokenKind.Comma)
                    {
                        break;
                    }

                    Advance();
                }

                return new ErrorNode(SpanFrom(start), "Unexpected token in parameter list.");
            }

            var type = ParseTypeName();
            var name = Current.Kind == GlslTokenKind.Identifier ? Advance().Text : string.Empty; // legal unnamed prototype parameter — no diagnostic
            var ranks = ParseArrayRanks();
            return new ParameterNode(SpanFrom(start), qualifiers, type, name, ranks, null);
        }

        private GlslNode ParseFunctionBody()
        {
            if (Current.Kind == GlslTokenKind.OpenBrace) return ParseBlock();
            if (Match(GlslTokenKind.Semicolon)) return null; // legitimate forward declaration/prototype
            Diagnostics.Error(DiagnosticIds.ExpectedToken, Current.Span, "Expected '{' or ';' but found '" + Current.Text + "'.");
            return null;
        }
    }
}