using System.Collections.Generic;
using Tesearis.GlslParser.Lexing;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        /// <summary>Parses a run of storage/interpolation/memory/precision qualifier keywords
        /// (e.g. <c>in</c>, <c>uniform</c>, <c>flat</c>, <c>highp</c>) preceding a type name.
        /// Unlike HLSL's single "Modifier" category, GLSL's qualifiers and precision qualifiers
        /// are kept as separate keyword categories (see <see cref="GlslKeywordCategory"/>) since a
        /// few call sites care about the distinction — but both are accepted, in any order, here.</summary>
        private List<string> ParseQualifierList()
        {
            var qualifiers = new List<string>();
            while (Current.Kind == GlslTokenKind.Keyword && IsQualifierOrPrecisionKeyword(Current.Text))
            {
                qualifiers.Add(Current.Text);
                Advance();
            }

            return qualifiers;
        }
    }
}
