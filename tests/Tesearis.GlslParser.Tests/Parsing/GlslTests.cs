using System.Linq;
using Tesearis.GlslParser.Diagnostics;
using Tesearis.GlslParser.Parsing;
using Tesearis.GlslParser.Syntax;
using NUnit.Framework;

namespace Tesearis.GlslParser.Tests.Parsing
{
    /// <summary>End-to-end tests over the public <see cref="Glsl.Parse(string, string)"/> entry
    /// point, using real-shaped GLSL snippets rather than synthetic single-construct inputs.</summary>
    [TestFixture]
    public class GlslTests
    {
        [Test]
        public void EsOneDotZeroVertexShaderParsesCleanly()
        {
            const string source = @"attribute vec4 a_position;
attribute vec2 a_texcoord;
varying vec2 v_texcoord;
uniform mat4 u_mvp;

void main()
{
    gl_Position = u_mvp * a_position;
    v_texcoord = a_texcoord;
}";
            var result = Glsl.Parse(source, "vert.glsl");

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            var unit = (CompilationUnitNode)result.Root;

            // 4 global variable declarations + 1 function.
            Assert.AreEqual(5, unit.Declarations.Count);

            var globals = unit.Declarations.OfType<GlobalVariableDeclarationNode>().ToList();
            Assert.AreEqual(4, globals.Count);
            Assert.IsTrue(globals[0].Qualifiers.Contains("attribute"));
            Assert.AreEqual("vec4", globals[0].Type.Name);
            Assert.AreEqual("a_position", globals[0].Declarators[0].Name);

            var main = unit.Declarations.OfType<FunctionDeclarationNode>().Single();
            Assert.AreEqual("main", main.Name);
            Assert.AreEqual("void", main.ReturnType.Name);
            Assert.AreEqual(0, main.Parameters.Count);
            Assert.IsFalse(main.IsForwardDeclaration);

            var body = (BlockStatementNode)main.Body;
            Assert.AreEqual(2, body.Statements.Count);

            var firstAssign = (AssignmentExpressionNode)((ExpressionStatementNode)body.Statements[0]).Expression;
            Assert.AreEqual("gl_Position", ((IdentifierExpressionNode)firstAssign.Target).Name);
            var rhs = (BinaryExpressionNode)firstAssign.Value;
            Assert.AreEqual("u_mvp", ((IdentifierExpressionNode)rhs.Left).Name);
            Assert.AreEqual("a_position", ((IdentifierExpressionNode)rhs.Right).Name);
        }

        [Test]
        public void EsThreeDotZeroFragmentShaderWithLayoutAndUniformBlockParsesCleanly()
        {
            const string source = @"#version 300 es
precision highp float;

layout(std140, binding = 0) uniform PerFrame
{
    mat4 u_viewProj;
    vec3 u_cameraPos;
} perFrame;

layout(location = 0) in vec2 v_uv;
layout(location = 0) out vec4 fragColor;
uniform sampler2D u_tex;

void main()
{
    vec4 texel = texture(u_tex, v_uv);
    fragColor = vec4(texel.rgb * perFrame.u_cameraPos.x, texel.a);
}";
            var result = Glsl.Parse(source, "frag.glsl");

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            var unit = (CompilationUnitNode)result.Root;

            Assert.IsNotNull(unit.Version);
            Assert.AreEqual(300, unit.Version.Number);
            Assert.AreEqual("es", unit.Version.Profile);

            var precision = unit.Declarations.OfType<PrecisionDeclarationNode>().Single();
            Assert.AreEqual("highp", precision.PrecisionQualifier);
            Assert.AreEqual("float", precision.Type.Name);

            var block = unit.Declarations.OfType<InterfaceBlockDeclarationNode>().Single();
            Assert.AreEqual("PerFrame", block.BlockName);
            Assert.IsTrue(block.Qualifiers.Contains("uniform"));
            Assert.IsNotNull(block.LayoutQualifier);
            Assert.AreEqual(2, block.LayoutQualifier.Arguments.Count);
            Assert.AreEqual("std140", block.LayoutQualifier.Arguments[0].Identifier);
            Assert.IsNull(block.LayoutQualifier.Arguments[0].Value);
            Assert.AreEqual("binding", block.LayoutQualifier.Arguments[1].Identifier);
            Assert.IsNotNull(block.LayoutQualifier.Arguments[1].Value);
            Assert.AreEqual(2, block.Fields.Count);
            Assert.AreEqual("perFrame", block.InstanceName);

            var inVar = unit.Declarations.OfType<GlobalVariableDeclarationNode>().First(v => v.Declarators[0].Name == "v_uv");
            Assert.IsNotNull(inVar.LayoutQualifier);
            Assert.AreEqual("location", inVar.LayoutQualifier.Arguments[0].Identifier);
            Assert.IsTrue(inVar.Qualifiers.Contains("in"));

            var main = unit.Declarations.OfType<FunctionDeclarationNode>().Single();
            var body = (BlockStatementNode)main.Body;
            Assert.AreEqual(2, body.Statements.Count);

            // "perFrame.u_cameraPos.x" should parse as nested member access.
            var fragColorAssign = (AssignmentExpressionNode)((ExpressionStatementNode)body.Statements[1]).Expression;
            var ctor = (InvocationExpressionNode)fragColorAssign.Value;
            Assert.AreEqual("vec4", ((IdentifierExpressionNode)ctor.Callee).Name);
            var mul = (BinaryExpressionNode)ctor.Arguments[0];
            var memberChain = (MemberAccessExpressionNode)mul.Right;
            Assert.AreEqual("x", memberChain.MemberName);
            var innerMember = (MemberAccessExpressionNode)memberChain.Target;
            Assert.AreEqual("u_cameraPos", innerMember.MemberName);
        }

