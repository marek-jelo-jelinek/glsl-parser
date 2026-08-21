using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    public sealed class GlobalVariableDeclarationNode : GlslNode
    {
        public GlobalVariableDeclarationNode(TextSpan span, LayoutQualifierNode layoutQualifier, IEnumerable<string> qualifiers,
            TypeNameNode type, IEnumerable<VariableDeclaratorNode> declarators) : base(span)
        {
            LayoutQualifier = layoutQualifier;
            Qualifiers = Freeze(qualifiers);
            Type = type;
            Declarators = Freeze(declarators);
        }

        public override GlslNodeKind Kind => GlslNodeKind.GlobalVariableDeclaration;

        /// <summary>The optional <c>layout(...)</c> qualifier preceding <see cref="Qualifiers"/>.</summary>
        public LayoutQualifierNode LayoutQualifier { get; }

        /// <summary>Storage/interpolation/precision qualifier texts (e.g. "in", "uniform",
        /// "highp", "flat"), source order.</summary>
        public IReadOnlyList<string> Qualifiers { get; }

        public TypeNameNode Type { get; }

        /// <summary>Always at least one entry.</summary>
        public IReadOnlyList<VariableDeclaratorNode> Declarators { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (LayoutQualifier != null) yield return LayoutQualifier;
                if (Type != null) yield return Type;
                foreach (var declarator in Declarators) yield return declarator;
            }
        }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitGlobalVariableDeclaration(this);
        }
    }

    /// <summary>One name (plus optional array ranks/initializer) in a comma-separated declarator
    /// list. Unlike HLSL, GLSL declarators carry no semantic/register/packoffset clause — GLSL has
    /// no equivalent syntax at all (shader-stage I/O uses ordinary qualified variables/interface
    /// blocks instead).</summary>
    public sealed class VariableDeclaratorNode : GlslNode
    {
        private readonly IReadOnlyList<ArrayRankNode> _arrayRanks;

        public VariableDeclaratorNode(TextSpan span, string name, IEnumerable<ArrayRankNode> arrayRanks, InitializerNode initializer)
            : base(span)
        {
            Name = name ?? string.Empty;
            _arrayRanks = Freeze(arrayRanks);
            Initializer = initializer;
        }

        public override GlslNodeKind Kind => GlslNodeKind.VariableDeclarator;

        /// <summary>Empty when the declarator name token was missing.</summary>
        public string Name { get; }

        public IReadOnlyList<ArrayRankNode> ArrayRanks => _arrayRanks;

        public InitializerNode Initializer { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                foreach (var rank in _arrayRanks) yield return rank;
                if (Initializer != null) yield return Initializer;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitVariableDeclarator(this);
    }

    /// <summary>An <c>= expression</c> initializer on a declarator or parameter default value.
    /// <see cref="Expression"/> is a real parsed expression tree.</summary>
    public sealed class InitializerNode : GlslNode
    {
        public InitializerNode(TextSpan span, GlslNode expression) : base(span)
        {
            Expression = expression;
        }

        public override GlslNodeKind Kind => GlslNodeKind.Initializer;

        public GlslNode Expression { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Expression != null) yield return Expression;
            }
        }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitInitializer(this);
        }
    }
}
