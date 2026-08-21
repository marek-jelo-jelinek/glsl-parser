using System;
using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        /// <summary>Parses <c>[layout(...)] qualifier(s) BlockName { members... } [instance[ranks]];</c>
        /// — called with <see cref="Parser.Current"/> positioned on the block name identifier, and
        /// <paramref name="qualifiers"/> already consumed by the caller (<see cref="Parser.ParseTopLevelDeclaration"/>,
        /// which is also where the "is this actually an interface block?" lookahead lives).</summary>
        private InterfaceBlockDeclarationNode ParseInterfaceBlockDeclaration(int start, LayoutQualifierNode layoutQualifier, List<string> qualifiers)
        {
            var blockName = Advance().Text; // identifier or keyword-shaped name — either is accepted here
            Expect(GlslTokenKind.OpenBrace, "'{'", DiagnosticIds.MalformedInterfaceBlock);

            var fields = new List<GlslNode>();
            while (!AtEnd && Current.Kind != GlslTokenKind.CloseBrace)
            {
                var before = _index;
                var member = ParseInterfaceBlockMember();
                if (member != null) fields.Add(member);
                if (_index == before) Advance();
            }

            var isMissingBody = false;
            if (AtEnd)
            {
                Diagnostics.Error(DiagnosticIds.UnterminatedInterfaceBlock, Current.Span, "Unterminated interface block body; expected '}'.");
                isMissingBody = true;
            }
            else
            {
                Advance();
            }

            string instanceName = null;
            var instanceRanks = new List<ArrayRankNode>();
            if (Current.Kind == GlslTokenKind.Identifier)
            {
                instanceName = Advance().Text;
                instanceRanks = ParseArrayRanks();
            }

            Expect(GlslTokenKind.Semicolon, "';'", DiagnosticIds.MalformedInterfaceBlock);
            return new InterfaceBlockDeclarationNode(SpanFrom(start), qualifiers, layoutQualifier, blockName, fields, isMissingBody,
                instanceName, instanceRanks);
        }

        private GlslNode ParseInterfaceBlockMember()
        {
            if (IsKeyword("layout") || StartsTypeOrQualifier(Current))
            {
                var start = Current.Span.Start;
                _ = IsKeyword("layout")
                    ? ParseLayoutQualifier()
                    : null;
                var qualifiers = ParseQualifierList();
                var type = ParseTypeName();
                var nameToken = Expect(GlslTokenKind.Identifier, "field name");
                var declarators = ParseDeclaratorList(nameToken);
                return new InterfaceBlockFieldNode(SpanFrom(start), qualifiers, type, declarators);
            }

            Diagnostics.Error(DiagnosticIds.ExpectedDeclaration, Current.Span, "Expected an interface block field but found '" + Current.Text + "'.");
            return new ErrorNode(SkipToRecoveryPoint(), "Unexpected token in interface block body.");
        }
    }
}