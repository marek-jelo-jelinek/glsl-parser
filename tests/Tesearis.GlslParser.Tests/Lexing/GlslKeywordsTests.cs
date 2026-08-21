using System.Collections.Generic;
using Tesearis.GlslParser.Lexing;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Lexing
{
    [TestFixture]
    public class GlslKeywordsTests
    {
        private static IEnumerable<string> VectorKeywords()
        {
            foreach (var prefix in new[] { "", "i", "u", "b" })
                for (var n = 2; n <= 4; n++)
                    yield return prefix + "vec" + n;
        }

        [TestCaseSource(nameof(VectorKeywords))]
        public void SystematicVectorSpellingsAreTypeKeywords(string text)
        {
            Assert.IsTrue(GlslKeywords.IsKeyword(text), text + " should be a keyword");
            Assert.IsTrue(GlslKeywords.IsTypeKeyword(text), text + " should be a type keyword");
            Assert.AreEqual(GlslKeywordCategory.VectorType, GlslKeywords.GetCategory(text));
        }

        private static IEnumerable<string> MatrixKeywords()
        {
            yield return "mat2";
            yield return "mat3";
            yield return "mat4";
            for (var r = 2; r <= 4; r++)
                for (var c = 2; c <= 4; c++)
                    yield return "mat" + r + "x" + c;
        }

        [TestCaseSource(nameof(MatrixKeywords))]
        public void SystematicMatrixSpellingsAreTypeKeywords(string text)
        {
            Assert.IsTrue(GlslKeywords.IsKeyword(text), text + " should be a keyword");
            Assert.IsTrue(GlslKeywords.IsTypeKeyword(text), text + " should be a type keyword");
            Assert.AreEqual(GlslKeywordCategory.MatrixType, GlslKeywords.GetCategory(text));
        }

        [TestCase("void")]
        [TestCase("bool")]
        [TestCase("int")]
        [TestCase("uint")]
        [TestCase("float")]
        public void ScalarTypesAreTypeKeywords(string text)
        {
            Assert.IsTrue(GlslKeywords.IsTypeKeyword(text));
            Assert.AreEqual(GlslKeywordCategory.ScalarType, GlslKeywords.GetCategory(text));
        }

        [TestCase("double")]
        [TestCase("dvec3")]
        [TestCase("dmat4")]
        public void DesktopDoublePrecisionSpellingsAreOutOfTargetScope(string text)
        {
            // Deliberately excluded — outside the ES 1.00/3.00 + desktop ~1.20/1.50 target.
            Assert.IsFalse(GlslKeywords.IsKeyword(text));
        }

        [TestCase("sampler2D")]
        [TestCase("sampler3D")]
        [TestCase("samplerCube")]
        [TestCase("sampler2DArray")]
        [TestCase("samplerCubeArray")]
        [TestCase("sampler2DShadow")]
        [TestCase("samplerCubeShadow")]
        [TestCase("isampler2D")]
        [TestCase("usampler2D")]
        [TestCase("sampler2DMS")]
        [TestCase("samplerBuffer")]
        [TestCase("sampler2DRect")]
        [TestCase("samplerExternalOES")]
        public void SamplerTypesAreSamplerKeywords(string text)
        {
            Assert.IsTrue(GlslKeywords.IsSamplerKeyword(text));
            Assert.IsTrue(GlslKeywords.IsTypeKeyword(text));
        }

        [TestCase("isampler2DShadow")] // integer samplers never have a shadow (depth-compare) form
        [TestCase("usamplerBufferShadow")]
        public void NonExistentSamplerCombinationsAreNotKeywords(string text)
        {
            Assert.IsFalse(GlslKeywords.IsKeyword(text));
        }

        [TestCase("image2D")]
        [TestCase("iimage2D")]
        [TestCase("uimage2D")]
        [TestCase("image3D")]
        [TestCase("imageCube")]
        [TestCase("imageBuffer")]
        [TestCase("image2DArray")]
        public void ImageTypesAreImageKeywords(string text)
        {
            Assert.IsTrue(GlslKeywords.IsImageKeyword(text));
            Assert.IsTrue(GlslKeywords.IsTypeKeyword(text));
        }

        [TestCase("if")]
        [TestCase("else")]
        [TestCase("for")]
        [TestCase("while")]
        [TestCase("do")]
        [TestCase("switch")]
        [TestCase("case")]
        [TestCase("default")]
        [TestCase("break")]
        [TestCase("continue")]
        [TestCase("return")]
        [TestCase("discard")]
        public void ControlFlowKeywordsAreRecognized(string text)
        {
            Assert.IsTrue(GlslKeywords.IsControlFlowKeyword(text));
        }

        [TestCase("struct")]
        [TestCase("precision")]
        [TestCase("layout")]
        public void DeclarationKeywordsAreRecognized(string text)
        {
            Assert.IsTrue(GlslKeywords.IsDeclarationKeyword(text));
        }

        [TestCase("attribute")]
        [TestCase("varying")]
        [TestCase("in")]
        [TestCase("out")]
        [TestCase("inout")]
        [TestCase("uniform")]
        [TestCase("const")]
        [TestCase("centroid")]
        [TestCase("flat")]
        [TestCase("smooth")]
        [TestCase("noperspective")]
        [TestCase("invariant")]
        [TestCase("precise")]
        [TestCase("shared")]
        [TestCase("buffer")]
        [TestCase("coherent")]
        [TestCase("volatile")]
        [TestCase("restrict")]
        [TestCase("readonly")]
        [TestCase("writeonly")]
        public void QualifierKeywordsAreRecognized(string text)
        {
            Assert.IsTrue(GlslKeywords.IsQualifierKeyword(text));
        }

        [TestCase("highp")]
        [TestCase("mediump")]
        [TestCase("lowp")]
        public void PrecisionQualifierKeywordsAreRecognized(string text)
        {
            Assert.IsTrue(GlslKeywords.IsPrecisionQualifierKeyword(text));
            Assert.IsFalse(GlslKeywords.IsQualifierKeyword(text)); // distinct category from storage qualifiers
        }

        [TestCase("myVariable")]
        [TestCase("Vec4")] // wrong case
        [TestCase("SAMPLER2D")] // wrong case
        [TestCase("_temp")]
        [TestCase("Struct")] // wrong case
        [TestCase("cbuffer")] // HLSL-only, not GLSL
        [TestCase("typedef")] // HLSL-only, not GLSL
        public void NonKeywordsAndWrongCaseAreNotKeywords(string text)
        {
            Assert.IsFalse(GlslKeywords.IsKeyword(text));
        }

        [Test]
        public void NullTextIsNotAKeyword()
        {
            Assert.IsFalse(GlslKeywords.IsKeyword(null));
        }

        [Test]
        public void TryGetCanonicalReturnsReferenceEqualStringsAcrossCalls()
        {
            GlslKeywords.TryGetCanonical("vec4", out var first, out _);
            GlslKeywords.TryGetCanonical("vec4", out var second, out _);

            Assert.AreSame(first, second);
        }

        [Test]
        public void GetCategoryReturnsNoneForNonKeyword()
        {
            Assert.AreEqual(GlslKeywordCategory.None, GlslKeywords.GetCategory("notAKeyword"));
        }
    }
}
