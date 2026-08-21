using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>
    /// Represents a <c>#version &lt;number&gt; [core|compatibility|es]</c> directive. GLSL/GLSL ES
    /// requires this to be the first thing in the file (only whitespace/comments may precede it);
    /// see <see cref="WasFirstLine"/>.
    /// </summary>
    public sealed class VersionDirectiveNode : GlslNode
    {
        public VersionDirectiveNode(TextSpan span, int line, int number, string profile, bool wasFirstLine) : base(span)
        {
            Line = line;
            Number = number;
            Profile = profile;
            WasFirstLine = wasFirstLine;
        }

        public override GlslNodeKind Kind => GlslNodeKind.VersionDirective;

        /// <summary>1-based line number where the directive appears in source.</summary>
        public int Line { get; }

        /// <summary>The GLSL(ES) shading language version number, e.g. <c>300</c> for "300 es".</summary>
        public int Number { get; }

        /// <summary>The profile keyword following the number — <c>"core"</c>, <c>"compatibility"</c>,
        /// <c>"es"</c>, or null when none was written.</summary>
        public string Profile { get; }

        /// <summary>True iff no other token preceded this directive in the source (only
        /// whitespace/comments are allowed before <c>#version</c> — anything else is a
        /// <see cref="Diagnostics.DiagnosticIds.VersionDirectiveNotFirst"/> diagnostic).</summary>
        public bool WasFirstLine { get; }

        public override void Accept(GlslVisitor visitor) => visitor.VisitVersionDirective(this);
    }
}