        [Test]
        public void StructDeclarationWithTrailingVariableParsesCleanly()
        {
            const string source = @"struct Light
{
    vec3 position;
    vec3 color;
    float intensity;
};

uniform Light u_light;

vec3 shade(Light light, vec3 normal)
{
    return light.color * light.intensity * max(dot(normal, light.position), 0.0);
}";
            var result = Glsl.Parse(source);

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            var unit = (CompilationUnitNode)result.Root;

            var light = unit.Declarations.OfType<StructDeclarationNode>().Single();
            Assert.AreEqual("Light", light.Name);
            Assert.AreEqual(3, light.Fields.Count);
            var firstField = (StructFieldNode)light.Fields[0];
            Assert.AreEqual("vec3", firstField.Type.Name);
            Assert.AreEqual("position", firstField.Declarators[0].Name);

            var global = unit.Declarations.OfType<GlobalVariableDeclarationNode>().Single();
            Assert.AreEqual("Light", global.Type.Name);
            Assert.IsTrue(global.Type.IsUserType);
            Assert.AreEqual("u_light", global.Declarators[0].Name);

            var shade = unit.Declarations.OfType<FunctionDeclarationNode>().Single();
            Assert.AreEqual(2, shade.Parameters.Count);
            var firstParam = (ParameterNode)shade.Parameters[0];
            Assert.AreEqual("Light", firstParam.Type.Name);
            Assert.AreEqual("light", firstParam.Name);
        }

        [Test]
        public void ArrayDeclarationsAndConstInitializersParseCleanly()
        {
            const string source = @"const int NUM_LIGHTS = 4;
uniform vec3 u_lightPositions[NUM_LIGHTS];
const vec2 offsets[4] = vec2[4](vec2(0.0, 0.0), vec2(1.0, 0.0), vec2(0.0, 1.0), vec2(1.0, 1.0));";

            var result = Glsl.Parse(source);

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            var unit = (CompilationUnitNode)result.Root;
            Assert.AreEqual(3, unit.Declarations.Count);

            var numLights = (GlobalVariableDeclarationNode)unit.Declarations[0];
            Assert.IsTrue(numLights.Qualifiers.Contains("const"));
            Assert.IsNotNull(numLights.Declarators[0].Initializer);

            var lightPositions = (GlobalVariableDeclarationNode)unit.Declarations[1];
            Assert.AreEqual(1, lightPositions.Declarators[0].ArrayRanks.Count);
            Assert.IsTrue(lightPositions.Declarators[0].ArrayRanks[0].HasContent);
            Assert.IsNull(lightPositions.Declarators[0].ArrayRanks[0].ConstantSize); // sized by an identifier, not a literal
        }

        [Test]
        public void ControlFlowStatementsParseCleanly()
        {
            const string source = @"float classify(float x)
{
    if (x < 0.0) {
        return -1.0;
    } else if (x == 0.0) {
        return 0.0;
    } else {
        return 1.0;
    }
}

int sumTo(int n)
{
    int total = 0;
    for (int i = 0; i < n; i++) {
        total += i;
    }

    int j = 0;
    while (j < n) { j++; }

    do { total--; } while (total > n);

    switch (n) {
        case 0:
        case 1:
            return 1;
        default:
            break;
    }

    return total;
}";
            var result = Glsl.Parse(source);

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            var unit = (CompilationUnitNode)result.Root;
            var sumTo = (FunctionDeclarationNode)unit.Declarations[1];
            var body = (BlockStatementNode)sumTo.Body;

            Assert.IsInstanceOf<DeclarationStatementNode>(body.Statements[0]);
            Assert.IsInstanceOf<ForStatementNode>(body.Statements[1]);
            Assert.IsInstanceOf<DeclarationStatementNode>(body.Statements[2]);
            Assert.IsInstanceOf<WhileStatementNode>(body.Statements[3]);
            Assert.IsInstanceOf<DoStatementNode>(body.Statements[4]);
            Assert.IsInstanceOf<SwitchStatementNode>(body.Statements[5]);

            var switchStatement = (SwitchStatementNode)body.Statements[5];
            Assert.AreEqual(2, switchStatement.Sections.Count);
            var firstSection = (SwitchSectionNode)switchStatement.Sections[0];
            Assert.AreEqual(2, firstSection.Labels.Count); // stacked "case 0: case 1:"
        }

