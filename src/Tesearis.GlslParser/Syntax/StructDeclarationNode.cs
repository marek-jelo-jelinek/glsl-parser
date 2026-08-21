using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A <c>struct Name { fields... };</c> declaration.</summary>
    public sealed class StructDeclarationNode : GlslNode
    {
        private readonly IReadOnlyList<GlslNode> _fields;

        public StructDeclarationNode(TextSpan span, string name, IEnumerable<GlslNode> fields, bool isMissingBody) : base(span)
        {
            Name = name ?? string.Empty;
            _fields = Freeze(fields);
            IsMissingBody = isMissingBody;
        }

        public override GlslNodeKind Kind => GlslNodeKind.StructDeclaration;

        /// <summary>Empty when the struct name token was missing.</summary>
        public string Name { get; }

        /// <summary><see cref="StructFieldNode"/> entries in source order, interleaved with
        /// <see cref="ErrorNode"/> wherever a member couldn't be recognized at all.</summary>
        public IReadOnlyList<GlslNode> Fields => _fields;

        /// <summary>True only when the opening <c>{</c> itself was never found (in which case
        /// <see cref="Fields"/> is empty) — junk inside an existing <c>{}</c> instead surfaces as
        /// <see cref="ErrorNode"/> entries in <see cref="Fields"/>.</summary>
        public bool IsMissingBody { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                foreach (var field in _fields) yield return field;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitStructDeclaration(this);
    }

    /// <summary>One <c>Type name[, name2, ...];</c> member line inside a struct body. GLSL struct
    /// members have no modifiers, semantics, or default initializers (unlike HLSL) — this only
    /// exists because a member can still declare more than one name and carry array ranks.</summary>
    public sealed class StructFieldNode : GlslNode
    {
        private readonly IReadOnlyList<VariableDeclaratorNode> _declarators;

        public StructFieldNode(TextSpan span, TypeNameNode type, IEnumerable<VariableDeclaratorNode> declarators) : base(span)
        {
            Type = type;
            _declarators = Freeze(declarators);
        }

        public override GlslNodeKind Kind => GlslNodeKind.StructField;

        public TypeNameNode Type { get; }

        /// <summary>Always at least one entry — an unparseable declarator name still yields a
        /// synthetic declarator with an empty <see cref="VariableDeclaratorNode.Name"/>.</summary>
        public IReadOnlyList<VariableDeclaratorNode> Declarators => _declarators;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Type != null) yield return Type;
                foreach (var declarator in _declarators) yield return declarator;
            }
        }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitStructField(this);
        }
    }
}