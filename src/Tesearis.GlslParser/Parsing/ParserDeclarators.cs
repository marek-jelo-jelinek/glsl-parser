using System.Collections.Generic;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private List<VariableDeclaratorNode> ParseDeclaratorList(Token firstNameToken)
        {
            var declarators = new List<VariableDeclaratorNode> { ParseDeclaratorTail(firstNameToken) };
            while (Match(GlslTokenKind.Comma))
            {
                var before = _index;
                var nameToken = Expect(GlslTokenKind.Identifier, "variable name");
                declarators.Add(ParseDeclaratorTail(nameToken));
                if (_index == before) break;
            }

            Expect(GlslTokenKind.Semicolon, "';'");
            return declarators;
        }

        /// <summary>Unlike HLSL's counterpart, there's no semantic/register/packoffset clause to
        /// parse here — GLSL declarators are just a name, optional array ranks, and an optional
        /// initializer.</summary>
        private VariableDeclaratorNode ParseDeclaratorTail(Token nameToken)
        {
            var start = nameToken.Span.Start;
            var ranks = ParseArrayRanks();
            var initializer = TryParseInitializerExpression();
            return new VariableDeclaratorNode(SpanFrom(start), nameToken.Text, ranks, initializer);
        }
    }
}