        [Test]
        public void NoCStyleCastSyntaxExists()
        {
            // "(float)x" is not valid GLSL — GLSL uses constructor syntax "float(x)" instead.
            // A parenthesized identifier followed by another expression should NOT be read as a
            // cast; it parses as two adjacent, unrelated primary expressions (a real parse error
            // in a real statement, but structurally this must not synthesize a CastExpression —
            // there is no such node kind in this grammar at all).
            Assert.IsFalse(System.Enum.GetNames(typeof(GlslNodeKind)).Contains("CastExpression"));

            const string source = "float f(int x) { return float(x); }"; // the correct GLSL spelling
            var result = Glsl.Parse(source);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));

            var unit = (CompilationUnitNode)result.Root;
            var fn = (FunctionDeclarationNode)unit.Declarations[0];
            var body = (BlockStatementNode)fn.Body;
            var ret = (ReturnStatementNode)body.Statements[0];
            var invocation = (InvocationExpressionNode)ret.Expression;
            Assert.AreEqual("float", ((IdentifierExpressionNode)invocation.Callee).Name);
        }

        [Test]
        public void MalformedInputRecoversWithDiagnosticsRatherThanThrowing()
        {
            const string source = "vec4 x = ; struct { float y; vec4 valid;";
            GlslParseResult result = null;
            Assert.DoesNotThrow(() => result = Glsl.Parse(source));

            Assert.IsTrue(result.HasErrors);
            Assert.IsNotNull(result.Root);
        }

        [Test]
        public void PragmaVersionAndExtensionSurfaceOnCompilationUnit()
        {
            const string source = @"#version 300 es
#extension GL_OES_standard_derivatives : enable
#pragma optimize(on)
void main() {}";
            var result = Glsl.Parse(source);

            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics));
            Assert.AreEqual(300, result.Version.Number);
            Assert.AreEqual(1, result.Extensions.Count);
            Assert.AreEqual("GL_OES_standard_derivatives", result.Extensions[0].Name);
            Assert.AreEqual(1, result.Pragmas.Count);
            Assert.AreEqual("optimize", result.Pragmas[0].Name);

            var unit = (CompilationUnitNode)result.Root;
            var children = unit.Children.ToList();
            Assert.IsInstanceOf<VersionDirectiveNode>(children[0]);
            Assert.IsInstanceOf<ExtensionDirectiveNode>(children[1]);
            Assert.IsInstanceOf<PragmaDirectiveNode>(children[2]);
        }

        [Test]
        public void PathologicallyDeepNestedExpressionRecoversWithDiagnosticRatherThanOverflowing()
        {
            // Neither a stack-overflowing recursive-descent parser nor a hung process can report
            // a diagnostic at all, so simply reaching an assertion here is itself proof the guard
            // works — the assertions below just pin down the expected shape of that recovery.
            var source = "float f() { return " + new string('(', 5000) + "1.0" + new string(')', 5000) + "; }";
            GlslParseResult result = null;
            Assert.DoesNotThrow(() => result = Glsl.Parse(source));

            Assert.IsTrue(result.HasErrors);
            Assert.IsNotNull(result.Root);
            Assert.IsTrue(result.Diagnostics.Any(d => d.Id == DiagnosticIds.RecursionLimitExceeded));
        }

        [Test]
        public void DeeplyNestedUnbracedIfStatementsRecoverWithDiagnosticRatherThanOverflowing()
        {
            var source = "void main() { " + string.Concat(Enumerable.Repeat("if (true) ", 5000)) + "gl_Position = vec4(1.0); }";
            GlslParseResult result = null;
            Assert.DoesNotThrow(() => result = Glsl.Parse(source));

            Assert.IsTrue(result.HasErrors);
            Assert.IsNotNull(result.Root);
            Assert.IsTrue(result.Diagnostics.Any(d => d.Id == DiagnosticIds.RecursionLimitExceeded));
        }

        [Test]
        public void ParseEmbeddedReportsPositionsInOuterDocumentCoordinates()
        {
            const string body = "void main() { garbage syntax here";
            var result = Glsl.ParseEmbedded(body, baseOffset: 100, fileName: "Shader.shader", baseLine: 10);

            Assert.IsTrue(result.HasErrors);
            foreach (var diagnostic in result.Diagnostics)
            {
                Assert.GreaterOrEqual(diagnostic.Span.Start, 100);
            }
        }
    }
}
