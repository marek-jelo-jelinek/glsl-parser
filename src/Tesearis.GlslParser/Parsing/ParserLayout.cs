using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        /// <summary>Parses a <c>layout(id[, id = expr, ...])</c> qualifier list. No HLSL
        /// equivalent — unique to this GLSL grammar. Called with <see cref="Current"/> positioned
        /// on the <c>layout</c> keyword itself.</summary>
        private LayoutQualifierNode ParseLayoutQualifier()
        {
            var start = Current.Span.Start;
            Advance(); // 'layout'
            Expect(GlslTokenKind.OpenParen, "'('", DiagnosticIds.MalformedLayoutQualifier);

            var arguments = new List<LayoutQualifierArgumentNode>();
            if (Current.Kind != GlslTokenKind.CloseParen)
            {
                while (true)
                {
                    var before = _index;
                    arguments.Add(ParseLayoutQualifierArgument());
                    if (!Match(GlslTokenKind.Comma)) break;
                    if (_index == before) Advance();
                }
            }

            Expect(GlslTokenKind.CloseParen, "')'", DiagnosticIds.MalformedLayoutQualifier);
            return new LayoutQualifierNode(SpanFrom(start), arguments);
        }

        private LayoutQualifierArgumentNode ParseLayoutQualifierArgument()
        {
            var start = Current.Span.Start;

            if (Current.Kind != GlslTokenKind.Identifier && Current.Kind != GlslTokenKind.Keyword)
            {
                Diagnostics.Error(DiagnosticIds.MalformedLayoutQualifier, Current.Span,
                    "Expected a layout qualifier identifier but found '" + Current.Text + "'.");
                return new LayoutQualifierArgumentNode(SpanFrom(start), string.Empty, null);
            }

            var identifier = Advance().Text;

            GlslNode value = null;
            if (Match(GlslTokenKind.Equals))
            {
                value = ParseAssignment();
            }

            return new LayoutQualifierArgumentNode(SpanFrom(start), identifier, value);
        }
    }
}
