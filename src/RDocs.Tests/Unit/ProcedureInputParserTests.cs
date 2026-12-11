using System.Text.Json;
using RDocs.Core.Parsing.Markdown;

namespace RDocs.Tests.Unit;

/// <summary>Exercises procedure-input parsing, source diagnostics and bounded rule compilation.</summary>
[TestClass]
[TestCategory("Unit")]
public sealed class ProcedureInputParserTests
{
    /// <summary>Parses all input types while preserving optional names and the required default.</summary>
    [TestMethod]
    public void Parse_ProcedureInputs_ParsesTypesAndDefaults()
    {
        const string source = ":::procedure Check\n:::step Verify\n" +
            ":::input type=\"checkbox\" label=\"Guard fitted\"\n" +
            ":::input type=\"number\" label=\"Voltage\" validate=\"value >= 10 && value <= 15\"\n" +
            ":::input type=\"string\" name=\"serial\" label=\"Serial\" pass=\"^SN-[0-9]+$\" fail=\"^SN-0+$\"\n" +
            ":::input type=\"file\" label=\"Log\" required=\"false\" fail=\"RESULT: FAIL\" flags=\"i\"\n" +
            ":::endstep\n:::endprocedure";
        MarkdownDocument document = new MarkdownParser().Parse(source);
        Assert.IsEmpty(document.Diagnostics);
        MarkdownProcedureInputNode[] inputs = All(document.Blocks).OfType<MarkdownProcedureInputNode>().ToArray();
        Assert.HasCount(4, inputs);
        CollectionAssert.AreEqual(
            new[] { ProcedureInputType.Checkbox, ProcedureInputType.Number, ProcedureInputType.String, ProcedureInputType.File },
            inputs.Select(input => input.InputType).ToArray());
        Assert.IsTrue(inputs[0].Required);
        Assert.IsTrue(inputs[1].Required);
        Assert.AreEqual("serial", inputs[2].Name);
        Assert.IsNull(inputs[0].Name);
        Assert.IsFalse(inputs[3].Required);
        Assert.AreEqual("i", inputs[3].RegexFlags);
    }

    /// <summary>Reports invalid attributes at the directive's evaluated line and column.</summary>
    [TestMethod]
    public void Parse_InvalidInput_ReportsLocationAndRetainsText()
    {
        const string source = ":::procedure Check\n:::step Verify\n:::input type=\"number\" label=\"Count\" validate=\"value + true\"\n:::endstep\n:::endprocedure";
        MarkdownDocument document = new MarkdownParser().Parse(source);
        Assert.HasCount(1, document.Diagnostics);
        Assert.AreEqual(3, document.Diagnostics[0].Span.Line);
        Assert.IsGreaterThan(1, document.Diagnostics[0].Span.Column);
        Assert.IsTrue(All(document.Blocks).Any(node => node.Kind == MarkdownKind.Text &&
            (node.Value ?? string.Empty).Contains(":::input", StringComparison.Ordinal)));
    }

    /// <summary>Leaves input markers literal outside steps, in fenced code, and in list bodies.</summary>
    [TestMethod]
    public void Parse_InputMarkersOutsideTopLevelStep_AreLiteral()
    {
        const string source = ":::input type=\"checkbox\" label=\"Outside\"\n\n" +
            ":::procedure P\n:::step S\n```\n:::input type=\"checkbox\" label=\"Code\"\n```\n" +
            "- list\n  :::input type=\"checkbox\" label=\"List\"\n:::endstep\n:::endprocedure";
        MarkdownDocument document = new MarkdownParser().Parse(source);
        Assert.IsEmpty(document.Diagnostics);
        Assert.IsEmpty(All(document.Blocks).OfType<MarkdownProcedureInputNode>());
    }

    /// <summary>Rejects arbitrary identifiers, calls, non-boolean output and excessive expression trees.</summary>
    [TestMethod]
    [DataRow("value.ToString() == \"1\"")]
    [DataRow("value + 1")]
    [DataRow("value > 0 && Math.Abs(value) > 0")]
    public void Parse_UnsafeOrNonBooleanNumericRules_ReportsDiagnostic(string expression)
    {
        string source = $":::procedure P\n:::step S\n:::input type=\"number\" label=\"N\" validate=\"{expression}\"\n:::endstep\n:::endprocedure";
        MarkdownDocument document = new MarkdownParser().Parse(source);
        Assert.HasCount(1, document.Diagnostics);
    }

