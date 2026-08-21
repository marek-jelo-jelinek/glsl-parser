using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A type name — a built-in keyword spelling (e.g. <c>vec4</c>, <c>sampler2D</c>) or a
    /// user-defined (struct) identifier. Unlike HLSL, core GLSL has no templated/generic type
    /// syntax at all, so there's no type-argument list here.</summary>
    public sealed class TypeNameNode : GlslNode
    {
        public TypeNameNode(TextSpan span, string name, GlslKeywordCategory category) : base(span)
        {
            Name = name ?? string.Empty;
            Category = category;
        }

        public override GlslNodeKind Kind => GlslNodeKind.TypeName;

        /// <summary>Canonical keyword spelling for a built-in type, or the verbatim identifier
        /// text for a user-defined (struct) type.</summary>
        public string Name { get; }

        /// <summary><see cref="GlslKeywordCategory.None"/> for a user-defined (struct) type.</summary>
        public GlslKeywordCategory Category { get; }

        public bool IsUserType => Category == GlslKeywordCategory.None;

        public override void Accept(GlslVisitor visitor) => visitor.VisitTypeName(this);
    }

    /// <summary>One <c>[...]</c> array-rank suffix on a declarator, parameter, or interface-block
    /// instance name.</summary>
    public sealed class ArrayRankNode : GlslNode
    {
        public ArrayRankNode(TextSpan span, bool hasContent, int? constantSize) : base(span)
        {
            HasContent = hasContent;
            ConstantSize = constantSize;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ArrayRank;

        /// <summary>False for a bare <c>[]</c> (an unsized/implicitly-sized array, legal on some
        /// declaration forms).</summary>
        public bool HasContent { get; }

        /// <summary>The rank's size when it was written as a single integer literal (the common
        /// case, e.g. <c>[4]</c>); null for a computed/expression size or an unsized rank — this
        /// grammar doesn't evaluate expressions.</summary>
        public int? ConstantSize { get; }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitArrayRank(this);
        }
    }
}
