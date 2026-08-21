using System.Collections.Generic;
using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>Covers <c>#extension &lt;name&gt; : require|enable|warn|disable</c> recognition —
    /// tested against the public <see cref="Preprocessor"/> surface.</summary>
    [TestFixture]
    public class ExtensionDirectiveTests
    {
        private static (IReadOnlyList<ExtensionDirectiveNode> extensions, DiagnosticSink diagnostics) PreprocessAndGetExtensions(string text)
        {
            var source = new SourceText(text, "test.glsl");
            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var preprocessor = new Preprocessor(source, diagnostics);
            preprocessor.Process(tokens);
            return (preprocessor.Extensions, diagnostics);
        }

        [Test]
        public void EnableBehaviorIsRecognized()
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions(
                "#extension GL_OES_standard_derivatives : enable\nvoid main() {}");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, extensions.Count);
            Assert.AreEqual("GL_OES_standard_derivatives", extensions[0].Name);
            Assert.AreEqual("enable", extensions[0].Behavior);
            Assert.AreEqual(1, extensions[0].Line);
        }

        [TestCase("require")]
        [TestCase("warn")]
        [TestCase("disable")]
        public void EveryStandardBehaviorIsRecognized(string behavior)
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions("#extension GL_EXT_foo : " + behavior);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(behavior, extensions[0].Behavior);
        }

        [Test]
        public void AllExtensionNameIsRecognized()
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions("#extension all : warn");

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual("all", extensions[0].Name);
        }

        [Test]
        public void MultipleExtensionsAreCapturedInSourceOrder()
        {
            const string source = "#extension GL_A : require\n#extension GL_B : enable";
            var (extensions, diagnostics) = PreprocessAndGetExtensions(source);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(2, extensions.Count);
            Assert.AreEqual("GL_A", extensions[0].Name);
            Assert.AreEqual("GL_B", extensions[1].Name);
        }

        [Test]
        public void MissingColonAndBehaviorReportsMalformedExtensionDirective()
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions("#extension GL_A\n");

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedExtensionDirective));
            Assert.AreEqual(1, extensions.Count);
            Assert.AreEqual(string.Empty, extensions[0].Behavior);
        }

        [Test]
        public void MissingExtensionNameReportsMalformedExtensionDirective()
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions("#extension : enable\n");

            Assert.IsTrue(diagnostics.Diagnostics.Any(d => d.Id == DiagnosticIds.MalformedExtensionDirective));
            Assert.AreEqual(0, extensions.Count);
        }

        [Test]
        public void ExtensionInsideDeadBranchProducesNoDirectiveAndNoDiagnostic()
        {
            var (extensions, diagnostics) = PreprocessAndGetExtensions("#if 0\n#extension GL_A : enable\n#endif");

            Assert.AreEqual(0, extensions.Count);
            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
        }
    }
}
