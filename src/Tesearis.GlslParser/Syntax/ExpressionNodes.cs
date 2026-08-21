using System.Collections.Generic;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>A literal token used as an expression: an integer/float literal, or the
    /// contextual boolean literals <c>true</c>/<c>false</c> (not real keywords in this lexer's
    /// table — matched by identifier text). Core GLSL has no string literals in expression
    /// position, so this never wraps a string.</summary>
    public sealed class LiteralExpressionNode : GlslNode
    {
        public LiteralExpressionNode(TextSpan span, GlslTokenKind tokenKind, string text, ulong integerValue,
            double floatValue, NumericLiteralSuffix numericSuffix, bool isHex) : base(span)
        {
            TokenKind = tokenKind;
            Text = text ?? string.Empty;
            IntegerValue = integerValue;
            FloatValue = floatValue;
            NumericSuffix = numericSuffix;
            IsHex = isHex;
        }

        public override GlslNodeKind Kind => GlslNodeKind.LiteralExpression;

        /// <summary>The lexical kind backing this literal: <c>IntegerLiteral</c>,
        /// <c>FloatLiteral</c>, or <c>Identifier</c> for a contextual <c>true</c>/<c>false</c>.</summary>
        public GlslTokenKind TokenKind { get; }

        /// <summary>Raw source text, e.g. <c>"3.14"</c>, <c>"true"</c>.</summary>
        public string Text { get; }

        public ulong IntegerValue { get; }
        public double FloatValue { get; }
        public NumericLiteralSuffix NumericSuffix { get; }
        public bool IsHex { get; }

        public bool IsBooleanLiteral => TokenKind == GlslTokenKind.Identifier;
        public bool BooleanValue => Text == "true";

        public override void Accept(GlslVisitor visitor) => visitor.VisitLiteralExpression(this);
    }

    /// <summary>A bare name reference — a variable/function name, or a built-in type name used as
    /// a constructor call's callee (e.g. the <c>vec4</c> in <c>vec4(1.0, 2.0, 3.0, 4.0)</c> — the
    /// syntax GLSL uses for type conversion, since it has no C-style cast).</summary>
    public sealed class IdentifierExpressionNode : GlslNode
    {
        public IdentifierExpressionNode(TextSpan span, string name) : base(span)
        {
            Name = name ?? string.Empty;
        }

        public override GlslNodeKind Kind => GlslNodeKind.IdentifierExpression;

        public string Name { get; }

        public override void Accept(GlslVisitor visitor) => visitor.VisitIdentifierExpression(this);
    }

    /// <summary>An explicitly parenthesized <c>(expr)</c> — kept as its own node (rather than
    /// discarded) so the tree reflects the source's explicit grouping. Unlike HLSL, GLSL has no
    /// competing "is this a cast?" reading for a parenthesized construct — core GLSL has no
    /// C-style cast syntax at all — so this is the only shape a parenthesized expression ever takes.</summary>
    public sealed class ParenthesizedExpressionNode : GlslNode
    {
        public ParenthesizedExpressionNode(TextSpan span, GlslNode expression) : base(span)
        {
            Expression = expression;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ParenthesizedExpression;

        public GlslNode Expression { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Expression != null) yield return Expression;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitParenthesizedExpression(this);
    }

    /// <summary>A prefix (<c>!x</c>, <c>~x</c>, <c>-x</c>, <c>+x</c>, <c>++x</c>, <c>--x</c>) or
    /// postfix (<c>x++</c>, <c>x--</c>) unary operator application.</summary>
    public sealed class UnaryExpressionNode : GlslNode
    {
        public UnaryExpressionNode(TextSpan span, GlslTokenKind operatorKind, GlslNode operand, bool isPostfix) : base(span)
        {
            OperatorKind = operatorKind;
            Operand = operand;
            IsPostfix = isPostfix;
        }

        public override GlslNodeKind Kind => GlslNodeKind.UnaryExpression;

        public GlslTokenKind OperatorKind { get; }
        public GlslNode Operand { get; }
        public bool IsPostfix { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Operand != null) yield return Operand;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitUnaryExpression(this);
    }

    /// <summary>A binary operator application. One node kind covers every precedence level
    /// (logical/bitwise/equality/relational/shift/additive/multiplicative) — <see cref="OperatorKind"/>
    /// carries the actual operator token.</summary>
    public sealed class BinaryExpressionNode : GlslNode
    {
        public BinaryExpressionNode(TextSpan span, GlslNode left, GlslTokenKind operatorKind, GlslNode right) : base(span)
        {
            Left = left;
            OperatorKind = operatorKind;
            Right = right;
        }

        public override GlslNodeKind Kind => GlslNodeKind.BinaryExpression;

        public GlslNode Left { get; }
        public GlslTokenKind OperatorKind { get; }
        public GlslNode Right { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Left != null) yield return Left;
                if (Right != null) yield return Right;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitBinaryExpression(this);
    }

    /// <summary>A ternary <c>condition ? whenTrue : whenFalse</c> expression.</summary>
    public sealed class ConditionalExpressionNode : GlslNode
    {
        public ConditionalExpressionNode(TextSpan span, GlslNode condition, GlslNode whenTrue, GlslNode whenFalse) : base(span)
        {
            Condition = condition;
            WhenTrue = whenTrue;
            WhenFalse = whenFalse;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ConditionalExpression;

        public GlslNode Condition { get; }
        public GlslNode WhenTrue { get; }
        public GlslNode WhenFalse { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Condition != null) yield return Condition;
                if (WhenTrue != null) yield return WhenTrue;
                if (WhenFalse != null) yield return WhenFalse;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitConditionalExpression(this);
    }

    /// <summary>An assignment <c>target op= value</c> (<c>=</c>, <c>+=</c>, <c>-=</c>, ... ).
    /// <see cref="Target"/> isn't grammatically restricted to lvalue-shaped expressions — this
    /// parser doesn't validate lvalue-ness, matching its "no semantic analysis" scope.</summary>
    public sealed class AssignmentExpressionNode : GlslNode
    {
        public AssignmentExpressionNode(TextSpan span, GlslNode target, GlslTokenKind operatorKind, GlslNode value) : base(span)
        {
            Target = target;
            OperatorKind = operatorKind;
            Value = value;
        }

        public override GlslNodeKind Kind => GlslNodeKind.AssignmentExpression;

        public GlslNode Target { get; }
        public GlslTokenKind OperatorKind { get; }
        public GlslNode Value { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Target != null) yield return Target;
                if (Value != null) yield return Value;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitAssignmentExpression(this);
    }

    /// <summary>A call: <c>callee(arguments...)</c>. Covers function calls AND type constructor
    /// syntax (<c>vec4(1.0, 2.0, 3.0, 4.0)</c>) uniformly, since GLSL uses identical syntax for
    /// both and this parser has no symbol table to distinguish them — and, since GLSL has no
    /// separate cast syntax at all, this is also how every explicit type conversion is spelled
    /// (e.g. <c>float(intValue)</c>).</summary>
    public sealed class InvocationExpressionNode : GlslNode
    {
        private readonly IReadOnlyList<GlslNode> _arguments;

        public InvocationExpressionNode(TextSpan span, GlslNode callee, IEnumerable<GlslNode> arguments) : base(span)
        {
            Callee = callee;
            _arguments = Freeze(arguments);
        }

        public override GlslNodeKind Kind => GlslNodeKind.InvocationExpression;

        public GlslNode Callee { get; }

        public IReadOnlyList<GlslNode> Arguments => _arguments;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Callee != null) yield return Callee;
                foreach (var argument in _arguments) yield return argument;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitInvocationExpression(this);
    }

    /// <summary>An index: <c>target[index]</c>.</summary>
    public sealed class ElementAccessExpressionNode : GlslNode
    {
        public ElementAccessExpressionNode(TextSpan span, GlslNode target, GlslNode index) : base(span)
        {
            Target = target;
            Index = index;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ElementAccessExpression;

        public GlslNode Target { get; }
        public GlslNode Index { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Target != null) yield return Target;
                if (Index != null) yield return Index;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitElementAccessExpression(this);
    }

    /// <summary>A member access: <c>target.name</c> — covers both struct-field access and
    /// vector-swizzle syntax (<c>v.xyz</c>) uniformly; distinguishing them needs type information
    /// this parser doesn't have.</summary>
    public sealed class MemberAccessExpressionNode : GlslNode
    {
        public MemberAccessExpressionNode(TextSpan span, GlslNode target, string memberName) : base(span)
        {
            Target = target;
            MemberName = memberName ?? string.Empty;
        }

        public override GlslNodeKind Kind => GlslNodeKind.MemberAccessExpression;

        public GlslNode Target { get; }
        public string MemberName { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Target != null) yield return Target;
            }
        }

        public override void Accept(GlslVisitor visitor)
        {
            visitor.VisitMemberAccessExpression(this);
        }
    }
}