    /// <summary>Serializes numeric rules as lower-case data-only nodes with short-circuit operators.</summary>
    [TestMethod]
    public void Parse_NumericExpression_EmitsDeclarativeRuleTree()
    {
        const string source = ":::procedure P\n:::step S\n:::input type=\"number\" label=\"N\" validate=\"value >= 10 && value <= 15\"\n:::endstep\n:::endprocedure";
        var input = All(new MarkdownParser().Parse(source).Blocks).OfType<MarkdownProcedureInputNode>().Single();
        using JsonDocument document = JsonDocument.Parse(input.NumericRuleJson!);
        Assert.AreEqual("binary", document.RootElement.GetProperty("kind").GetString());
        Assert.AreEqual("&&", document.RootElement.GetProperty("operator").GetString());
        Assert.IsFalse(input.NumericRuleJson!.Contains("ValueType", StringComparison.Ordinal));
    }

    /// <summary>Rejects incompatible or ambiguous attributes instead of silently ignoring them.</summary>
    [TestMethod]
    [DataRow("type=\"checkbox\" label=\"X\" validate=\"true\"")]
    [DataRow("type=\"checkbox\" label=\"X\" required=\"yes\"")]
    [DataRow("type=\"checkbox\" label=\"X\" label=\"Y\"")]
    [DataRow("type=\"checkbox\" label=\"X\" extra=\"Y\"")]
    [DataRow("type=\"number\" label=\"X\"")]
    [DataRow("type=\"string\" label=\"X\" pass=\"\"")]
    [DataRow("type=\"string\" label=\"X\" pass=\"OK\" flags=\"ii\"")]
    public void Parse_InvalidAttributes_ReportDiagnostic(string attributes)
    {
        var document = new MarkdownParser().Parse(
            $":::procedure P\n:::step S\n:::input {attributes}\n:::endstep\n:::endprocedure");
        Assert.HasCount(1, document.Diagnostics);
        Assert.AreEqual(3, document.Diagnostics[0].Span.Line);
    }

    /// <summary>Rejects deep left-associated rules and locates numeric errors at the original attribute.</summary>
    [TestMethod]
    public void Parse_NumericRules_EnforceTreeDepthAndAttributeSpans()
    {
        string expression = "value" + string.Concat(Enumerable.Repeat(" + 1", 32)) + " > 0";
        string directive = "  :::input type=\"number\" label=\"N\" validate=" + JsonSerializer.Serialize(expression);
        var document = new MarkdownParser().Parse(
            ":::procedure P\r\n:::step S\r\n" + directive + "\r\n:::endstep\r\n:::endprocedure");
        var diagnostic = document.Diagnostics.Single();
        StringAssert.Contains(diagnostic.Message, "32 levels");
        Assert.AreEqual(3, diagnostic.Span.Line);
        Assert.AreEqual(directive.IndexOf("validate=", StringComparison.Ordinal) + 1, diagnostic.Span.Column);
        Assert.AreEqual(":::procedure P\r\n:::step S\r\n".Length + diagnostic.Span.Column - 1, diagnostic.Span.Start);
    }

    /// <summary>Includes blockquote prefixes in source locations for nested procedure attributes.</summary>
    [TestMethod]
    public void Parse_QuotedProcedure_ReportsOriginalAttributeColumn()
    {
        const string source = "> :::procedure P\r\n> :::step S\r\n> :::input type=\"unknown\" label=\"X\"\r\n> :::endstep\r\n> :::endprocedure";
        var diagnostic = new MarkdownParser().Parse(source).Diagnostics.Single();
        Assert.AreEqual(3, diagnostic.Span.Line);
        Assert.AreEqual(12, diagnostic.Span.Column);
        Assert.AreEqual(source.IndexOf("type=", StringComparison.Ordinal), diagnostic.Span.Start);
    }

    /// <summary>Enumerates a Markdown tree recursively in source order.</summary>
    private static IEnumerable<MarkdownNode> All(IEnumerable<MarkdownNode> nodes)
    {
        foreach (MarkdownNode node in nodes)
        {
            yield return node;
            foreach (MarkdownNode child in All(node.Children)) yield return child;
        }
    }
}
