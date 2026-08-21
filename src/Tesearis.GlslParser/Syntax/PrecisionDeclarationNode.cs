using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A <c>precision highp|mediump|lowp &lt;type&gt;;</c> statement — sets the default
    /// precision for a type, most commonly required on <c>float</c> in ES fragment shaders. No
    /// HLSL equivalent — unique to this library's GLSL grammar.</summary>
    public sealed class PrecisionDeclarationNode : GlslNode
    {
        public PrecisionDeclarationNode(TextSpan span, string precisionQualifier, TypeNameNode type) : base(span)
        {
            PrecisionQualifier = precisionQualifier ?? string.Empty;
            Type = type;
        }

        public override GlslNodeKind Kind => GlslNodeKind.PrecisionDeclaration;

        /// <summary>One of <c>highp</c>, <c>mediump</c>, <c>lowp</c>.</summary>
        public string PrecisionQualifier { get; }

        public TypeNameNode Type { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Type != null) yield return Type;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitPrecisionDeclaration(this);
    }
}
