using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises include path resolution and template registration.</summary>
[TestClass]
public sealed class TemplateResolverTests
{
    /// <summary>Resolves from the document directory and keeps names case-sensitive.</summary>
    [TestMethod]
    public void ResolveUsesDocumentDirectoryAndCaseSensitiveDefinitions()
    {
        string doc = FixturePaths.Get("resolver", "docs", "example.rdoc");
        Document document = DocumentReader.Read(doc);
        var templates = TemplateResolver.Resolve(doc, document);
        Assert.HasCount(2, templates);
        Assert.AreEqual("Title", templates["Title"].Name);
        Assert.AreEqual("first", templates["Title"].Content);
        Assert.AreEqual(FixturePaths.Get("resolver", "kit", "Title.html"), templates["Title"].Path);
        Assert.AreEqual("second", templates["title"].Content);
    }

    /// <summary>Registers multiple definitions independent of their source filename.</summary>
    [TestMethod]
    public void ResolveRegistersMultipleDefinitionsAndPreservesBodies()
    {
        string path = FixturePaths.Get("resolver", "multiple.html");
        var document = new Document(new Dictionary<string, MetadataValue>(), new[] { "multiple.html" }, "");
        var templates = TemplateResolver.Resolve(FixturePaths.Get("resolver", "a.rdoc"), document);
        Assert.HasCount(2, templates);
        Assert.AreEqual("Hi {{ name }} {# {% ENDDEFINE %} #}{% IMPORT nested %}", templates["hello"].Content);
        Assert.AreEqual("Bye", templates["goodbye"].Content);
        Assert.AreEqual(path, templates["goodbye"].Path);
        Assert.IsFalse(templates.ContainsKey("kit"));
    }

    /// <summary>Rejects absolute paths across platform path conventions.</summary>
    [TestMethod]
    [DataRow("/absolute/file.html")]
    [DataRow("C:\\absolute\\file.html")]
    [DataRow("\\\\server\\share\\file.html")]
    public void ResolveRejectsRootedPaths(string path)
    {
        var document = new Document(new Dictionary<string, MetadataValue>(), new[] { path }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => TemplateResolver.Resolve(FixturePaths.Get("resolver", "a.rdoc"), document));
        Assert.AreEqual(FixturePaths.Get("resolver", "a.rdoc"), error.SourcePath);
    }

    /// <summary>Rejects duplicate names and missing files.</summary>
    [TestMethod]
    public void ResolveRejectsDuplicateDefinitionsAndMissingFiles()
    {
        var duplicate = new Document(new Dictionary<string, MetadataValue>(), new[] { "one/same.html", "two/same.html" }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => TemplateResolver.Resolve(FixturePaths.Get("resolver", "a.rdoc"), duplicate));
        Assert.AreEqual(FixturePaths.Get("resolver", "two", "same.html"), error.SourcePath);
        Assert.AreEqual(1, error.Line);
        Assert.AreEqual(1, error.Column);
        var missing = new Document(new Dictionary<string, MetadataValue>(), new[] { "missing.html" }, "");
        Assert.ThrowsExactly<FileNotFoundException>(() => TemplateResolver.Resolve(FixturePaths.Get("resolver", "a.rdoc"), missing));
    }

    /// <summary>Accepts HTML extensions case-insensitively and rejects other formats.</summary>
    [TestMethod]
    public void ResolveAcceptsOnlyHtmlTemplates()
    {
        string path = FixturePaths.Get("resolver", "a.rdoc");
        var upper = new Document(new Dictionary<string, MetadataValue>(), new[] { "upper.HTML" }, "");
        Assert.AreEqual("text", TemplateResolver.Resolve(path, upper)["upper"].Content);
        var other = new Document(new Dictionary<string, MetadataValue>(), new[] { "wrong-extension.txt" }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => TemplateResolver.Resolve(path, other));
        StringAssert.Contains(error.Message, ".html extension");
    }

    /// <summary>Rejects malformed definitions, duplicate names, and unscoped content.</summary>
    [TestMethod]
    [DataRow("duplicate.html")]
    [DataRow("missing-end.html")]
    [DataRow("nested.html")]
    [DataRow("unexpected-end.html")]
    [DataRow("missing-name.html")]
    [DataRow("extra-name.html")]
    [DataRow("extra-end.html")]
    [DataRow("unfinished-tag.html")]
    [DataRow("unscoped.html")]
    [DataRow("empty.html")]
    [DataRow("nested-comment.html")]
    public void ResolveRejectsMalformedDefinitions(string filename)
    {
        var document = new Document(new Dictionary<string, MetadataValue>(), new[] { filename }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => TemplateResolver.Resolve(FixturePaths.Get("resolver", "bad", "a.rdoc"), document));
        Assert.AreEqual(FixturePaths.Get("resolver", "bad", filename), error.SourcePath);
        Assert.IsGreaterThan(0, error.Line.GetValueOrDefault());
        Assert.IsGreaterThan(0, error.Column.GetValueOrDefault());
    }
}
