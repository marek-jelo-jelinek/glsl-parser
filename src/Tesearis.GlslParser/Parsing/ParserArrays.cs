using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private List<ArrayRankNode> ParseArrayRanks()
        {
            var ranks = new List<ArrayRankNode>();
            while (Current.Kind == GlslTokenKind.OpenBracket) ranks.Add(ParseArrayRank());
            return ranks;
        }

        private ArrayRankNode ParseArrayRank()
        {
            var start = Current.Span.Start;
            Advance();
            var hasContent = Current.Kind != GlslTokenKind.CloseBracket;
            int? constantSize = null;

            if (hasContent)
            {
                if (Current.Kind == GlslTokenKind.IntegerLiteral && Peek(1).Kind == GlslTokenKind.CloseBracket)
                {
                    constantSize = (int)Current.IntegerValue;
                    Advance();
                }
                else
                {
                    var depth = 1;
                    while (!AtEnd && depth > 0)
                    {
                        if (Current.Kind == GlslTokenKind.OpenBracket)
                        {
                            depth++;
                        }
                        else if (Current.Kind == GlslTokenKind.CloseBracket)
                        {
                            depth--;
                            if (depth == 0) break;
                        }

                        Advance();
                    }
                }
            }

            Expect(GlslTokenKind.CloseBracket, "']'", DiagnosticIds.MalformedArrayRank);
            return new ArrayRankNode(SpanFrom(start), hasContent, constantSize);
        }
    }
}
