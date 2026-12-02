using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises template tokenization and syntax diagnostics.</summary>
[TestClass]
public sealed class TemplateParserTests
{
    /// <summary>Parses literals, variables, comments, and aliased imports.</summary>
    [TestMethod]
    public void ParseProducesLocatedTokensAndArguments()
    {
        string path = FixturePaths.Get("parser", "valid.txt");
        var tokens = new TemplateParser().Parse(File.ReadAllText(path), path, new SourceLocation(7, 3));
        Assert.HasCount(4, tokens);
        Assert.AreEqual(TemplateTokenKind.Text, tokens[0].Kind);
        Assert.AreEqual("Hello ", tokens[0].Value);
        Assert.AreEqual(TemplateTokenKind.Variable, tokens[1].Kind);
        Assert.AreEqual("title", tokens[1].Value);
        Assert.AreEqual(new SourceLocation(7, 9), tokens[1].Location);
        Assert.AreEqual(TemplateTokenKind.Import, tokens[2].Kind);
        Assert.AreEqual("card", tokens[2].Value);
        CollectionAssert.AreEqual(new[] { new ImportArgument("title", "heading"), new ImportArgument("subtitle", "subtitle") },
            tokens[2].Arguments!.ToArray());
    }

    /// <summary>Rejects malformed tokens and conflicting import aliases.</summary>
    [TestMethod]
    [DataRow("unknown-directive.txt")]
    [DataRow("invalid-with.txt")]
    [DataRow("invalid-alias.txt")]
    [DataRow("duplicate-alias.txt")]
    [DataRow("trailing-comma.txt")]
    [DataRow("unterminated-variable.txt")]
    [DataRow("unterminated-directive.txt")]
    [DataRow("unterminated-comment.txt")]
    [DataRow("nested-comment.txt")]
    [DataRow("invalid-variable.txt")]
    [DataRow("invalid-import-name.txt")]
    public void ParseRejectsInvalidSyntax(string filename)
    {
        string path = FixturePaths.Get("parser", filename);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateParser().Parse(File.ReadAllText(path), path));
        Assert.AreEqual(path, error.SourcePath);
        Assert.AreEqual(1, error.Line);
        Assert.IsGreaterThan(0, error.Column.GetValueOrDefault());
    }
}
