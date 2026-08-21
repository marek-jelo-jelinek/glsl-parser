using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Syntax;

namespace Tesearis.GlslParser.Parsing
{
    public partial class Parser
    {
        private BlockStatementNode ParseBlock()
        {
            var start = Current.Span.Start;
            Advance();

            var statements = new List<GlslNode>();
            while (!AtEnd && Current.Kind != GlslTokenKind.CloseBrace)
            {
                var before = _index;
                statements.Add(ParseStatement());
                if (_index == before) Advance();
            }

            if (AtEnd)
            {
                Diagnostics.Error(DiagnosticIds.UnterminatedBlock, Current.Span, "Unterminated block; expected '}'.");
            }
            else
            {
                Advance();
            }

            return new BlockStatementNode(SpanFrom(start), statements);
        }

        /// <summary>Entry point for every statement parse; guards <see cref="ParseStatementCore"/>
        /// with a recursion-depth check so deeply nested blocks/control-flow bodies (braced or
        /// not) can't overflow the stack — see <see cref="MaxRecursionDepth"/>.</summary>
        private GlslNode ParseStatement()
        {
            if (_statementDepth >= MaxRecursionDepth)
            {
                Diagnostics.Error(DiagnosticIds.RecursionLimitExceeded, Current.Span,
                    "Statement nesting too deep; parsing stopped to avoid a stack overflow.");
                return new ErrorNode(SkipToStatementRecoveryPoint(), "Statement nesting limit exceeded.");
            }

            _statementDepth++;
            try
            {
                return ParseStatementCore();
            }
            finally
            {
                _statementDepth--;
            }
        }

        private GlslNode ParseStatementCore()
        {
            switch (Current.Kind)
            {
                case GlslTokenKind.OpenBrace:
                    return ParseBlock();
                case GlslTokenKind.Semicolon:
                    return new EmptyStatementNode(Advance().Span);
                case GlslTokenKind.Keyword when Current.Text == "if":
                    return ParseIfStatement();
                case GlslTokenKind.Keyword when Current.Text == "for":
                    return ParseForStatement();
                case GlslTokenKind.Keyword when Current.Text == "while":
                    return ParseWhileStatement();
                case GlslTokenKind.Keyword when Current.Text == "do":
                    return ParseDoStatement();
                case GlslTokenKind.Keyword when Current.Text == "switch":
                    return ParseSwitchStatement();
                case GlslTokenKind.Keyword when Current.Text == "return":
                    return ParseReturnStatement();
                case GlslTokenKind.Keyword when Current.Text == "discard":
                    return ParseDiscardStatement();
                case GlslTokenKind.Keyword when Current.Text == "break":
                    return ParseBreakStatement();
                case GlslTokenKind.Keyword when Current.Text == "continue":
                    return ParseContinueStatement();
            }

            if (StartsTypeOrQualifier(Current) && LooksLikeLocalDeclaration()) return ParseDeclarationStatement();
            if (CanStartExpression(Current)) return ParseExpressionStatement();

            Diagnostics.Error(DiagnosticIds.ExpectedStatement, Current.Span, "Expected a statement but found '" + Current.Text + "'.");
            return new ErrorNode(SkipToStatementRecoveryPoint(), "Unexpected token in statement position.");
        }

        /// <summary> Disambiguate a local declaration (<c>Type name = ...;</c>) from an expression statement whose leading token also looks type-shaped, e.g. a constructor call
        /// <c>vec4(1.0,2.0,3.0,4.0);</c> or a plain call <c>foo();</c>. Non-consuming lookahead: skip qualifiers, the type-candidate token, and check whether an identifier
        /// follows — that pattern is unique to a declaration. GLSL types are never templated, so there's no <c>&lt;...&gt;</c> skip needed.</summary>
        private bool LooksLikeLocalDeclaration()
        {
            var offset = 0;
            while (Peek(offset).Kind == GlslTokenKind.Keyword && IsQualifierOrPrecisionKeyword(Peek(offset).Text)) offset++;

            var typeToken = Peek(offset);
            if (typeToken.Kind != GlslTokenKind.Keyword && typeToken.Kind != GlslTokenKind.Identifier) return false;
            offset++;

            return Peek(offset).Kind == GlslTokenKind.Identifier;
        }

        private DeclarationStatementNode ParseDeclarationStatement()
        {
            var start = Current.Span.Start;
            var qualifiers = ParseQualifierList();
            var type = ParseTypeName();
            var nameToken = Expect(GlslTokenKind.Identifier, "variable name");
            var declarators = ParseDeclaratorList(nameToken);
            return new DeclarationStatementNode(SpanFrom(start), qualifiers, type, declarators);
        }

        private ExpressionStatementNode ParseExpressionStatement()
        {
            var start = Current.Span.Start;
            var expression = ParseExpression();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new ExpressionStatementNode(SpanFrom(start), expression);
        }

        private IfStatementNode ParseIfStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.OpenParen, "'('");
            var condition = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");
            var thenStatement = ParseStatement();

            GlslNode elseStatement = null;
            if (IsKeyword("else"))
            {
                Advance();
                elseStatement = ParseStatement();
            }

