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
        Document document = new DocumentReader().Read(doc);
        var templates = new TemplateResolver().Resolve(doc, document);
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
        var templates = new TemplateResolver().Resolve(FixturePaths.Get("resolver", "a.rdoc"), document);
        Assert.HasCount(2, templates);
        Assert.AreEqual("Hi {{ name }} {# {% ENDDEFINE %} #}{% IMPORT nested %}", templates["hello"].Content);
        Assert.AreEqual("Bye", templates["goodbye"].Content);
        Assert.AreEqual(path, templates["goodbye"].Path);
        Assert.IsFalse(templates.ContainsKey("kit"));
    }

    /// <summary>Keeps the bundled definitions identical to the individual kit components.</summary>
    [TestMethod]
    public void StarterBundleMatchesIndividualComponents()
    {
        string documentPath = FixturePaths.Get("render", "htmlkit.rdoc");
        var metadata = new Dictionary<string, MetadataValue>();
        var bundle = new Document(metadata, new[] { "../templates/HTMLKit/starter.rdoc" }, "");
        var components = new Document(metadata, new[]
        {
            "../templates/HTMLKit/page_start.rdoc",
            "../templates/HTMLKit/page_end.rdoc", "../templates/HTMLKit/styles.rdoc",
            "../templates/HTMLKit/title_block.rdoc", "../templates/HTMLKit/section.rdoc",
            "../templates/HTMLKit/note.rdoc", "../templates/HTMLKit/code_block.rdoc",
            "../templates/HTMLKit/link.rdoc", "../templates/HTMLKit/list.rdoc",
            "../templates/HTMLKit/navigation.rdoc", "../templates/HTMLKit/table.rdoc"
        }, "");
        var bundled = new TemplateResolver().Resolve(documentPath, bundle);
        var individual = new TemplateResolver().Resolve(documentPath, components);
        CollectionAssert.AreEquivalent(individual.Keys.ToArray(), bundled.Keys.ToArray());
        foreach (var entry in individual)
        {
            Assert.AreEqual(entry.Value.Content, bundled[entry.Key].Content, entry.Key);
        }
    }

    /// <summary>Rejects a bundle combined with a component defining the same name.</summary>
    [TestMethod]
    public void StarterBundleRejectsDuplicateComponent()
    {
        string path = FixturePaths.Get("render", "starter-duplicate.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateResolver().Resolve(path, new DocumentReader().Read(path)));
        StringAssert.Contains(error.Message, "section");
        Assert.AreEqual(FixturePaths.Get("templates", "HTMLKit", "section.rdoc"), error.SourcePath);
    }

    /// <summary>Exposes complete components without the removed primitives or optional procedure.</summary>
    [TestMethod]
    public void StarterContainsOnlyCoreComponents()
    {
        string path = FixturePaths.Get("render", "kit-composed.rdoc");
        Document document = new DocumentReader().Read(path);
        var templates = new TemplateResolver().Resolve(path, document);
        foreach (string name in new[] { "table", "navigation", "ordered_list", "unordered_list", "sidebar" })
            Assert.IsTrue(templates.ContainsKey(name), name);
        foreach (string name in new[] { "page", "table_start", "table_end", "table_row_start",
            "table_row_end", "table_column_header", "table_row_header", "table_cell", "navigation_start",
            "navigation_end", "unordered_list_start", "unordered_list_end", "ordered_list_start",
            "ordered_list_end", "list_item", "rating_scale", "sidebar_nodes", "procedure" })
            Assert.IsFalse(templates.ContainsKey(name), name);
    }

    /// <summary>Rejects absolute paths across platform path conventions.</summary>
    [TestMethod]
    [DataRow("/absolute/file.html")]
    [DataRow("C:\\absolute\\file.html")]
    [DataRow("C:relative.html")]
    [DataRow("z:relative.html")]
    [DataRow("\\\\server\\share\\file.html")]
    public void ResolveRejectsRootedPaths(string path)
    {
        var document = new Document(new Dictionary<string, MetadataValue>(), new[] { path }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver().Resolve(FixturePaths.Get("resolver", "a.rdoc"), document));
        Assert.AreEqual(FixturePaths.Get("resolver", "a.rdoc"), error.SourcePath);
    }

    /// <summary>Rejects null and empty declaring document paths.</summary>
    [TestMethod]
    public void ResolveRejectsNullAndEmptyDocumentPaths()
    {
        var resolver = new TemplateResolver();
        var document = new Document(new Dictionary<string, MetadataValue>(), Array.Empty<string>(), "");
        var nullError = Assert.ThrowsExactly<ArgumentNullException>(() => resolver.Resolve(null!, document));
        var emptyError = Assert.ThrowsExactly<ArgumentException>(() => resolver.Resolve("", document));
        Assert.AreEqual("documentPath", nullError.ParamName);
        Assert.AreEqual("documentPath", emptyError.ParamName);
    }

    /// <summary>Rejects duplicate names and missing files.</summary>
    [TestMethod]
    public void ResolveRejectsDuplicateDefinitionsAndMissingFiles()
    {
        var duplicate = new Document(new Dictionary<string, MetadataValue>(), new[] { "one/same.html", "two/same.html" }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver().Resolve(FixturePaths.Get("resolver", "a.rdoc"), duplicate));
        Assert.AreEqual(FixturePaths.Get("resolver", "two", "same.html"), error.SourcePath);
        Assert.AreEqual(1, error.Line);
        Assert.AreEqual(1, error.Column);
        var missing = new Document(new Dictionary<string, MetadataValue>(), new[] { "missing.html" }, "");
        var missingError = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver().Resolve(FixturePaths.Get("resolver", "a.rdoc"), missing));
        Assert.IsInstanceOfType<FileNotFoundException>(missingError.InnerException);
    }

    /// <summary>Reports the include location and preserves file access failures.</summary>
    [TestMethod]
    public void ResolveReportsUnreadableIncludeWithSourceAndCause()
    {
        string path = FixturePaths.Get("cli", "missing-include.rdoc");
        Document document = new DocumentReader().Read(path);
        var cause = new UnauthorizedAccessException("Access denied by test.");
        var fileSystem = new InvalidTemplateFileSystem(Array.Empty<byte>(), cause);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver(fileSystem).Resolve(path, document));
        Assert.AreEqual(path, error.SourcePath);
        Assert.AreEqual(2, error.Line);
        Assert.AreEqual(5, error.Column);
        Assert.AreSame(cause, error.InnerException);
        StringAssert.Contains(error.Message, Path.Combine(Path.GetDirectoryName(path)!, "missing.html"));
        StringAssert.Contains(error.Message, cause.Message);
    }

    /// <summary>Accepts HTML extensions case-insensitively and rejects other formats.</summary>
    [TestMethod]
    public void ResolveAcceptsOnlyHtmlTemplates()
    {
        string path = FixturePaths.Get("resolver", "a.rdoc");
        var upper = new Document(new Dictionary<string, MetadataValue>(), new[] { "upper.HTML" }, "");
        Assert.AreEqual("text", new TemplateResolver().Resolve(path, upper)["upper"].Content);
        var other = new Document(new Dictionary<string, MetadataValue>(), new[] { "wrong-extension.txt" }, "");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver().Resolve(path, other));
        StringAssert.Contains(error.Message, ".html extension");
    }

    /// <summary>Rejects included templates that are not valid UTF-8.</summary>
    [TestMethod]
    public void ResolveReportsInvalidUtf8Template()
    {
        string documentPath = FixturePaths.Get("resolver", "a.rdoc");
        var document = new Document(new Dictionary<string, MetadataValue>(), new[] { "invalid.html" }, "");
        var fileSystem = new InvalidTemplateFileSystem(File.ReadAllBytes(FixturePaths.Get("invalid-utf8.bin")));
        string templatePath = Path.Combine(Path.GetDirectoryName(documentPath)!, "invalid.html");

        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateResolver(fileSystem).Resolve(documentPath, document));

        Assert.AreEqual(Path.GetFullPath(templatePath), error.SourcePath);
        StringAssert.Contains(error.Message, "not valid UTF-8");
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
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateResolver().Resolve(FixturePaths.Get("resolver", "bad", "a.rdoc"), document));
        Assert.AreEqual(FixturePaths.Get("resolver", "bad", filename), error.SourcePath);
        Assert.IsTrue(error.Line.GetValueOrDefault() > 0);
        Assert.IsTrue(error.Column.GetValueOrDefault() > 0);
    }

    /// <summary>Supplies invalid template content or simulates a read failure.</summary>
    private sealed class InvalidTemplateFileSystem(byte[] content, Exception? failure = null) : IFileSystem
    {
        private readonly IFileSystem physical = PhysicalFileSystem.Instance;

        /// <summary>Returns invalid UTF-8 bytes or throws the supplied failure.</summary>
        public byte[] ReadAllBytes(string path) => failure is null ? content : throw failure;

        /// <summary>Rejects unsupported output creation.</summary>
        public Stream CreateNew(string path) => throw new NotSupportedException();

        /// <summary>Rejects unsupported file moves.</summary>
        public void Move(string source, string destination, bool overwrite) => throw new NotSupportedException();

        /// <summary>Reports no output files.</summary>
        public bool Exists(string path) => false;

        /// <summary>Rejects unsupported deletion.</summary>
        public void Delete(string path) => throw new NotSupportedException();

        /// <summary>Resolves paths through the physical implementation.</summary>
        public string ResolveSymbolicLinks(string path) => physical.ResolveSymbolicLinks(path);
    }
}
