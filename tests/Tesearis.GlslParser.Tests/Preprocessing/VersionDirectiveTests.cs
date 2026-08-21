using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>Covers <c>#version &lt;number&gt; [core|compatibility|es]</c> recognition — GLSL's
    /// one directive with no HLSL equivalent that dictates file-position, tested against the
    /// public <see cref="Preprocessor"/> surface.</summary>
    [TestFixture]
    public class VersionDirectiveTests
    {
        private static (VersionDirectiveNode version, DiagnosticSink diagnostics) PreprocessAndGetVersion(string text)
        {
            var source = new SourceText(text, "test.glsl");
            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var preprocessor = new Preprocessor(source, diagnostics);
            preprocessor.Process(tokens);
            return (preprocessor.Version, diagnostics);
        }

        [Test]
        public void VersionWithEsProfileIsRecognized()
        {
            var (version, diagnostics) = PreprocessAndGetVersion("#version 300 es\nvoid main() {}");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.IsNotNull(version);
            Assert.AreEqual(300, version.Number);
            Assert.AreEqual("es", version.Profile);
            Assert.IsTrue(version.WasFirstLine);
            Assert.AreEqual(1, version.Line);
        }

        [Test]
        public void VersionWithCoreProfileIsRecognized()
        {
            var (version, diagnostics) = PreprocessAndGetVersion("#version 150 core\nvoid main() {}");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(150, version.Number);
            Assert.AreEqual("core", version.Profile);
        }

        [Test]
        public void VersionWithNoProfileIsRecognized()
        {
            var (version, diagnostics) = PreprocessAndGetVersion("#version 120\nvoid main() {}");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(120, version.Number);
            Assert.IsNull(version.Profile);
        }

        [Test]
        public void CommentsAndWhitespaceBeforeVersionDoNotCountAsNotFirst()
        {
            const string source = "// a leading comment\n\n#version 300 es\nvoid main() {}";
            var (version, diagnostics) = PreprocessAndGetVersion(source);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.IsTrue(version.WasFirstLine);
        }

        [Test]
        public void RealCodeBeforeVersionReportsNotFirst()
        {
            const string source = "precision mediump float;\n#version 300 es\nvoid main() {}";
            var (version, diagnostics) = PreprocessAndGetVersion(source);

            Assert.IsFalse(version.WasFirstLine);
            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.VersionDirectiveNotFirst));
        }

        [Test]
        public void MissingVersionNumberReportsMalformedVersionDirective()
        {
            var (version, diagnostics) = PreprocessAndGetVersion("#version\nvoid main() {}");

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedVersionDirective));
            Assert.AreEqual(0, version.Number);
        }

        [Test]
        public void UnrecognizedProfileTokenReportsMalformedVersionDirective()
        {
            var (_, diagnostics) = PreprocessAndGetVersion("#version 300 \"es\"\nvoid main() {}");

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedVersionDirective));
        }

        [Test]
        public void NoVersionDirectiveLeavesVersionNull()
        {
            var (version, diagnostics) = PreprocessAndGetVersion("void main() {}");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.IsNull(version);
        }
    }
}
