using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises lexical analysis, nested programs, evaluation and diagnostics.</summary>
[TestClass]
public sealed class TemplateControlFlowTests
{
    /// <summary>Distinguishes absent fields from empty values and treats bound objects as true.</summary>
    [TestMethod]
    public void RenderDefinedConditions()
    {
        string path = FixturePaths.Get("render", "defined-fields.rdoc");
        Document document = new DocumentReader().Read(path);
        string actual = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "defined-fields.expected.txt")).Replace("\r\n", "\n"),
            actual.Replace("\r\n", "\n"));
    }

    /// <summary>Passes object loop bindings through aliased imports without leaking scope.</summary>
    [TestMethod]
    public void RenderObjectBindingThroughImport()
    {
        string path = FixturePaths.Get("render", "object-import.rdoc");
        Document document = new DocumentReader().Read(path);
        string actual = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "object-import.expected.txt")).Replace("\r\n", "\n"),
            actual.Replace("\r\n", "\n"));
    }

    /// <summary>Renders ordered object fields with normal escaping and optional fields.</summary>
    [TestMethod]
    public void RenderObjectSequence()
    {
        string path = FixturePaths.Get("render", "object-sequence.rdoc");
        Document document = new DocumentReader().Read(path);
        string actual = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "object-sequence.expected.txt")).Replace("\r\n", "\n"),
            actual.Replace("\r\n", "\n"));
    }

    /// <summary>Lexes delimiters and tracks locations independently of directive parsing.</summary>
    [TestMethod]
    public void LexerProducesLocatedLexemes()
    {
        string path = FixturePaths.Get("parser", "lexer.txt");
        var lexemes = new TemplateLexer(File.ReadAllText(path), path, new SourceLocation(4, 3)).Lex();
        Assert.AreEqual(TemplateLexemeKind.Text, lexemes[0].Kind);
        Assert.AreEqual(TemplateLexemeKind.Variable, lexemes[1].Kind);
        Assert.AreEqual(new SourceLocation(4, 4), lexemes[1].Location);
        Assert.AreEqual("IF name", lexemes[2].Value);
        Assert.AreEqual("ENDIF", lexemes[4].Value);
    }

    /// <summary>Builds nested nodes and renders conditions, loops, imports and escaping.</summary>
    [TestMethod]
    public void RenderNestedControlFlow()
    {
        string path = FixturePaths.Get("render", "control-flow.rdoc");
        Document document = new DocumentReader().Read(path);
        IReadOnlyList<TemplateToken> tokens = new TemplateParser().Parse(document.Body, path, document.BodyLocation);
        var program = new TemplateProgramParser(tokens, path).Parse();
        Assert.AreEqual(TemplateTokenKind.If, program[0].Token.Kind);
        Assert.HasCount(4, program[0].Branches!);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "control-flow.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Checks false empty values, nested shadowing and restoration after loops.</summary>
    [TestMethod]
    public void RenderScopesAndEmptySequences()
    {
        string path = FixturePaths.Get("render", "control-scopes.txt");
        var context = new Dictionary<string, MetadataValue>
        {
            ["empty_list"] = new(true, Array.Empty<string>()),
            ["blank"] = new(false, new[] { "" }),
            ["text_false"] = new(false, new[] { "false" }),
            ["items"] = new(true, new[] { "A", "B" }),
            ["item"] = new(false, new[] { "outside" })
        };
        var document = new Document(context, Array.Empty<string>(), File.ReadAllText(path), path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "control-scopes.expected.txt")),
            new TemplateRenderer().Render(document, new Dictionary<string, Template>()));
    }

    /// <summary>Evaluates only selected branches and supports boundary range values.</summary>
    [TestMethod]
    [DataRow("control-lazy.rdoc", "control-lazy.expected.html")]
    [DataRow("kit-empty.rdoc", "kit-empty.expected.html")]
    public void RenderLazyBranches(string input, string expected)
    {
        string path = FixturePaths.Get("render", input);
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", expected)),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Rejects malformed and mismatched blocks at a source location.</summary>
    [TestMethod]
    public void RejectsMalformedBlocks()
    {
        string path = FixturePaths.Get("parser", "control-errors.txt");
        foreach (string input in File.ReadAllLines(path))
        {
            var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateParser().Parse(input, path));
            Assert.AreEqual(path, error.SourcePath);
            Assert.AreEqual(1, error.Line);
            Assert.IsTrue(error.Column.GetValueOrDefault() > 0);
        }
    }

    /// <summary>Rejects invalid loop sources, ranges and total iteration budgets.</summary>
    [TestMethod]
    public void RejectsInvalidLoopEvaluation()
    {
        string path = FixturePaths.Get("render", "control-evaluation-errors.txt");
        string[] messages = { "Missing variable", "not a sequence", "32-bit", "iteration limit", "iteration limit" };
        string[] inputs = File.ReadAllLines(path);
        for (int i = 0; i < inputs.Length; i++)
        {
            var context = new Dictionary<string, MetadataValue> { ["scalar"] = new(false, new[] { "x" }) };
            var document = new Document(context, Array.Empty<string>(), inputs[i], path);
            var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
                new TemplateRenderer().Render(document, new Dictionary<string, Template>()));
            StringAssert.Contains(error.Message, messages[i]);
            Assert.AreEqual(path, error.SourcePath);
            Assert.AreEqual(1, error.Line);
        }
    }

    /// <summary>Renders new kit components identically from both distribution forms.</summary>
    [TestMethod]
    [DataRow("kit-control.rdoc")]
    [DataRow("kit-control-bundle.rdoc")]
    public void RenderKitControlComponents(string filename)
    {
        string path = FixturePaths.Get("render", filename);
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "kit-control.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }
}
