using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    [TestFixture]
    public class ErrorAndWarningDirectiveTests
    {
        private static DiagnosticSink Preprocess(string text)
        {
            var source = new SourceText(text, "test.glsl");
            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            new Preprocessor(source, diagnostics).Process(tokens);
            return diagnostics;
        }

        [Test]
        public void ErrorDirectiveEmitsErrorDiagnostic()
        {
            const string source = "#error Shader model 4.5 required\nvoid main() {}";
            var diagnostics = Preprocess(source);

            Assert.IsTrue(diagnostics.HasErrors);
            var diagnostic = diagnostics.Diagnostics.FirstOrDefault(d => d.Id == DiagnosticIds.PreprocessorErrorDirective);

            Assert.IsNotNull(diagnostic);
            Assert.AreEqual(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.AreEqual("Shader model 4.5 required", diagnostic.Message);
        }

        [Test]
        public void WarningDirectiveEmitsWarningDiagnostic()
        {
            const string source = "#warning Feature X is deprecated\nvoid main() {}";
            var diagnostics = Preprocess(source);

            Assert.IsFalse(diagnostics.HasErrors);
            var diagnostic = diagnostics.Diagnostics.FirstOrDefault(d => d.Id == DiagnosticIds.PreprocessorWarningDirective);

            Assert.IsNotNull(diagnostic);
            Assert.AreEqual(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.AreEqual("Feature X is deprecated", diagnostic.Message);
        }

        [Test]
        public void ErrorAndWarningInsideDeadBranchAreSuppressed()
        {
            const string source = @"
#if 0
#error This should not fire
#warning This should not fire either
#endif
void main() {}
";
            var diagnostics = Preprocess(source);

            Assert.IsFalse(diagnostics.HasErrors);
            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
        }

        [Test]
        public void EmptyErrorAndWarningDirectivesHandledGracefully()
        {
            const string source = "#warning\n#error\nvoid main() {}";
            var diagnostics = Preprocess(source);

            var warning = diagnostics.Diagnostics.FirstOrDefault(d => d.Id == DiagnosticIds.PreprocessorWarningDirective);
            var error = diagnostics.Diagnostics.FirstOrDefault(d => d.Id == DiagnosticIds.PreprocessorErrorDirective);

            Assert.IsNotNull(warning);
            Assert.AreEqual(string.Empty, warning.Message);

            Assert.IsNotNull(error);
            Assert.AreEqual(string.Empty, error.Message);
        }
    }
}
