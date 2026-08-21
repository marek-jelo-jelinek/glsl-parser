using System.Collections.Generic;
using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Syntax
{
    /// <summary>
    /// Represents a <c>#pragma</c> directive recognized during preprocessing and preserved on the
    /// AST — GLSL has no standard pragmas, but various compilers accept
    /// implementation-specific ones (e.g. <c>#pragma STDGL invariant(all)</c>).
    /// </summary>
    public sealed class PragmaDirectiveNode : GlslNode
    {
        public PragmaDirectiveNode(TextSpan span, int line, string name, IEnumerable<string> arguments,
            IEnumerable<TextSpan> argumentSpans, string rawText) : base(span)
        {
            Line = line;
            Name = name ?? string.Empty;
            Arguments = Freeze(arguments);
            ArgumentSpans = Freeze(argumentSpans);
            RawText = rawText ?? string.Empty;
        }

        public override GlslNodeKind Kind => GlslNodeKind.PragmaDirective;

        /// <summary>1-based line number where the pragma directive appears in source.</summary>
        public int Line { get; }

        /// <summary>The pragma verb or name, e.g. <c>STDGL</c>, <c>optimize</c>, <c>debug</c>.</summary>
        public string Name { get; }

        /// <summary>Tokenized argument strings following the pragma name.</summary>
        public IReadOnlyList<string> Arguments { get; }

        /// <summary>Source spans for each tokenized argument in <see cref="Arguments"/>.</summary>
        public IReadOnlyList<TextSpan> ArgumentSpans { get; }

        /// <summary>The unparsed body/directive text as written in source.</summary>
        public string RawText { get; }

        public override void Accept(GlslVisitor visitor) => visitor.VisitPragmaDirective(this);
    }
}
