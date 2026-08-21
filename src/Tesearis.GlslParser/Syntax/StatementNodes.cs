using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    public sealed class BlockStatementNode : GlslNode
    {
        public BlockStatementNode(TextSpan span, IEnumerable<GlslNode> statements) : base(span)
        {
            Statements = Freeze(statements);
        }

        public override GlslNodeKind Kind => GlslNodeKind.Block;

        /// <summary>Statement nodes in source order, interleaved with <see cref="ErrorNode"/>
        /// wherever a statement couldn't be recognized at all.</summary>
        public IReadOnlyList<GlslNode> Statements { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                foreach (var statement in Statements) yield return statement;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitBlock(this);
    }

    /// <summary>A bare expression used as a statement, e.g. <c>foo();</c> or <c>x = 1;</c>.</summary>
    public sealed class ExpressionStatementNode : GlslNode
    {
        public ExpressionStatementNode(TextSpan span, GlslNode expression) : base(span)
        {
            Expression = expression;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ExpressionStatement;

        public GlslNode Expression { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Expression != null) yield return Expression;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitExpressionStatement(this);
    }

    /// <summary>A local variable declaration statement, e.g. <c>vec3 p = a + b;</c>. Reuses the
    /// same qualifier/type/declarator-list shape as <see cref="GlobalVariableDeclarationNode"/>.</summary>
    public sealed class DeclarationStatementNode : GlslNode
    {
        public DeclarationStatementNode(TextSpan span, IEnumerable<string> qualifiers, TypeNameNode type,
            IEnumerable<VariableDeclaratorNode> declarators) : base(span)
        {
            Qualifiers = Freeze(qualifiers);
            Type = type;
            Declarators = Freeze(declarators);
        }

        public override GlslNodeKind Kind => GlslNodeKind.DeclarationStatement;

        /// <summary>Canonical qualifier texts (e.g. "const"), source order.</summary>
        public IReadOnlyList<string> Qualifiers { get; }

        public TypeNameNode Type { get; }

        /// <summary>Always at least one entry.</summary>
        public IReadOnlyList<VariableDeclaratorNode> Declarators { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Type != null) yield return Type;
                foreach (var declarator in Declarators) yield return declarator;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitDeclarationStatement(this);
    }

    /// <summary>An <c>if (condition) then [else elseStatement]</c> statement.</summary>
    public sealed class IfStatementNode : GlslNode
    {
        public IfStatementNode(TextSpan span, GlslNode condition, GlslNode thenStatement, GlslNode elseStatement) : base(span)
        {
            Condition = condition;
            Then = thenStatement;
            Else = elseStatement;
        }

        public override GlslNodeKind Kind => GlslNodeKind.IfStatement;

        public GlslNode Condition { get; }
        public GlslNode Then { get; }

        /// <summary>Nullable — absent when there's no <c>else</c> clause.</summary>
        public GlslNode Else { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Condition != null) yield return Condition;
                if (Then != null) yield return Then;
                if (Else != null) yield return Else;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitIfStatement(this);
    }

    /// <summary>A classic C-style <c>for (initializer; condition; incrementor) body</c> loop. Any
    /// of the three head clauses may be omitted (<c>for (;;)</c> is legal).</summary>
    public sealed class ForStatementNode : GlslNode
    {
        public ForStatementNode(TextSpan span, GlslNode initializer, GlslNode condition, GlslNode incrementor, GlslNode body)
            : base(span)
        {
            Initializer = initializer;
            Condition = condition;
            Incrementor = incrementor;
            Body = body;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ForStatement;

        /// <summary>A <see cref="DeclarationStatementNode"/> or <see cref="ExpressionStatementNode"/>; null when omitted.</summary>
        public GlslNode Initializer { get; }

        public GlslNode Condition { get; }
        public GlslNode Incrementor { get; }
        public GlslNode Body { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Initializer != null) yield return Initializer;
                if (Condition != null) yield return Condition;
                if (Incrementor != null) yield return Incrementor;
                if (Body != null) yield return Body;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitForStatement(this);
    }

    /// <summary>A <c>while (condition) body</c> loop.</summary>
    public sealed class WhileStatementNode : GlslNode
    {
        public WhileStatementNode(TextSpan span, GlslNode condition, GlslNode body) : base(span)
        {
            Condition = condition;
            Body = body;
        }

        public override GlslNodeKind Kind => GlslNodeKind.WhileStatement;

        public GlslNode Condition { get; }
        public GlslNode Body { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Condition != null) yield return Condition;
                if (Body != null) yield return Body;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitWhileStatement(this);
    }

    /// <summary>A <c>do body while (condition);</c> loop.</summary>
    public sealed class DoStatementNode : GlslNode
    {
        public DoStatementNode(TextSpan span, GlslNode body, GlslNode condition) : base(span)
        {
            Body = body;
            Condition = condition;
        }

        public override GlslNodeKind Kind => GlslNodeKind.DoStatement;

        public GlslNode Body { get; }
        public GlslNode Condition { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Body != null) yield return Body;
                if (Condition != null) yield return Condition;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitDoStatement(this);
    }

    /// <summary>A <c>switch (expression) { sections... }</c> statement (GLSL ES 3.00+/desktop 1.30+).</summary>
    public sealed class SwitchStatementNode : GlslNode
    {
        private readonly IReadOnlyList<GlslNode> _sections;

        public SwitchStatementNode(TextSpan span, GlslNode expression, IEnumerable<GlslNode> sections) : base(span)
        {
            Expression = expression;
            _sections = Freeze(sections);
        }

        public override GlslNodeKind Kind => GlslNodeKind.SwitchStatement;

        public GlslNode Expression { get; }

        /// <summary><see cref="SwitchSectionNode"/> entries, interleaved with <see cref="ErrorNode"/>
        /// wherever a section couldn't be recognized.</summary>
        public IReadOnlyList<GlslNode> Sections => _sections;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Expression != null) yield return Expression;
                foreach (var section in _sections) yield return section;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitSwitchStatement(this);
    }

    /// <summary>One or more stacked <c>case</c>/<c>default</c> labels sharing a single fallthrough
    /// statement list, e.g. <c>case 1: case 2: foo(); break;</c>.</summary>
    public sealed class SwitchSectionNode : GlslNode
    {
        private readonly IReadOnlyList<SwitchLabelNode> _labels;
        private readonly IReadOnlyList<GlslNode> _statements;

        public SwitchSectionNode(TextSpan span, IEnumerable<SwitchLabelNode> labels, IEnumerable<GlslNode> statements)
            : base(span)
        {
            _labels = Freeze(labels);
            _statements = Freeze(statements);
        }

        public override GlslNodeKind Kind => GlslNodeKind.SwitchSection;

        /// <summary>Always at least one entry.</summary>
        public IReadOnlyList<SwitchLabelNode> Labels => _labels;

        public IReadOnlyList<GlslNode> Statements => _statements;

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                foreach (var label in _labels) yield return label;
                foreach (var statement in _statements) yield return statement;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitSwitchSection(this);
    }

    /// <summary>One <c>case value:</c> or <c>default:</c> label.</summary>
    public sealed class SwitchLabelNode : GlslNode
    {
        public SwitchLabelNode(TextSpan span, GlslNode value, bool isDefault) : base(span)
        {
            Value = value;
            IsDefault = isDefault;
        }

        public override GlslNodeKind Kind => GlslNodeKind.SwitchLabel;

        /// <summary>The case value expression; null for a <c>default:</c> label.</summary>
        public GlslNode Value { get; }

        public bool IsDefault { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Value != null) yield return Value;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitSwitchLabel(this);
    }

    /// <summary>A <c>return [expression];</c> statement.</summary>
    public sealed class ReturnStatementNode : GlslNode
    {
        public ReturnStatementNode(TextSpan span, GlslNode expression) : base(span)
        {
            Expression = expression;
        }

        public override GlslNodeKind Kind => GlslNodeKind.ReturnStatement;

        /// <summary>Nullable — a bare <c>return;</c> is legal for a <c>void</c> function.</summary>
        public GlslNode Expression { get; }

        public override IEnumerable<GlslNode> Children
        {
            get
            {
                if (Expression != null) yield return Expression;
            }
        }

        public override void Accept(GlslVisitor visitor) => visitor.VisitReturnStatement(this);
    }

    /// <summary>A <c>discard;</c> statement (fragment-shader-only kill).</summary>
    public sealed class DiscardStatementNode : GlslNode
    {
        public DiscardStatementNode(TextSpan span) : base(span)
        {
        }

        public override GlslNodeKind Kind => GlslNodeKind.DiscardStatement;

        public override void Accept(GlslVisitor visitor) => visitor.VisitDiscardStatement(this);
    }

    /// <summary>A <c>break;</c> statement.</summary>
    public sealed class BreakStatementNode : GlslNode
    {
        public BreakStatementNode(TextSpan span) : base(span)
        {
        }

        public override GlslNodeKind Kind => GlslNodeKind.BreakStatement;

        public override void Accept(GlslVisitor visitor) => visitor.VisitBreakStatement(this);
    }

    /// <summary>A <c>continue;</c> statement.</summary>
    public sealed class ContinueStatementNode : GlslNode
    {
        public ContinueStatementNode(TextSpan span) : base(span)
        {
        }

        public override GlslNodeKind Kind => GlslNodeKind.ContinueStatement;

        public override void Accept(GlslVisitor visitor) => visitor.VisitContinueStatement(this);
    }

    /// <summary>A bare <c>;</c> with no content.</summary>
    public sealed class EmptyStatementNode : GlslNode
    {
        public EmptyStatementNode(TextSpan span) : base(span)
        {
        }

        public override GlslNodeKind Kind => GlslNodeKind.EmptyStatement;

        public override void Accept(GlslVisitor visitor) => visitor.VisitEmptyStatement(this);
    }
}
