using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    public sealed class CompilationUnitNode : GlslNode
    {
        private readonly IReadOnlyList<GlslNode> _declarations;
        private readonly IReadOnlyList<PragmaDirectiveNode> _pragmas;
        private readonly IReadOnlyList<ExtensionDirectiveNode> _extensions;

        public CompilationUnitNode(TextSpan span, IEnumerable<GlslNode> declarations,
            IEnumerable<PragmaDirectiveNode> pragmas = null, VersionDirectiveNode version = null,
            IEnumerable<ExtensionDirectiveNode> extensions = null) : base(span)
        {
            _declarations = Freeze(declarations);
            _pragmas = Freeze(pragmas);
            _extensions = Freeze(extensions);
            Version = version;
        }

        public override GlslNodeKind Kind => GlslNodeKind.CompilationUnit;

        /// <summary>The file's <c>#version</c> directive, if any — GLSL requires this (when
        /// present at all) to be the first non-comment/non-whitespace line; see
        /// <see cref="VersionDirectiveNode.WasFirstLine"/>.</summary>
        public VersionDirectiveNode Version { get; }

        /// <summary><c>#extension</c> directives recognized during preprocessing, in source order.</summary>
        public IReadOnlyList<ExtensionDirectiveNode> Extensions => _extensions;

        /// <summary><c>#pragma</c> directives recognized during preprocessing, in source order.</summary>
        public IReadOnlyList<PragmaDirectiveNode> Pragmas => _pragmas;

        /// <summary>Struct/precision/interface-block/global-variable/function declarations, or
        /// <see cref="ErrorNode"/> where a top-level construct couldn't be recognized at all —
        /// always in source order.</summary>
        public IReadOnlyList<GlslNode> Declarations => _declarations;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Version != null) yield return Version;
                foreach (var extension in _extensions) yield return extension;
                foreach (var pragma in _pragmas) yield return pragma;
                foreach (var declaration in _declarations) yield return declaration;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitCompilationUnit(this);
    }

    /// <summary>
    /// Stands in for a stretch of source the parser couldn't make sense of at all, so the tree
    /// stays walkable instead of the parser throwing. The corresponding diagnostic (reported at
    /// the same span) explains why; this node just marks where.
    /// </summary>
    public sealed class ErrorNode : GlslNode
    {
        public ErrorNode(TextSpan span, string message) : base(span)
        {
            Message = message ?? string.Empty;
        }

        public override GlslNodeKind Kind => GlslNodeKind.Error;

        /// <summary>Human-readable explanation, echoing the diagnostic reported at this span.</summary>
        public string Message { get; }

        public override void Accept(GlslVisitor visitor) => visitor.VisitError(this);
    }
}
