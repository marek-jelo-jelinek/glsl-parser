using Tesearis.GlslParser.Text;

namespace Tesearis.GlslParser.Diagnostics
{
    public enum DiagnosticSeverity
    {
        /// <summary>Informational only, e.g. an unrecognized-but-ignored preprocessor directive.</summary>
        Info,

        /// <summary>Something is likely wrong (e.g. a macro redefinition with a differing body),
        /// but parsing continues with a reasonable fallback.</summary>
        Warning,

        /// <summary>Malformed input that this best-effort parser still recovers from - it never
        /// throws, so "Error" here means "the resulting tree may be incomplete or synthesized".</summary>
        Error
    }

    /// <summary>Stable identifiers so callers can filter or suppress specific messages.</summary>
    public static class DiagnosticIds
    {
        // Lexer (GL0001–GL0099)
        public const string UnrecognizedCharacter = "GL0001";
        public const string UnterminatedBlockComment = "GL0002";
        public const string UnterminatedString = "GL0003";
        public const string InvalidNumericLiteral = "GL0004";

        // Preprocessor (GL0100–GL0199)
        public const string MacroRedefinition = "GL0100";
        public const string MalformedMacroDefinition = "GL0101";
        public const string MalformedUndefDirective = "GL0102";
        public const string MacroArgumentCountMismatch = "GL0103";
        public const string UnterminatedMacroInvocation = "GL0104";
        public const string RecursiveMacroExpansionLimitExceeded = "GL0105";
        public const string MalformedStringizeOperator = "GL0106";
        public const string MalformedConditionalDirective = "GL0107";
        public const string MalformedDefinedOperator = "GL0108";
        public const string MalformedConstantExpression = "GL0109";
        public const string DivisionByZeroInConstantExpression = "GL0110";
        public const string UnbalancedElif = "GL0111";
        public const string UnbalancedElse = "GL0112";
        public const string UnbalancedEndIf = "GL0113";
        public const string ElifOrElseAfterElse = "GL0114";
        public const string UnterminatedConditional = "GL0115";
        public const string MalformedInclude = "GL0116";
        public const string UnknownPreprocessorDirective = "GL0117";
        public const string MalformedTokenPaste = "GL0118";
        public const string PreprocessorErrorDirective = "GL0119";
        public const string PreprocessorWarningDirective = "GL0120";
        public const string MalformedLineDirective = "GL0121";
        public const string MalformedVersionDirective = "GL0122";
        public const string VersionDirectiveNotFirst = "GL0123";
        public const string MalformedExtensionDirective = "GL0124";
        public const string IntegerOverflowInConstantExpression = "GL0125";

        // Declaration parsing (GL0200–GL0299)
        public const string ExpectedToken = "GL0200";
        public const string UnexpectedToken = "GL0201";
        public const string ExpectedDeclaration = "GL0202";
        public const string MalformedStructDeclaration = "GL0203";
        public const string UnterminatedStruct = "GL0204";
        public const string MalformedVariableDeclaration = "GL0207";
        public const string MalformedSemantic = "GL0210";
        public const string MalformedFunctionDeclaration = "GL0211";
        public const string UnterminatedParameterList = "GL0212";
        public const string MalformedLayoutQualifier = "GL0213";
        public const string MalformedArrayRank = "GL0215";
        public const string MissingTypeName = "GL0216";
        public const string UnexpectedEndOfFile = "GL0217";
        public const string MalformedInterfaceBlock = "GL0218";
        public const string UnterminatedInterfaceBlock = "GL0219";
        public const string MalformedPrecisionStatement = "GL0220";

        // Statement/expression parsing (GL0300–GL0399)
        public const string ExpectedExpression = "GL0300";
        public const string ExpectedStatement = "GL0301";
        public const string UnterminatedBlock = "GL0302";
        public const string MalformedSwitchLabel = "GL0303";
        public const string RecursionLimitExceeded = "GL0304";

        // Semantic analysis (GL0400–GL0499) — reserved for a future semantic-analysis layer.
    }

    public sealed class Diagnostic
    {
        public Diagnostic(DiagnosticSeverity severity, string id, string message, TextSpan span, SourceText source)
        {
            Severity = severity;
            Id = id;
            Message = message ?? string.Empty;
            Span = span;
            Source = source;
        }

        public DiagnosticSeverity Severity { get; }
        public string Id { get; }
        public string Message { get; }
        public TextSpan Span { get; }
        public SourceText Source { get; }

        public LinePosition Position => Source?.GetLinePosition(Span.Start) ?? new LinePosition(0, 0);

        public string FileName => Source?.GetFileName(Span.Start) ?? Source?.FileName ?? "<unknown>";

        public override string ToString()
        {
            var file = FileName;
            var pos = Position;
            var severity = Severity.ToString().ToLowerInvariant();
            return file + "(" + pos.Line + "," + pos.Column + "): " + severity + " " + Id + ": " + Message;
        }
    }
}
