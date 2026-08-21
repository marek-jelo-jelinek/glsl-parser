using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>Represents an <c>#extension &lt;name&gt; : require|enable|warn|disable</c> directive.</summary>
    public sealed class ExtensionDirectiveNode : GlslNode
    {
        public ExtensionDirectiveNode(TextSpan span, int line, string name, string behavior) : base(span)
        {
            Line = line;
            Name = name ?? string.Empty;
            Behavior = behavior ?? string.Empty;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ExtensionDirective;

        /// <summary>1-based line number where the directive appears in source.</summary>
        public int Line { get; }

        /// <summary>The extension name, e.g. <c>GL_OES_standard_derivatives</c>, or <c>"all"</c>.</summary>
        public string Name { get; }

        /// <summary>One of <c>require</c>, <c>enable</c>, <c>warn</c>, <c>disable</c> — as written,
        /// not validated against that fixed set.</summary>
        public string Behavior { get; }

        public override void Accept(GlslVisitor visitor) => visitor.VisitExtensionDirective(this);
    }
}
