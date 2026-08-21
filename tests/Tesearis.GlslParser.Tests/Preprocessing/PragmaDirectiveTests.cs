using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Preprocessing
{
    /// <summary>Covers <c>#pragma</c> recognition (core GLSL defines none itself, but various
    /// tools accept implementation-specific ones), tested against the public
    /// <see cref="Preprocessor"/> surface directly since the declaration parser doesn't exist yet
    /// at this phase — the compilation-unit-shaped assertions (pragmas as AST children, visitor
    /// dispatch) belong in the parsing-phase test suite instead.</summary>
    [TestFixture]
    public class PragmaDirectiveTests
    {
        private static IReadOnlyList<PragmaDirectiveNode> PreprocessAndGetPragmas(string text, out DiagnosticSink diagnostics)
        {
            var source = new SourceText(text, "test.glsl");
            diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();
            var preprocessor = new Preprocessor(source, diagnostics);
            preprocessor.Process(tokens);
            return preprocessor.Pragmas;
        }

        [Test]
        public void StdglInvariantPragmaIsCaptured()
        {
            const string source = "#pragma STDGL invariant(all)";
            var pragmas = PreprocessAndGetPragmas(source, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, pragmas.Count);

            var pragma = pragmas[0];
            Assert.AreEqual("STDGL", pragma.Name);
            CollectionAssert.AreEqual(new[] { "invariant", "(", "all", ")" }, pragma.Arguments);
            Assert.AreEqual(1, pragma.Line);
            Assert.AreEqual("STDGL invariant(all)", pragma.RawText);
        }

        [Test]
        public void OptimizeAndDebugPragmasAreCaptured()
        {
            const string source = "#pragma optimize(on)\n#pragma debug(on)";
            var pragmas = PreprocessAndGetPragmas(source, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(2, pragmas.Count);

            Assert.AreEqual("optimize", pragmas[0].Name);
            CollectionAssert.AreEqual(new[] { "(", "on", ")" }, pragmas[0].Arguments);
            Assert.AreEqual(1, pragmas[0].Line);

            Assert.AreEqual("debug", pragmas[1].Name);
            Assert.AreEqual(2, pragmas[1].Line);
        }

        [Test]
        public void PragmaInsideDeadBranchIsNotEmitted()
        {
            const string source = @"
#if 0
#pragma debug(on)
#endif
#pragma optimize(off)
";
            var pragmas = PreprocessAndGetPragmas(source, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, pragmas.Count);
            Assert.AreEqual("optimize", pragmas[0].Name);
        }

        [Test]
        public void EmptyPragmaDirectiveHandledGracefully()
        {
            const string source = "#pragma\nvoid main() {}";
            var pragmas = PreprocessAndGetPragmas(source, out var diagnostics);

            Assert.AreEqual(0, diagnostics.Diagnostics.Count);
            Assert.AreEqual(1, pragmas.Count);
            Assert.AreEqual(string.Empty, pragmas[0].Name);
            Assert.AreEqual(0, pragmas[0].Arguments.Count);
        }
    }
}
