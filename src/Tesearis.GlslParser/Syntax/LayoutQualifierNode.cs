using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A <c>layout(id[, id = expr, ...])</c> qualifier list, e.g.
    /// <c>layout(location = 0)</c> or <c>layout(std140, binding = 0)</c>. No GLSL/HLSL equivalent —
    /// unique to this library's GLSL grammar.</summary>
    public sealed class LayoutQualifierNode : GlslNode
    {
        public LayoutQualifierNode(TextSpan span, IEnumerable<LayoutQualifierArgumentNode> arguments) : base(span)
        {
            Arguments = Freeze(arguments);
        }

        public override GlslNodeKind Kind => GlslNodeKind.LayoutQualifier;

        /// <summary>Always at least one entry for a well-formed <c>layout(...)</c>.</summary>
        public IReadOnlyList<LayoutQualifierArgumentNode> Arguments { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                foreach (var argument in Arguments) yield return argument;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitLayoutQualifier(this);
    }

    /// <summary>One <c>id</c> or <c>id = expression</c> entry inside a <c>layout(...)</c> list.
    /// The value is kept as a real parsed expression (matching this grammar's general
    /// "no evaluation, just structure" philosophy) since layout values are almost always simple
    /// integer literals but are not restricted to that at the syntax level.</summary>
    public sealed class LayoutQualifierArgumentNode : GlslNode
    {
        public LayoutQualifierArgumentNode(TextSpan span, string identifier, GlslNode value) : base(span)
        {
            Identifier = identifier ?? string.Empty;
            Value = value;
        }

        public override GlslNodeKind Kind => GlslNodeKind.LayoutQualifierArgument;

        /// <summary>E.g. <c>"location"</c>, <c>"binding"</c>, <c>"std140"</c>, <c>"local_size_x"</c>
        /// — deliberately not validated against a known-identifier table.</summary>
        public string Identifier { get; }

        /// <summary>The <c>= expression</c> value; null for a bare identifier (e.g. <c>std140</c>,
        /// which has no value).</summary>
        public GlslNode Value { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Value != null) yield return Value;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitLayoutQualifierArgument(this);
    }
}
