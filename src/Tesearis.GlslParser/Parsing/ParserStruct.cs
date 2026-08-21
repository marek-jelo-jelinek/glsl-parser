using System;
using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private StructDeclarationNode ParseStructDeclaration(int start)
        {
            Advance();
            var nameToken = Expect(GlslTokenKind.Identifier, "struct name", DiagnosticIds.MalformedStructDeclaration);

            if (Current.Kind != GlslTokenKind.OpenBrace)
            {
                Diagnostics.Error(DiagnosticIds.ExpectedToken, Current.Span, "Expected '{' but found '" + Current.Text + "'.");
                return new StructDeclarationNode(SpanFrom(start), nameToken.Text, Array.Empty<GlslNode>(), true);
            }

            Advance();
            var fields = new List<GlslNode>();
            while (!AtEnd && Current.Kind != GlslTokenKind.CloseBrace)
            {
                var before = _index;
                var member = ParseStructMember();
                if (member != null) fields.Add(member);
                if (_index == before) Advance();
            }

            if (AtEnd)
            {
                Diagnostics.Error(DiagnosticIds.UnterminatedStruct, Current.Span, "Unterminated struct body; expected '}'.");
            }
            else
            {
                Advance();
            }

            // A struct declaration also serves as a variable declarator list in GLSL (e.g.
            // "struct S { ... } s1, s2;"), same as a plain type — handle that here rather than
            // silently discarding a following identifier.
            var trailingName = Current.Kind == GlslTokenKind.Identifier ? Advance() : (Token?)null;
            if (trailingName != null)
            {
                ParseDeclaratorList(trailingName.Value);
            }
            else
            {
                Match(GlslTokenKind.Semicolon); // trailing ';' tolerated leniently, no diagnostic if absent
            }

            return new StructDeclarationNode(SpanFrom(start), nameToken.Text, fields, false);
        }

        private GlslNode ParseStructMember()
        {
            if (StartsTypeOrQualifier(Current))
            {
                var start = Current.Span.Start;
                var type = ParseTypeName();
                var nameToken = Expect(GlslTokenKind.Identifier, "field name");
                var declarators = ParseDeclaratorList(nameToken);
                return new StructFieldNode(SpanFrom(start), type, declarators);
            }

            Diagnostics.Error(DiagnosticIds.ExpectedDeclaration, Current.Span, "Expected a struct field but found '" + Current.Text + "'.");
            return new ErrorNode(SkipToRecoveryPoint(), "Unexpected token in struct body.");
        }
    }
}
