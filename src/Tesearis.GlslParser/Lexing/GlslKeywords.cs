using System;
using System.Collections.Generic;

namespace Tesearis.GlslParser.Lexing
{
    [Flags]
    public enum GlslKeywordCategory
    {
        None = 0,
        ScalarType = 1 << 0,
        VectorType = 1 << 1,
        MatrixType = 1 << 2,
        SamplerType = 1 << 3,
        ImageType = 1 << 4,
        ControlFlow = 1 << 5,
        Declaration = 1 << 6,
        Qualifier = 1 << 7,
        PrecisionQualifier = 1 << 8,

        Type = ScalarType | VectorType | MatrixType | SamplerType | ImageType
    }

    /// <summary>
    /// Single source of truth for the GLSL/GLSL ES reserved-word surface targeted by this library
    /// (GLSL ES 1.00/3.00 plus a compatible desktop GLSL ~1.20/1.50 subset — see the project README):
    /// whether a given identifier-shaped lexeme is a keyword at all, its canonical (interned)
    /// spelling, and which category/categories it belongs to.
    /// </summary>
    public static class GlslKeywords
    {
        private static Dictionary<string, KeywordInfo> _table;

        private static IReadOnlyDictionary<string, KeywordInfo> Table
        {
            get
            {
                _table ??= BuildTable();
                return _table;
            }
        }

        public static bool IsKeyword(string text)
        {
            return text != null && Table.ContainsKey(text);
        }

        public static bool TryGetCanonical(string text, out string canonical, out GlslKeywordCategory category)
        {
            if (text != null && Table.TryGetValue(text, out var info))
            {
                canonical = info.CanonicalText;
                category = info.Category;
                return true;
            }

            canonical = null;
            category = GlslKeywordCategory.None;
            return false;
        }

        public static GlslKeywordCategory GetCategory(string text)
        {
            return TryGetCanonical(text, out _, out var category) ? category : GlslKeywordCategory.None;
        }

        public static bool IsTypeKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.Type) != 0;
        }

        public static bool IsQualifierKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.Qualifier) != 0;
        }

        public static bool IsPrecisionQualifierKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.PrecisionQualifier) != 0;
        }

        public static bool IsControlFlowKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.ControlFlow) != 0;
        }

        public static bool IsSamplerKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.SamplerType) != 0;
        }

        public static bool IsImageKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.ImageType) != 0;
        }

        public static bool IsDeclarationKeyword(string text)
        {
            return (GetCategory(text) & GlslKeywordCategory.Declaration) != 0;
        }

        private static Dictionary<string, KeywordInfo> BuildTable()
        {
            var table = new Dictionary<string, KeywordInfo>(StringComparer.Ordinal);

            // Scalar types. No "double" — desktop double precision (GLSL 4.00+/ARB_gpu_shader_fp64)
            // is outside the ES 1.00/3.00 + desktop ~1.20/1.50 target this library models.
            foreach (var t in new[] { "void", "bool", "int", "uint", "float" })
            {
                Add(t, GlslKeywordCategory.ScalarType);
            }

            // Vector types: vecN (float), ivecN, uvecN, bvecN for N=2..4.
            foreach (var prefix in new[] { "", "i", "u", "b" })
            {
                for (var n = 2; n <= 4; n++)
                {
                    Add(prefix + "vec" + n, GlslKeywordCategory.VectorType);
                }
            }

            // Matrix types: square shorthand matN plus every RxC combination (R,C = 2..4) — the
            // square spellings (mat2x2 etc.) legitimately coexist with their matN alias.
            for (var n = 2; n <= 4; n++)
            {
                Add("mat" + n, GlslKeywordCategory.MatrixType);
            }

            for (var r = 2; r <= 4; r++)
            {
                for (var c = 2; c <= 4; c++)
                {
                    Add("mat" + r + "x" + c, GlslKeywordCategory.MatrixType);
                }
            }

            // Sampler (opaque texture-handle) types — systematically generated, like the
            // vectorN/matrixRxC spellings above, to keep this maintainable and reduce
            // hand-typing risk over the fairly large GLSL sampler surface.
            string[] samplerDims = { "1D", "2D", "3D", "Cube", "1DArray", "2DArray", "CubeArray", "Buffer", "2DRect", "2DMS", "2DMSArray" };
            foreach (var dim in samplerDims)
            {
                Add("sampler" + dim, GlslKeywordCategory.SamplerType);
                Add("isampler" + dim, GlslKeywordCategory.SamplerType);
                Add("usampler" + dim, GlslKeywordCategory.SamplerType);
            }

            // Depth-comparison ("shadow") samplers only exist for these dimensions, and never with
            // an i/u (integer) prefix — a depth comparison result is always a float.
            foreach (var dim in new[] { "1D", "2D", "1DArray", "2DArray", "Cube", "CubeArray", "2DRect" })
            {
                Add("sampler" + dim + "Shadow", GlslKeywordCategory.SamplerType);
            }

            // Android/OES external-texture extension sampler (GL_OES_EGL_image_external).
            Add("samplerExternalOES", GlslKeywordCategory.SamplerType);

            // Image load/store types (GLSL ES 3.10+ / desktop 4.20+ ARB_shader_image_load_store),
            // generated the same way as samplers.
            string[] imageDims = { "1D", "2D", "3D", "Cube", "1DArray", "2DArray", "CubeArray", "Buffer", "2DMS", "2DMSArray" };
            foreach (var dim in imageDims)
            {
                Add("image" + dim, GlslKeywordCategory.ImageType);
                Add("iimage" + dim, GlslKeywordCategory.ImageType);
                Add("uimage" + dim, GlslKeywordCategory.ImageType);
            }

            foreach (var t in new[] { "if", "else", "for", "while", "do", "switch", "case", "default", "break", "continue", "return", "discard" })
            {
                Add(t, GlslKeywordCategory.ControlFlow);
            }

            // "precision" and "layout" both introduce a declaration-shaped construct (a precision
            // statement, or a layout-qualified declaration) rather than acting as a simple modifier
            // on an otherwise-ordinary declaration, so they're grouped with "struct" here rather
            // than under Qualifier.
            foreach (var t in new[] { "struct", "precision", "layout" })
            {
                Add(t, GlslKeywordCategory.Declaration);
            }

            // Storage/parameter/interpolation/memory qualifiers.
            foreach (var t in new[]
                     {
                         "attribute", "varying", "in", "out", "inout", "uniform", "const",
                         "centroid", "flat", "smooth", "noperspective", "invariant", "precise",
                         "sample", "patch", "shared", "buffer",
                         "coherent", "volatile", "restrict", "readonly", "writeonly"
                     })
                Add(t, GlslKeywordCategory.Qualifier);

            foreach (var t in new[] { "highp", "mediump", "lowp" })
            {
                Add(t, GlslKeywordCategory.PrecisionQualifier);
            }

            return table;

            void Add(string text, GlslKeywordCategory category)
            {
                table[text] = new KeywordInfo(text, category);
            }
        }

        private readonly struct KeywordInfo
        {
            public KeywordInfo(string canonicalText, GlslKeywordCategory category)
            {
                CanonicalText = canonicalText;
                Category = category;
            }

            public string CanonicalText { get; }
            public GlslKeywordCategory Category { get; }
        }
    }
}