            return new IfStatementNode(SpanFrom(start), condition, thenStatement, elseStatement);
        }

        private ForStatementNode ParseForStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.OpenParen, "'('");

            GlslNode initializer = null;
            if (Current.Kind != GlslTokenKind.Semicolon)
            {
                initializer = StartsTypeOrQualifier(Current) && LooksLikeLocalDeclaration()
                    ? ParseDeclarationStatement()
                    : ParseExpressionStatement();
            }
            else
            {
                Advance(); // bare ';' — no initializer
            }

            GlslNode condition = null;
            if (Current.Kind != GlslTokenKind.Semicolon) condition = ParseExpression();
            Expect(GlslTokenKind.Semicolon, "';'");

            GlslNode incrementor = null;
            if (Current.Kind != GlslTokenKind.CloseParen) incrementor = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");

            var body = ParseStatement();
            return new ForStatementNode(SpanFrom(start), initializer, condition, incrementor, body);
        }

        private WhileStatementNode ParseWhileStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.OpenParen, "'('");
            var condition = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");
            var body = ParseStatement();
            return new WhileStatementNode(SpanFrom(start), condition, body);
        }

        private DoStatementNode ParseDoStatement()
        {
            var start = Current.Span.Start;
            Advance();
            var body = ParseStatement();

            if (IsKeyword("while"))
            {
                Advance();
            }
            else
            {
                Diagnostics.Error(DiagnosticIds.ExpectedToken, Current.Span, "Expected 'while' but found '" + Current.Text + "'.");
            }

            Expect(GlslTokenKind.OpenParen, "'('");
            var condition = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");
            Expect(GlslTokenKind.Semicolon, "';'");
            return new DoStatementNode(SpanFrom(start), body, condition);
        }

        private SwitchStatementNode ParseSwitchStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.OpenParen, "'('");
            var expression = ParseExpression();
            Expect(GlslTokenKind.CloseParen, "')'");

            var sections = new List<GlslNode>();
            if (Current.Kind == GlslTokenKind.OpenBrace)
            {
                Advance();
                while (!AtEnd && Current.Kind != GlslTokenKind.CloseBrace)
                {
                    var before = _index;
                    sections.Add(ParseSwitchSection());
                    if (_index == before) Advance();
                }

                if (AtEnd)
                {
                    Diagnostics.Error(DiagnosticIds.UnterminatedBlock, Current.Span, "Unterminated switch body; expected '}'.");
                }
                else
                {
                    Advance();
                }
            }
            else
            {
                Diagnostics.Error(DiagnosticIds.ExpectedToken, Current.Span, "Expected '{' but found '" + Current.Text + "'.");
            }

            return new SwitchStatementNode(SpanFrom(start), expression, sections);
        }

        private GlslNode ParseSwitchSection()
        {
            if (!IsKeyword("case") && !IsKeyword("default"))
            {
                Diagnostics.Error(DiagnosticIds.MalformedSwitchLabel, Current.Span, "Expected 'case' or 'default' but found '" + Current.Text + "'.");
                return new ErrorNode(SkipToStatementRecoveryPoint(), "Unexpected token in switch body.");
            }

            var start = Current.Span.Start;
            var labels = new List<SwitchLabelNode> { ParseSwitchLabel() };
            while (IsKeyword("case") || IsKeyword("default")) labels.Add(ParseSwitchLabel());

            var statements = new List<GlslNode>();
            while (!AtEnd && Current.Kind != GlslTokenKind.CloseBrace && !IsKeyword("case") && !IsKeyword("default"))
            {
                var before = _index;
                statements.Add(ParseStatement());
                if (_index == before) Advance();
            }

            return new SwitchSectionNode(SpanFrom(start), labels, statements);
        }

        private SwitchLabelNode ParseSwitchLabel()
        {
            var start = Current.Span.Start;
            if (IsKeyword("default"))
            {
                Advance();
                Expect(GlslTokenKind.Colon, "':'", DiagnosticIds.MalformedSwitchLabel);
                return new SwitchLabelNode(SpanFrom(start), null, true);
            }

            Advance();
            var value = ParseExpression();
            Expect(GlslTokenKind.Colon, "':'", DiagnosticIds.MalformedSwitchLabel);
            return new SwitchLabelNode(SpanFrom(start), value, false);
        }

        private ReturnStatementNode ParseReturnStatement()
        {
            var start = Current.Span.Start;
            Advance();
            GlslNode expression = null;
            if (Current.Kind != GlslTokenKind.Semicolon) expression = ParseExpression();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new ReturnStatementNode(SpanFrom(start), expression);
        }

        private DiscardStatementNode ParseDiscardStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new DiscardStatementNode(SpanFrom(start));
        }

        private BreakStatementNode ParseBreakStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new BreakStatementNode(SpanFrom(start));
        }

        private ContinueStatementNode ParseContinueStatement()
        {
            var start = Current.Span.Start;
            Advance();
            Expect(GlslTokenKind.Semicolon, "';'");
            return new ContinueStatementNode(SpanFrom(start));
        }
    }
}