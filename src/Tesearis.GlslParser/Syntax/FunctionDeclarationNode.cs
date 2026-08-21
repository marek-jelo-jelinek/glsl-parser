using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A function declaration/definition. Unlike HLSL, GLSL functions carry no attributes
    /// and no return-value semantic clause — shader-stage I/O uses ordinary qualified global
    /// variables/interface blocks instead of semantics.</summary>
    public sealed class FunctionDeclarationNode : GlslNode
    {
        public FunctionDeclarationNode(TextSpan span, TypeNameNode returnType, string name, IEnumerable<GlslNode> parameters, GlslNode body) :
            base(span)
        {
            ReturnType = returnType;
            Name = name ?? string.Empty;
            Parameters = Freeze(parameters);
            Body = body;
        }

        public override GlslNodeKind Kind => GlslNodeKind.FunctionDeclaration;

        public TypeNameNode ReturnType { get; }

        public string Name { get; }

        /// <summary><see cref="ParameterNode"/> entries in source order, interleaved with
        /// <see cref="ErrorNode"/> wherever a parameter couldn't be recognized. A single bare
        /// <c>void</c> parameter (the explicit-no-parameters spelling some GLSL code still uses)
        /// is normalized away — this list is empty for both <c>foo()</c> and <c>foo(void)</c>.</summary>
        public IReadOnlyList<GlslNode> Parameters { get; }

        /// <summary>A <see cref="BlockStatementNode"/> full of real parsed statements; null for a
        /// <c>;</c>-terminated forward declaration/prototype, or when the body couldn't be
        /// recovered at all — disambiguate the two via <c>Diagnostics</c>, not tree shape.</summary>
        public GlslNode Body { get; }

        public bool IsForwardDeclaration => Body == null;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (ReturnType != null) yield return ReturnType;
                foreach (var parameter in Parameters) yield return parameter;
                if (Body != null) yield return Body;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitFunctionDeclaration(this);
    }

    /// <summary>One parameter in a function's parameter list.</summary>
    public sealed class ParameterNode : GlslNode
    {
        public ParameterNode(TextSpan span, IEnumerable<string> qualifiers, TypeNameNode type, string name,
            IEnumerable<ArrayRankNode> arrayRanks, InitializerNode defaultValue) : base(span)
        {
            Qualifiers = Freeze(qualifiers);
            Type = type;
            Name = name ?? string.Empty;
            ArrayRanks = Freeze(arrayRanks);
            DefaultValue = defaultValue;
        }

        public override GlslNodeKind Kind => GlslNodeKind.Parameter;

        /// <summary>E.g. "in", "out", "inout", "const" — GLSL parameters have no "uniform"
        /// qualifier (unlike HLSL), since GLSL has no per-parameter binding concept.</summary>
        public IReadOnlyList<string> Qualifiers { get; }

        public TypeNameNode Type { get; }

        /// <summary>May legitimately be empty — a prototype-only parameter is valid GLSL and
        /// isn't a diagnostic.</summary>
        public string Name { get; }

        public IReadOnlyList<ArrayRankNode> ArrayRanks { get; }

        /// <summary>A default-value initializer; GLSL has no standard default-parameter-value
        /// syntax, so this is always null today — kept for AST-shape symmetry with
        /// <see cref="VariableDeclaratorNode.Initializer"/> and in case a future phase recognizes
        /// a vendor extension.</summary>
        public InitializerNode DefaultValue { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Type != null) yield return Type;
                foreach (var rank in ArrayRanks) yield return rank;
                if (DefaultValue != null) yield return DefaultValue;
            }
        }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitParameter(this);
        }
    }
}