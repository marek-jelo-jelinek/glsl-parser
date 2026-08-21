using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A GLSL interface block: <c>qualifier BlockName { members... } [instanceName[ranks]];</c>
    /// — the shape used for uniform/shader-storage/in/out blocks (e.g.
    /// <c>layout(std140, binding=0) uniform PerFrame { mat4 viewProj; } perFrame;</c>). No HLSL
    /// equivalent (closest in spirit is <c>cbuffer</c>, but the grammar shape and the optional
    /// instance-name-with-array-rank are GLSL-specific) — unique to this library's GLSL grammar.</summary>
    public sealed class InterfaceBlockDeclarationNode : GlslNode
    {
        public InterfaceBlockDeclarationNode(TextSpan span, IEnumerable<string> qualifiers, LayoutQualifierNode layoutQualifier,
            string blockName, IEnumerable<GlslNode> fields, bool isMissingBody, string instanceName,
            IEnumerable<ArrayRankNode> instanceArrayRanks) : base(span)
        {
            Qualifiers = Freeze(qualifiers);
            LayoutQualifier = layoutQualifier;
            BlockName = blockName ?? string.Empty;
            Fields = Freeze(fields);
            IsMissingBody = isMissingBody;
            InstanceName = instanceName;
            InstanceArrayRanks = Freeze(instanceArrayRanks);
        }

        public override GlslNodeKind Kind => GlslNodeKind.InterfaceBlockDeclaration;

        /// <summary>The block's storage qualifier(s), e.g. <c>"uniform"</c>, <c>"buffer"</c>,
        /// <c>"in"</c>, <c>"out"</c> — always at least one for a well-formed block.</summary>
        public IReadOnlyList<string> Qualifiers { get; }

        /// <summary>The optional <c>layout(...)</c> qualifier preceding <see cref="Qualifiers"/>.</summary>
        public LayoutQualifierNode LayoutQualifier { get; }

        /// <summary>The block's type name, e.g. <c>"PerFrame"</c> — distinct from any
        /// <see cref="InstanceName"/>.</summary>
        public string BlockName { get; }

        /// <summary><see cref="InterfaceBlockFieldNode"/> entries in source order, interleaved
        /// with <see cref="ErrorNode"/> wherever a member couldn't be recognized.</summary>
        public IReadOnlyList<GlslNode> Fields { get; }

        public bool IsMissingBody { get; }

        /// <summary>The optional instance name used to qualify member access (e.g. <c>perFrame</c>
        /// in <c>perFrame.viewProj</c>); null when the block's members are accessed unqualified.</summary>
        public string InstanceName { get; }

        public IReadOnlyList<ArrayRankNode> InstanceArrayRanks { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (LayoutQualifier != null) yield return LayoutQualifier;
                foreach (var field in Fields) yield return field;
                foreach (var rank in InstanceArrayRanks) yield return rank;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitInterfaceBlockDeclaration(this);
    }

    /// <summary>One member declaration inside an interface block body — same shape as
    /// <see cref="StructFieldNode"/> but keeps its own node kind since interface-block members
    /// (unlike struct members) can themselves carry qualifiers (e.g. <c>highp</c>) and layout
    /// qualifiers in some GLSL versions.</summary>
    public sealed class InterfaceBlockFieldNode : GlslNode
    {
        private readonly IReadOnlyList<string> _qualifiers;
        private readonly IReadOnlyList<VariableDeclaratorNode> _declarators;

        public InterfaceBlockFieldNode(TextSpan span, IEnumerable<string> qualifiers, TypeNameNode type,
            IEnumerable<VariableDeclaratorNode> declarators) : base(span)
        {
            _qualifiers = Freeze(qualifiers);
            Type = type;
            _declarators = Freeze(declarators);
        }

        public override GlslNodeKind Kind => GlslNodeKind.InterfaceBlockField;

        public IReadOnlyList<string> Qualifiers => _qualifiers;

        public TypeNameNode Type { get; }

        public IReadOnlyList<VariableDeclaratorNode> Declarators => _declarators;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Type != null) yield return Type;
                foreach (var declarator in _declarators) yield return declarator;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitInterfaceBlockField(this);
    }
}
