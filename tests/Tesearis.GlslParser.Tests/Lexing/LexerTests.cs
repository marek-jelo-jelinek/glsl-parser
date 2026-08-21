using System;
using System.Collections.Generic;
using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Lexing
{
    [TestFixture]
    public class LexerTests
    {
        private static Token[] Lex(string text)
        {
            var source = new SourceText(text, "test.glsl");
            var lexer = new Lexer(source, new DiagnosticSink(source));
            return lexer.Tokenize().ToArray();
        }

        private static Token[] LexWithSource(string text, out SourceText source)
        {
            source = new SourceText(text, "test.glsl");
            var lexer = new Lexer(source, new DiagnosticSink(source));
            return lexer.Tokenize().ToArray();
        }

        private static Token[] LexWithDiagnostics(string text, out DiagnosticSink diagnostics)
        {
            var source = new SourceText(text, "test.glsl");
            diagnostics = new DiagnosticSink(source);
            var lexer = new Lexer(source, diagnostics);
            return lexer.Tokenize().ToArray();
        }

        private static Token[] LexWithBaseOffset(string text, int baseOffset, out SourceText source, out DiagnosticSink diagnostics)
        {
            source = new SourceText(text, "test.glsl", baseOffset);
            diagnostics = new DiagnosticSink(source);
            var lexer = new Lexer(source, diagnostics);
            return lexer.Tokenize().ToArray();
        }

        private static IEnumerable<string> SystematicTypeKeywords()
        {
            foreach (var prefix in new[] { "", "i", "u", "b" })
                for (var n = 2; n <= 4; n++)
                    yield return prefix + "vec" + n;

            for (var r = 2; r <= 4; r++)
                for (var c = 2; c <= 4; c++)
                    yield return "mat" + r + "x" + c;
        }

        private static readonly string[] OtherKeywords =
        {
            "void", "bool", "int", "uint", "float",
            "sampler2D", "samplerCube", "sampler2DArray",
            "image2D", "struct", "precision", "layout",
            "if", "else", "for", "while", "do", "switch", "case", "default", "break", "continue", "return",
            "discard",
            "attribute", "varying", "in", "out", "inout", "uniform", "const", "highp", "mediump", "lowp"
        };

        private static IEnumerable<string> AllKeywords()
        {
            return SystematicTypeKeywords().Concat(OtherKeywords);
        }

        [TestCaseSource(nameof(AllKeywords))]
        public void LexesKeywordsAsKeywordTokenWithExpectedText(string text)
        {
            var tokens = Lex(text);
            Assert.AreEqual(GlslTokenKind.Keyword, tokens[0].Kind);
            Assert.AreEqual(text, tokens[0].Text);
            Assert.AreEqual(GlslTokenKind.EndOfFile, tokens[1].Kind);
        }

        [TestCase("_foo")]
        [TestCase("foo123")]
        [TestCase("_1")]
        [TestCase("mixedCase")]
        [TestCase("x")]
        public void LexesIdentifiers(string text)
        {
            var tokens = Lex(text);
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[0].Kind);
            Assert.AreEqual(text, tokens[0].Text);
        }

        [TestCase("0", false, 0ul, NumericLiteralSuffix.None)]
        [TestCase("123", false, 123ul, NumericLiteralSuffix.None)]
        [TestCase("123u", false, 123ul, NumericLiteralSuffix.Unsigned)]
        [TestCase("123U", false, 123ul, NumericLiteralSuffix.Unsigned)]
        [TestCase("0x1F", true, 31ul, NumericLiteralSuffix.None)]
        [TestCase("0X1f", true, 31ul, NumericLiteralSuffix.None)]
        [TestCase("0xFFu", true, 255ul, NumericLiteralSuffix.Unsigned)]
        public void LexesIntegerLiterals(string text, bool isHex, ulong expectedValue, NumericLiteralSuffix suffix)
        {
            var tokens = Lex(text);
            Assert.AreEqual(GlslTokenKind.IntegerLiteral, tokens[0].Kind);
            Assert.AreEqual(isHex, tokens[0].IsHex);
            Assert.AreEqual(expectedValue, tokens[0].IntegerValue);
            Assert.AreEqual(suffix, tokens[0].NumericSuffix);
            Assert.AreEqual(text, tokens[0].Text);
        }

        [TestCase("1.5", 1.5)]
        [TestCase("1.", 1.0)]
        [TestCase(".5", 0.5)]
        [TestCase("1e3", 1000.0)]
        [TestCase("1E-3", 0.001)]
        [TestCase("1.5e+2", 150.0)]
        public void LexesFloatLiterals(string text, double expectedValue)
        {
            var tokens = Lex(text);
            Assert.AreEqual(GlslTokenKind.FloatLiteral, tokens[0].Kind);
            Assert.AreEqual(expectedValue, tokens[0].FloatValue, 1e-9);
            Assert.AreEqual(text, tokens[0].Text);
        }

        [Test]
        public void TrailingFSuffixOnFloatLiteralIsASeparateIdentifierToken()
        {
            // Unlike HLSL/C, core GLSL float literals carry no suffix — "1.0f" (a common
            // HLSL-porting mistake) must lex as FloatLiteral("1.0") + Identifier("f").
            var tokens = Lex("1.0f");
            Assert.AreEqual(GlslTokenKind.FloatLiteral, tokens[0].Kind);
            Assert.AreEqual("1.0", tokens[0].Text);
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[1].Kind);
            Assert.AreEqual("f", tokens[1].Text);
        }

        [Test]
        public void MinusIsNeverFoldedIntoFollowingNumericLiteral()
        {
            var tokens = Lex("-5");
            Assert.AreEqual(3, tokens.Length); // Minus, IntegerLiteral, EOF
            Assert.AreEqual(GlslTokenKind.Minus, tokens[0].Kind);
            Assert.AreEqual(GlslTokenKind.IntegerLiteral, tokens[1].Kind);
            Assert.AreEqual(5ul, tokens[1].IntegerValue);
        }

        [Test]
        public void UnterminatedBlockCommentReportsWarningAndDoesNotThrow()
        {
            Token[] tokens = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => tokens = LexWithDiagnostics("/* unterminated", out sink));

            Assert.AreEqual(GlslTokenKind.EndOfFile, tokens[0].Kind);
            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticSeverity.Warning, sink.Diagnostics[0].Severity);
            Assert.AreEqual(DiagnosticIds.UnterminatedBlockComment, sink.Diagnostics[0].Id);
        }

        [TestCase("{", GlslTokenKind.OpenBrace)]
        [TestCase("}", GlslTokenKind.CloseBrace)]
        [TestCase("(", GlslTokenKind.OpenParen)]
        [TestCase(")", GlslTokenKind.CloseParen)]
        [TestCase("[", GlslTokenKind.OpenBracket)]
        [TestCase("]", GlslTokenKind.CloseBracket)]
        [TestCase(";", GlslTokenKind.Semicolon)]
        [TestCase(",", GlslTokenKind.Comma)]
        [TestCase(".", GlslTokenKind.Dot)]
        [TestCase("?", GlslTokenKind.Question)]
        [TestCase(":", GlslTokenKind.Colon)]
        [TestCase("~", GlslTokenKind.Tilde)]
        [TestCase("=", GlslTokenKind.Equals)]
        [TestCase("==", GlslTokenKind.EqualsEquals)]
        [TestCase("!", GlslTokenKind.Exclamation)]
        [TestCase("!=", GlslTokenKind.ExclamationEquals)]
        [TestCase("+", GlslTokenKind.Plus)]
        [TestCase("++", GlslTokenKind.PlusPlus)]
        [TestCase("+=", GlslTokenKind.PlusEquals)]
        [TestCase("-", GlslTokenKind.Minus)]
        [TestCase("--", GlslTokenKind.MinusMinus)]
        [TestCase("-=", GlslTokenKind.MinusEquals)]
        [TestCase("*", GlslTokenKind.Star)]
        [TestCase("*=", GlslTokenKind.StarEquals)]
        [TestCase("/", GlslTokenKind.Slash)]
        [TestCase("/=", GlslTokenKind.SlashEquals)]
        [TestCase("%", GlslTokenKind.Percent)]
        [TestCase("%=", GlslTokenKind.PercentEquals)]
        [TestCase("&", GlslTokenKind.Ampersand)]
        [TestCase("&&", GlslTokenKind.AmpersandAmpersand)]
        [TestCase("&=", GlslTokenKind.AmpersandEquals)]
        [TestCase("|", GlslTokenKind.Pipe)]
        [TestCase("||", GlslTokenKind.PipePipe)]
        [TestCase("|=", GlslTokenKind.PipeEquals)]
        [TestCase("^", GlslTokenKind.Caret)]
        [TestCase("^=", GlslTokenKind.CaretEquals)]
        [TestCase("<", GlslTokenKind.LessThan)]
        [TestCase("<=", GlslTokenKind.LessThanEquals)]
        [TestCase("<<", GlslTokenKind.LessThanLessThan)]
        [TestCase("<<=", GlslTokenKind.LessThanLessThanEquals)]
        [TestCase(">", GlslTokenKind.GreaterThan)]
        [TestCase(">=", GlslTokenKind.GreaterThanEquals)]
        [TestCase(">>", GlslTokenKind.GreaterThanGreaterThan)]
        [TestCase(">>=", GlslTokenKind.GreaterThanGreaterThanEquals)]
        [TestCase("#", GlslTokenKind.Hash)]
        [TestCase("##", GlslTokenKind.HashHash)]
        public void LexesPunctuationAsSingleLongestMatchToken(string text, GlslTokenKind expectedKind)
        {
            var tokens = Lex(text);
            Assert.AreEqual(2, tokens.Length, "expected exactly one non-EOF token");
            Assert.AreEqual(expectedKind, tokens[0].Kind);
            Assert.AreEqual(text, tokens[0].Text);
            Assert.AreEqual(GlslTokenKind.EndOfFile, tokens[1].Kind);
        }

        [Test]
        public void LineCommentProducesNoTokens()
        {
            var tokens = Lex("// comment\nfoo");
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[0].Kind);
            Assert.AreEqual("foo", tokens[0].Text);
            Assert.AreEqual(2, tokens[0].Line);
        }

        [TestCase("a\\\nb")]
        [TestCase("a\\\r\nb")]
        [TestCase("a\\\rb")]
        public void BackslashNewlineSplicesTwoIdentifiersApart(string text)
        {
            Token[] tokens = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => tokens = LexWithDiagnostics(text, out sink));

            Assert.AreEqual(GlslTokenKind.Identifier, tokens[0].Kind);
            Assert.AreEqual("a", tokens[0].Text);
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[1].Kind);
            Assert.AreEqual("b", tokens[1].Text);
            Assert.IsFalse(tokens[1].IsAtStartOfLine);
            Assert.AreEqual(0, sink.Diagnostics.Count);
        }

        [TestCase("@")]
        [TestCase("$")]
        [TestCase("`")]
        public void UnrecognizedCharacterProducesUnknownTokenAndErrorButDoesNotThrow(string text)
        {
            Token[] tokens = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => tokens = LexWithDiagnostics(text, out sink));

            Assert.AreEqual(GlslTokenKind.Unknown, tokens[0].Kind);
            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticSeverity.Error, sink.Diagnostics[0].Severity);
            Assert.AreEqual(DiagnosticIds.UnrecognizedCharacter, sink.Diagnostics[0].Id);
        }

        [Test]
        public void GarbageSoupNeverThrows()
        {
            Assert.DoesNotThrow(() => Lex("@#$%^&*()_+ vec4 \"unterminated \n /* also unterminated"));
        }

        [Test]
        public void TokenizeAlwaysEndsWithEmptyEndOfFileToken()
        {
            var tokens = Lex("vec4 x;");
            var eof = tokens[^1];
            Assert.AreEqual(GlslTokenKind.EndOfFile, eof.Kind);
            Assert.IsTrue(eof.Span.IsEmpty);
        }

        [Test]
        public void TokenTextRoundTripsThroughSourceTextGetText()
        {
            var tokens = LexWithSource("vec4 _Color = vec4(1.0,0.0,0.0,1.0); // comment\nstruct S { float x; };", out var source);
            foreach (var token in tokens)
            {
                if (token.Kind == GlslTokenKind.EndOfFile) continue;
                Assert.AreEqual(source.GetText(token.Span), token.Text, "token " + token);
            }
        }

        [Test]
        public void PunctuationTokensShareACachedInstanceAcrossIndependentLexRuns()
        {
            var a = Lex("{")[0];
            var b = Lex("{")[0];
            Assert.AreSame(a.Text, b.Text);
        }

        [Test]
        public void KeywordTokensShareACachedInstanceAcrossIndependentLexRuns()
        {
            var a = Lex("vec4")[0];
            var b = Lex("vec4")[0];
            Assert.AreSame(a.Text, b.Text);
        }

        [Test]
        public void BaseOffsetShiftsTokenSpansAndDiagnosticPositions()
        {
            var tokens = LexWithBaseOffset("vec4 @", 100, out var source, out var diagnostics);

            Assert.AreEqual(100, tokens[0].Span.Start); // "vec4"
            Assert.AreEqual("vec4", source.GetText(tokens[0].Span));

            Assert.AreEqual(1, diagnostics.Diagnostics.Count);
            Assert.AreEqual(105, diagnostics.Diagnostics[0].Span.Start); // '@' is at local index 5
            Assert.AreEqual(new LinePosition(1, 6), diagnostics.Diagnostics[0].Position);
        }

        [Test]
        public void ConstructorThrowsOnNullSource()
        {
            Assert.Throws<ArgumentNullException>(() => new Lexer(null, null));
        }

        [Test]
        public void EsOneDotZeroVertexShaderSnippetTokenizesCleanly()
        {
            const string snippet = @"attribute vec4 a_position;
attribute vec2 a_texcoord;
varying vec2 v_texcoord;
uniform mat4 u_mvp;

void main()
{
    gl_Position = u_mvp * a_position;
    v_texcoord = a_texcoord;
}";

            var tokens = LexWithDiagnostics(snippet, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.IsFalse(tokens.Any(t => t.Kind == GlslTokenKind.Unknown));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "attribute"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "varying"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "mat4"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == "gl_Position"));
        }

        [Test]
        public void EsThreeDotZeroFragmentShaderSnippetTokenizesCleanly()
        {
            const string snippet = @"#version 300 es
precision mediump float;

layout(location = 0) out vec4 fragColor;
in vec2 v_texcoord;
uniform sampler2D u_tex;

void main()
{
    fragColor = texture(u_tex, v_texcoord);
}";

            var tokens = LexWithDiagnostics(snippet, out var diagnostics);

            Assert.IsFalse(tokens.Any(t => t.Kind == GlslTokenKind.Unknown));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "precision"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "mediump"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "layout"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "sampler2D"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == "texture"));

            // "#version 300 es" is lexed as raw tokens here — the Preprocessing layer interprets it.
            var hashIndex = Array.FindIndex(tokens, t => t.Kind == GlslTokenKind.Hash);
            Assert.AreEqual(0, hashIndex);
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[hashIndex + 1].Kind);
            Assert.AreEqual("version", tokens[hashIndex + 1].Text);
        }

        [Test]
        public void UniformInterfaceBlockWithLayoutQualifierTokenizesCleanly()
        {
            const string snippet = @"layout(std140, binding = 0) uniform PerFrame
{
    mat4 u_viewProj;
    vec3 u_cameraPos;
} perFrame;";

            var tokens = LexWithDiagnostics(snippet, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.IsFalse(tokens.Any(t => t.Kind == GlslTokenKind.Unknown));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == "std140"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == "binding"));
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "uniform"));
        }
    }
}
