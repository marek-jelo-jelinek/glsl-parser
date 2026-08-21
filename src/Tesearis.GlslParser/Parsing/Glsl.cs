using System;
using System.Collections.Generic;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Syntax;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Parsing
{
    /// <summary>The result of parsing GLSL source: a never-null tree plus every diagnostic
    /// collected while lexing, preprocessing, and parsing it.</summary>
    public sealed class GlslParseResult
    {
        public GlslParseResult(SourceText source, GlslNode root, IReadOnlyList<Token> tokens, IReadOnlyList<Diagnostic> diagnostics,
            IReadOnlyList<IncludeDirective> includes)
        {
            Source = source;
            Root = root;
            Tokens = tokens;
            Diagnostics = diagnostics;
            Includes = includes;
        }

        public SourceText Source { get; }

        /// <summary>The parsed <see cref="CompilationUnitNode"/>. Never null, even for empty or
        /// entirely-garbage input — malformed content still yields a partial tree.</summary>
        public GlslNode Root { get; }

        /// <summary>The post-preprocessing token stream actually parsed (directives stripped,
        /// macros expanded, dead conditional branches dropped).</summary>
        public IReadOnlyList<Token> Tokens { get; }

        /// <summary>The union of every diagnostic from the lexer, the preprocessor, and the
        /// parser — all three stages share one <see cref="DiagnosticSink"/>.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; }

        /// <summary>Pass-through of <see cref="Preprocessing.Preprocessor.Includes"/>.</summary>
        public IReadOnlyList<IncludeDirective> Includes { get; }

        /// <summary><c>#pragma</c> directives preserved on <see cref="Root"/>.</summary>
        public IReadOnlyList<PragmaDirectiveNode> Pragmas => Root is CompilationUnitNode unit ? unit.Pragmas : Array.Empty<PragmaDirectiveNode>();

        /// <summary>The file's <c>#version</c> directive preserved on <see cref="Root"/>, if any.</summary>
        public VersionDirectiveNode Version => (Root as CompilationUnitNode)?.Version;

        /// <summary><c>#extension</c> directives preserved on <see cref="Root"/>.</summary>
        public IReadOnlyList<ExtensionDirectiveNode> Extensions =>
            Root is CompilationUnitNode unit ? unit.Extensions : Array.Empty<ExtensionDirectiveNode>();

        public bool HasErrors
        {
            get
            {
                foreach (var diagnostic in Diagnostics)
                {
                    if (diagnostic.Severity == DiagnosticSeverity.Error) return true;
                }

                return false;
            }
        }
    }

    /// <summary>Public entry point for parsing GLSL source.</summary>
    public static class Glsl
    {
        /// <summary>Parses standalone GLSL source text (a whole file). A null
        /// <paramref name="text"/> is treated as empty.</summary>
        public static GlslParseResult Parse(string text, string fileName = null)
        {
            return Parse(new SourceText(text ?? string.Empty, fileName));
        }

        /// <summary>
        /// Runs <paramref name="source"/> through the full pipeline: <see cref="Lexer"/> →
        /// <see cref="Preprocessor"/> → <see cref="Parser"/>, all three sharing one
        /// <see cref="DiagnosticSink"/>. The preprocessor always runs unconditionally — real
        /// source can be saturated with macros even in isolated files.
        /// </summary>
        public static GlslParseResult Parse(SourceText source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var diagnostics = new DiagnosticSink(source);
            var tokens = new Lexer(source, diagnostics).Tokenize();

            var preprocessor = new Preprocessor(source, diagnostics);
            var processed = preprocessor.Process(tokens);

            var parser = new Parser(source, processed, diagnostics);
            var root = parser.ParseCompilationUnit(preprocessor.Pragmas, preprocessor.Version, preprocessor.Extensions);

            return new GlslParseResult(source, root, processed.AsReadOnly(), diagnostics.Diagnostics, preprocessor.Includes);
        }

        /// <summary>
        /// Parses GLSL source embedded inside another file (e.g. a ShaderLab
        /// <c>ProgramBlockNode.Body</c> for a <c>GLSLPROGRAM</c>/<c>GLSLINCLUDE</c> block), so
        /// diagnostics and node spans/line-columns report positions in the original outer file
        /// rather than local 0-based coordinates.
        /// </summary>
        /// <param name="body"></param>
        /// <param name="baseOffset">Absolute character offset of <paramref name="body"/>[0] in the
        /// outer file, e.g. <c>block.BodySpan.Start</c>.</param>
        /// <param name="fileName"></param>
        /// <param name="baseLine">Zero-based line index of <paramref name="body"/>[0] in the outer
        /// file, e.g. <c>outerSource.GetLineIndex(block.BodySpan.Start)</c>. Required alongside
        /// <paramref name="baseOffset"/> for correct line numbers — see <see cref="SourceText.BaseLine"/>.</param>
        public static GlslParseResult ParseEmbedded(string body, int baseOffset, string fileName, int baseLine = 0)
        {
            return Parse(new SourceText(body ?? string.Empty, fileName, baseOffset, baseLine));
        }
    }
}