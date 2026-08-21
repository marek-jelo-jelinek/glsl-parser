using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        /// <summary>Parses a bare type name. There's no type-argument-list handling at all —
        /// core GLSL has no templated/generic type syntax (a following <c>&lt;</c> is always the
        /// less-than operator, never ambiguous).</summary>
        private TypeNameNode ParseTypeName()
        {
            var start = Current.Span.Start;
            string name;
            GlslKeywordCategory category;

            if (Current.Kind == GlslTokenKind.Keyword)
            {
                GlslKeywords.TryGetCanonical(Current.Text, out name, out category);
                Advance();
            }
            else if (Current.Kind == GlslTokenKind.Identifier)
            {
                name = Current.Text;
                category = GlslKeywordCategory.None;
                Advance();
            }
            else
            {
                Diagnostics.Error(DiagnosticIds.MissingTypeName, Current.Span, "Expected a type name but found '" + Current.Text + "'.");
                name = string.Empty;
                category = GlslKeywordCategory.None;
            }

            return new TypeNameNode(SpanFrom(start), name, category);
        }
    }
}
