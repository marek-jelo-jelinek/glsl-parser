using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>Covers <c>#line</c> line/file remapping, tested against the raw token stream
    /// (rather than parsed declarations, since the declaration parser doesn't exist yet at this
    /// phase) via <see cref="SourceText.GetLinePosition"/>/<see cref="SourceText.GetFileName"/>.</summary>
    [TestFixture]
    public class LineDirectiveTests
    {
        private static (Token[] tokens, SourceText source, DiagnosticSink diagnostics) Preprocess(string text, string fileName = "main.glsl")
        {
            var source = new SourceText(text, fileName);
            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var result = new Preprocessor(source, diagnostics).Process(tokens).ToArray();
            return (result, source, diagnostics);
        }

        [Test]
        public void LineDirectiveRenumbersNextLine()
        {
            const string source = "// line 1\n#line 100\nfloat x;\nfloat y;";
            var (tokens, src, diagnostics) = Preprocess(source);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);

            var firstX = tokens.First(t => t.Kind == GlslTokenKind.Identifier && t.Text == "x");
            var firstY = tokens.First(t => t.Kind == GlslTokenKind.Identifier && t.Text == "y");

            Assert.AreEqual(100, src.GetLinePosition(firstX.Span.Start).Line);
            Assert.AreEqual(101, src.GetLinePosition(firstY.Span.Start).Line);
        }

        [Test]
        public void LineDirectiveWithFileNameUpdatesSourceAndDiagnostics()
        {
            const string source = "#line 42 \"custom.glsl\"\n@"; // intentional unrecognized character
            var (_, _, diagnostics) = Preprocess(source);

            Assert.IsTrue(diagnostics.HasErrors);
            var diagnostic = diagnostics.Diagnostics.First(d => d.Severity == DiagnosticSeverity.Error);

            Assert.AreEqual("custom.glsl", diagnostic.FileName);
            Assert.AreEqual(42, diagnostic.Position.Line);
            Assert.IsTrue(diagnostic.ToString().StartsWith("custom.glsl(42,"));
        }

        [Test]
        public void LineDefaultRestoresOriginalFileNameAndLineNumbering()
        {
            const string source = @"// 1
#line 100 ""custom.glsl""
float x;
#line default
float y;
";
            var (tokens, src, diagnostics) = Preprocess(source);
            Assert.AreEqual(0, diagnostics.Diagnostics.Count);

            var x = tokens.First(t => t.Kind == GlslTokenKind.Identifier && t.Text == "x");
            var y = tokens.First(t => t.Kind == GlslTokenKind.Identifier && t.Text == "y");

            Assert.AreEqual("custom.glsl", src.GetFileName(x.Span.Start));
            Assert.AreEqual(100, src.GetLinePosition(x.Span.Start).Line);

            Assert.AreEqual("main.glsl", src.GetFileName(y.Span.Start));
            Assert.AreEqual(5, src.GetLinePosition(y.Span.Start).Line);
        }

        [Test]
        public void LineHiddenIsAcceptedWithoutErrors()
        {
            const string source = "#line hidden\nfloat x;";
            var (_, _, diagnostics) = Preprocess(source);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
        }

        [Test]
        public void LineDirectiveInsideDeadBranchIsIgnored()
        {
            const string source = @"// 1
#if 0
#line 500 ""dead.glsl""
#endif
float x;
";
            var (tokens, src, diagnostics) = Preprocess(source);
            Assert.AreEqual(0, diagnostics.Diagnostics.Count);

            var x = tokens.First(t => t.Kind == GlslTokenKind.Identifier && t.Text == "x");
            Assert.AreEqual("main.glsl", src.GetFileName(x.Span.Start));
            Assert.AreEqual(5, src.GetLinePosition(x.Span.Start).Line);
        }

        [Test]
        public void MissingLineNumberReportsMalformedLineDirective()
        {
            const string source = "#line\nfloat x;";
            var (_, _, diagnostics) = Preprocess(source);

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedLineDirective));
        }

        [Test]
        public void UnrecognizedLineTokenReportsMalformedLineDirective()
        {
            const string source = "#line invalid\nfloat x;";
            var (_, _, diagnostics) = Preprocess(source);

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedLineDirective));
        }

        [Test]
        public void NonStringFileNameReportsMalformedLineDirective()
        {
            const string source = "#line 100 invalid_file\nfloat x;";
            var (_, _, diagnostics) = Preprocess(source);

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedLineDirective));
        }
    }
}
