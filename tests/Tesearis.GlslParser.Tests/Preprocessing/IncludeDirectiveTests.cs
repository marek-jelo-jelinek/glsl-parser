using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>Covers purely-syntactic <c>#include</c> recognition (a non-standard extension in
    /// core GLSL, but commonly supported by various shader compilers and build tools) — never
    /// opened, never resolved, never spliced into the token stream.</summary>
    [TestFixture]
    public class IncludeDirectiveTests
    {
        private static IReadOnlyList<IncludeDirective> PreprocessAndGetIncludes(string text, out DiagnosticSink diagnostics)
        {
            var source = new SourceText(text, "test.glsl");
            diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var preprocessor = new Preprocessor(source, diagnostics);
            preprocessor.Process(tokens);
            return preprocessor.Includes;
        }

        [Test]
        public void QuotedPathIsRecognized()
        {
            var includes = PreprocessAndGetIncludes("#include \"foo.glsl\"", out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, includes.Count);
            Assert.AreEqual("foo.glsl", includes[0].Path);
            Assert.AreEqual(IncludeKind.Quoted, includes[0].Kind);
        }

        [Test]
        public void AngleBracketedPathIsRecognized()
        {
            var includes = PreprocessAndGetIncludes("#include <foo/bar.glslh>", out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, includes.Count);
            Assert.AreEqual("foo/bar.glslh", includes[0].Path);
            Assert.AreEqual(IncludeKind.AngleBracketed, includes[0].Kind);
        }

        [Test]
        public void PathContainingSlashIsPreservedVerbatim()
        {
            var includes = PreprocessAndGetIncludes("#include \"Packages/com.example/Common.glslinc\"", out _);

            Assert.AreEqual("Packages/com.example/Common.glslinc", includes[0].Path);
        }

        [Test]
        public void MissingPathReportsMalformedInclude()
        {
            IReadOnlyList<IncludeDirective> includes = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => includes = PreprocessAndGetIncludes("#include\nfoo", out sink));

            Assert.AreEqual(0, includes.Count);
            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticIds.MalformedInclude, sink.Diagnostics[0].Id);
        }

        [Test]
        public void UnterminatedAngleBracketedPathReportsMalformedInclude()
        {
            IReadOnlyList<IncludeDirective> includes = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => includes = PreprocessAndGetIncludes("#include <foo", out sink));

            Assert.AreEqual(0, includes.Count);
            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticIds.MalformedInclude, sink.Diagnostics[0].Id);
        }

        [Test]
        public void UnrecognizablePathShapeReportsMalformedInclude()
        {
            IReadOnlyList<IncludeDirective> includes = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => includes = PreprocessAndGetIncludes("#include FOO\n", out sink));

            Assert.AreEqual(0, includes.Count);
            Assert.AreEqual(1, sink.Diagnostics.Count);
            Assert.AreEqual(DiagnosticIds.MalformedInclude, sink.Diagnostics[0].Id);
        }

        [Test]
        public void IncludeInsideDeadBranchProducesNoDirectiveAndNoDiagnostic()
        {
            IReadOnlyList<IncludeDirective> includes = null;
            DiagnosticSink sink = null;
            Assert.DoesNotThrow(() => includes = PreprocessAndGetIncludes("#if 0\n#include \"x.glsl\"\n#endif", out sink));

            Assert.AreEqual(0, includes.Count);
            Assert.AreEqual(0, sink.Diagnostics.Count);
        }
    }
}
