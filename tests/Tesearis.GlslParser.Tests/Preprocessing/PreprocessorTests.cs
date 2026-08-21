using System;
using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>End-to-end integration tests over the public <see cref="Preprocessor"/> entry
    /// point, proving the <see cref="SourceText.BaseOffset"/> seam survives macro expansion/
    /// conditional exclusion.</summary>
    [TestFixture]
    public class PreprocessorTests
    {
        private static Token[] Preprocess(string text)
        {
            var source = new SourceText(text, "test.glsl");
            var tokens = new Lexer(source, new DiagnosticSink(source)).Tokenize();
            return new Preprocessor(source, new DiagnosticSink(source)).Process(tokens).ToArray();
        }

        private static Token[] PreprocessWithDiagnostics(string text, out DiagnosticSink diagnostics)
        {
            var source = new SourceText(text, "test.glsl");
            diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            return new Preprocessor(source, diagnostics).Process(tokens).ToArray();
        }

        private static bool HasIdentifier(Token[] tokens, string name)
        {
            return tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == name);
        }

        [Test]
        public void ObjectLikeDefineAndUndefRoundTrip()
        {
            var tokens = Preprocess("#define WIDTH 1920\nWIDTH\n#undef WIDTH\nWIDTH");

            Assert.AreEqual(GlslTokenKind.IntegerLiteral, tokens[0].Kind);
            Assert.AreEqual(1920ul, tokens[0].IntegerValue);
            Assert.AreEqual(GlslTokenKind.Identifier, tokens[1].Kind);
            Assert.AreEqual("WIDTH", tokens[1].Text);
        }

        [Test]
        public void FunctionLikeMacroUsedInsideAnExpression()
        {
            var tokens = Preprocess("#define MAX(a, b) ((a) > (b) ? (a) : (b))\nfloat x = MAX(1, 2);");
            var expected = Preprocess("float x = ((1) > (2) ? (1) : (2));");

            Assert.AreEqual(expected.Length, tokens.Length);
            for (var i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i].Kind, tokens[i].Kind, "token " + i);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GlEsFeatureGatingSelectsExpectedBranch(bool defineGlEs)
        {
            var text = (defineGlEs ? "#define GL_ES\n" : "") +
                       "#ifdef GL_ES\n" +
                       "MOBILE_PATH\n" +
                       "#else\n" +
                       "DESKTOP_PATH\n" +
                       "#endif";

            var tokens = Preprocess(text);

            Assert.AreEqual(defineGlEs, HasIdentifier(tokens, "MOBILE_PATH"));
            Assert.AreEqual(!defineGlEs, HasIdentifier(tokens, "DESKTOP_PATH"));
        }

        [Test]
        public void NestedConditionalsCombineWithMacroExpansionInsideLiveBranch()
        {
            var tokens = Preprocess(
                "#define VALUE 42\n" +
                "#if 1\n" +
                "#if 1\n" +
                "VALUE\n" +
                "#endif\n" +
                "#endif");

            Assert.AreEqual(GlslTokenKind.IntegerLiteral, tokens[0].Kind);
            Assert.AreEqual(42ul, tokens[0].IntegerValue);
        }

        [Test]
        public void MalformedMacroDefinitionReportsDiagnosticWithoutThrowing()
        {
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => PreprocessWithDiagnostics("#define\nfoo", out sink));

            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticIds.MalformedMacroDefinition, sink.Diagnostics[0].Id);
            Assert.AreEqual(DiagnosticSeverity.Error, sink.Diagnostics[0].Severity);
        }

        [Test]
        public void BaseOffsetSurvivesMacroExpansionAndConditionalExclusion()
        {
            const int baseOffset = 500;
            var body = "#define VALUE 7\n#if 1\nVALUE\n#else\nDEAD\n#endif\n@";
            var source = new SourceText(body, "Shader.shader", baseOffset);
            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var result = new Preprocessor(source, diagnostics).Process(tokens);

            foreach (var token in result)
            {
                if (token.Kind == GlslTokenKind.EndOfFile) continue;
                Assert.GreaterOrEqual(token.Span.Start, baseOffset, "token " + token + " should carry an absolute span");
            }

            Assert.AreEqual(1, diagnostics.Diagnostics.Count); // the trailing '@' is unrecognized
            Assert.GreaterOrEqual(diagnostics.Diagnostics[0].Span.Start, baseOffset);

            var expanded = result.First(t => t.Kind == GlslTokenKind.IntegerLiteral);
            Assert.AreEqual(7ul, expanded.IntegerValue);
        }

        [Test]
        public void ConstructorThrowsOnNullSource()
        {
            Assert.Throws<ArgumentNullException>(() => new Preprocessor(null, null));
        }

        [Test]
        public void ProcessThrowsOnNullTokenList()
        {
            var source = new SourceText("", "test.glsl");
            var preprocessor = new Preprocessor(source, new DiagnosticSink(source));
            Assert.Throws<ArgumentNullException>(() => preprocessor.Process(null));
        }

        [Test]
        public void FragmentShaderFeatureGatingSnippetPreprocessesCleanly()
        {
            const string snippet = @"#version 300 es
#define NORMAL_MAP_STRENGTH 1
#define SATURATE(x) clamp((x), 0.0, 1.0)

precision mediump float;

#if defined(USE_HALF_PRECISION)
    #define ScalarType mediump float
#else
    #define ScalarType highp float
#endif

uniform sampler2D u_tex;
in vec2 v_uv;
out vec4 fragColor;

void main()
{
    ScalarType a = SATURATE(texture(u_tex, v_uv).r);
    fragColor = vec4(a, a, a, 1.0);
}
";
            DiagnosticSink sink = null;
            Token[] tokens = null;
            Assert.DoesNotThrow(() => tokens = PreprocessWithDiagnostics(snippet, out sink));

            Assert.IsTrue(sink.Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error), "no Error diagnostics expected");
            Assert.IsTrue(tokens.Any(t => t.Kind == GlslTokenKind.Keyword && t.Text == "highp"), "ScalarType should have expanded to 'highp float'");
            Assert.IsFalse(tokens.Any(t => t.Kind == GlslTokenKind.Identifier && t.Text == "ScalarType"), "ScalarType itself should not survive");
            Assert.IsFalse(tokens.Any(t => t.Kind == GlslTokenKind.Hash), "no directive tokens should survive into the output");
        }
    }
}
