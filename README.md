# Tesearis.GlslParser

Standalone GLSL/GLSL ES lexer, preprocessor and syntax tree for shader source.

`Tesearis.GlslParser` parses GLSL source — either a whole standalone file or a region embedded inside a document (e.g. a
ShaderLab `GLSLPROGRAM`/`GLSLINCLUDE` block) — into an immutable, strongly-typed AST for static analysis and
diagnostics tooling. It's a genuinely independent implementation with no runtime dependencies at all, so it stays
consumable entirely on its own.

## Target language

GLSL ES 1.00 and GLSL ES 3.00, plus a compatible desktop GLSL ~1.20/1.50 subset — the versions commonly targeted by
embedded `GLSLPROGRAM`/`GLSLINCLUDE`-style ShaderLab blocks. This is modeled as a plain superset with no
dialect gating: every keyword/construct from any of those profiles is accepted uniformly, rather than being
version-gated.

## Features

- **Zero dependencies**: no runtime dependencies at all.
- **Standalone and embeddable**: parses a whole `.glsl`/`.vert`/`.frag` file directly, or a substring embedded inside a document.
- **Full core grammar**: structs, interface blocks (uniform/buffer/in/out blocks), layout qualifiers, precision
  statements, functions, and full statement/expression parsing inside function bodies.
- **Real preprocessor**: genuine `#define`/`#undef` macro expansion, `#if`/`#ifdef`/`#ifndef`/`#elif`/`#else`/`#endif`
  conditional evaluation, and GLSL's `#version`/`#extension` directives (recognized structurally, not interpreted —
  see below).
- **Best-effort recovery**: never throws on malformed source; it returns a (possibly partial) tree plus a full
  diagnostics list.
- **Targeted**: `netstandard2.0` (for use in older/.NET-Framework-era tooling) and `net8.0`.

## What this library does *not* do

- It never reads files from disk.
- It never resolves `#include` targets.
- It doesn't evaluate `#version`/`#extension`/predefined macros like `GL_ES` — what those actually enable is
  environment-provided information (the GLSL compiler's own behavior), which is out of scope for this library.
  They're surfaced structurally on the AST (`CompilationUnitNode.Version`/`.Extensions`) for a caller to interpret.
- No C-style cast syntax exists in core GLSL, so this parser has no `CastExpressionNode` at all — type conversion is
  parsed as ordinary constructor-call syntax (`float(x)`, `vec3(x)`), which `InvocationExpressionNode` already covers.

## Usage

### Parsing a standalone file

```csharp
using Tesearis.GlslParser.Parsing;
using Tesearis.GlslParser.Syntax;

GlslParseResult result = Glsl.Parse(sourceText, "shader.glsl");

if (result.HasErrors)
{
    foreach (var diagnostic in result.Diagnostics)
    {
        Console.WriteLine(diagnostic);
    }
}

var compilationUnit = (CompilationUnitNode)result.Root;
foreach (var declaration in compilationUnit.Declarations)
{
    Console.WriteLine(declaration.Kind);
}
```

`Glsl.Parse` never throws on malformed input — it always returns a (possibly partial) tree in `result.Root` alongside `result.Diagnostics`.

### Parsing an embedded region

Use `Glsl.ParseEmbedded` when the GLSL source is a substring of a larger document (e.g. a ShaderLab
`GLSLPROGRAM` block). Spans and diagnostics are reported in terms of the *outer* document, using the offset/line
where the embedded block starts:

```csharp
GlslParseResult result = Glsl.ParseEmbedded(
    body: glslBlockText,
    baseOffset: glslBlockStartOffset,
    fileName: "MyShader.shader",
    baseLine: glslBlockStartLine);
```

### Walking the syntax tree

```csharp
using System.Linq;

var functions = result.Root.DescendantsAndSelf().OfType<FunctionDeclarationNode>();
```

For more structured traversal, subclass `GlslVisitor` and override the node kinds you care about:

```csharp
class FunctionCollector : GlslVisitor
{
    public List<FunctionDeclarationNode> Functions { get; } = new();

    public override void VisitFunctionDeclaration(FunctionDeclarationNode node)
    {
        Functions.Add(node);
        base.DefaultVisit(node);
    }
}

var collector = new FunctionCollector();
collector.Visit(result.Root);
```

To inspect the whole tree at a glance, `GlslTreeDumper.Dump` renders it as indented text:

```csharp
string dump = GlslTreeDumper.Dump(result.Root, result.Source);
```

### Diagnostics

```csharp
using Tesearis.GlslParser.Diagnostics;

foreach (Diagnostic diagnostic in result.Diagnostics)
{
    Console.WriteLine(diagnostic); // "shader.glsl(3,10): error GL0203: ..."
}
```

## Advanced: the parsing pipeline

`Glsl.Parse`/`Glsl.ParseEmbedded` are the entry points almost every consumer wants, but the three
stages behind them are public too, for callers who need to drive the pipeline directly — e.g.
tokenizing without parsing, or running the preprocessor over one file's tokens before parsing a
different, already-expanded token stream:

```csharp
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Lexing;
using Tesearis.GlslParser.Parsing;
using Tesearis.GlslParser.Preprocessing;
using Tesearis.GlslParser.Text;

var source = new SourceText(sourceText, "shader.glsl");
var diagnostics = new DiagnosticSink(source);

var tokens = new Lexer(source, diagnostics).Tokenize();

var preprocessor = new Preprocessor(source, diagnostics);
tokens = preprocessor.Process(tokens);
// preprocessor.Includes / .Pragmas / .Version / .Extensions are now populated.

var parser = new Parser(source, tokens, diagnostics);
var unit = parser.ParseCompilationUnit(preprocessor.Pragmas, preprocessor.Version, preprocessor.Extensions);
```

- `Lexer.Tokenize()` turns source text into a flat `List<Token>`.
- `Preprocessor.Process(tokens)` applies macro expansion and conditional compilation, returning a
  transformed token list with directives stripped and dead branches dropped.
- `Parser.ParseCompilationUnit(...)` runs the declaration/statement grammar over a token list.
- `Token` is a mutable struct (`Kind`, `Span`, `ValueSpan`, `IntegerValue`, `FloatValue`, etc.) —
  it's a lexer/parser implementation detail exposed for this advanced use, so treat it with normal
  struct-copy-semantics care rather than reference semantics.
- `GlslKeywords` classifies identifier-shaped lexemes (`IsKeyword`, `IsTypeKeyword`,
  `IsQualifierKeyword`, and friends) — useful if you're walking a raw token list yourself.

`Glsl.Parse` is exactly this pipeline wired together, so reach for the pipeline stages directly
only when you need to intercept or reuse an intermediate step.

## Building & testing

```
dotnet build Tesearis.GlslParser.slnx
dotnet test Tesearis.GlslParser.slnx
```

## License

MIT — see [LICENSE](LICENSE).
