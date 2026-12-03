using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises rendering, context selection, and diagnostics.</summary>
[TestClass]
public sealed class TemplateRendererTests
{
    /// <summary>Renders nested and repeated imports with full and aliased context.</summary>
    [TestMethod]
    public void RenderExpandsImportsAndPreservesBodyMarkup()
    {
        string path = FixturePaths.Get("render", "success.rdoc");
        Document document = new DocumentReader().Read(path);
        string actual = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "success.expected.html")), actual);
    }

    /// <summary>Escapes interpolated values without escaping literal markup.</summary>
    [TestMethod]
    public void RenderEscapesValues()
    {
        string path = FixturePaths.Get("render", "escape.rdoc");
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "escape.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Escapes all HTML-sensitive characters in scalar context values.</summary>
    [TestMethod]
    public void RenderEscapesQuotesAndMarkup()
    {
        string value = File.ReadAllText(FixturePaths.Get("render", "escape-value.txt")).TrimEnd('\r', '\n');
        string body = File.ReadAllText(FixturePaths.Get("render", "escape-body.txt"));
        var metadata = new Dictionary<string, MetadataValue> { ["value"] = new(false, new[] { value }) };
        var document = new Document(metadata, Array.Empty<string>(), body);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "escape-double.expected.txt")),
            new TemplateRenderer().Render(document, new Dictionary<string, Template>()));
    }

    /// <summary>Renders the checked-in HTMLKit page and its nested dependencies.</summary>
    [TestMethod]
    public void RenderHtmlKitPage()
    {
        string path = FixturePaths.Get("render", "htmlkit.rdoc");
        Document document = new DocumentReader().Read(path);
        string result = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        StringAssert.Contains(result, "<!doctype html>");
        StringAssert.Contains(result, "<title>A &amp; B</title>");
        StringAssert.Contains(result, "<style>");
        StringAssert.Contains(result, "<h1>A &amp; B</h1>");
        StringAssert.Contains(result, "<h2>Overview</h2>");
        Assert.IsFalse(result.Contains("{%", StringComparison.Ordinal));
        Assert.IsFalse(result.Contains("{{", StringComparison.Ordinal));
    }

    /// <summary>Renders the styled page identically from the starter bundle and individual templates.</summary>
    [TestMethod]
    [DataRow("styled-bundle.rdoc")]
    [DataRow("styled-individual.rdoc")]
    public void RenderStyledHtmlKitPage(string filename)
    {
        string path = FixturePaths.Get("render", filename);
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "styled.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Allows a separate custom definition alongside the starter bundle.</summary>
    [TestMethod]
    public void RenderStarterBundleWithCustomTemplate()
    {
        string path = FixturePaths.Get("render", "starter-custom.rdoc");
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "starter-custom.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Renders accessible authoring components consistently from the bundle and individual files.</summary>
    [TestMethod]
    [DataRow("authoring-bundle.rdoc")]
    [DataRow("authoring-individual.rdoc")]
    public void RenderAuthoringComponents(string filename)
    {
        string path = FixturePaths.Get("render", filename);
        Document document = new DocumentReader().Read(path);
        Assert.AreEqual(File.ReadAllText(FixturePaths.Get("render", "authoring.expected.html")),
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
    }

    /// <summary>Renders independent data-driven elements with aliased inputs and escaped values.</summary>
    [TestMethod]
    public void RenderMultipleKitElements()
    {
        string path = FixturePaths.Get("render", "kit-composed.rdoc");
        Document document = new DocumentReader().Read(path);
        string actual = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        string expected = File.ReadAllText(FixturePaths.Get("render", "kit-composed.expected.html"));
        Assert.AreEqual(expected.Replace("\r\n", "\n"), actual.Replace("\r\n", "\n"));
    }

    /// <summary>Reports missing row fields and invalid cell sequence types.</summary>
    [TestMethod]
    [DataRow("kit-table-missing-header.rdoc", "Missing variable 'row.header'")]
    [DataRow("kit-table-missing-cells.rdoc", "Missing variable 'row.cells'")]
    [DataRow("kit-table-wrong-cells.rdoc", "not a sequence")]
    [DataRow("kit-navigation-missing-href.rdoc", "Missing variable 'item.href'")]
    public void ComponentsReportInvalidFields(string filename, string message)
    {
        string path = FixturePaths.Get("render", filename);
        Document document = new DocumentReader().Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
        StringAssert.Contains(error.Message, message);
        Assert.IsNotNull(error.SourcePath);
        Assert.IsTrue(error.Line.GetValueOrDefault() > 0);
    }

    /// <summary>Documents that the template does not validate mismatched row widths.</summary>
    [TestMethod]
    public void TableRendersRaggedRowsWithoutPadding()
    {
        string path = FixturePaths.Get("render", "kit-table-ragged.rdoc");
        Document document = new DocumentReader().Read(path);
        string html = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        StringAssert.Contains(html, "<th scope=\"col\">Extra</th>");
        StringAssert.Contains(html, "<th scope=\"row\">Name</th><td>Value</td></tr>");
    }

    /// <summary>Renders empty API-supplied list values consistently.</summary>
    [TestMethod]
    public void ListsRenderEmptyApiValues()
    {
        string path = FixturePaths.Get("render", "kit-empty.rdoc");
        Document source = new DocumentReader().Read(path);
        var metadata = new Dictionary<string, MetadataValue> { ["items"] = new(true, Array.Empty<string>()) };
        Document document = source with { Metadata = metadata };
        string html = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        Assert.AreEqual("<p>No items.</p><p>No items.</p>", html.Trim());
    }

    /// <summary>Preserves the renderer's empty-sequence behavior for API-supplied table data.</summary>
    [TestMethod]
    public void TableRendersEmptyApiSequences()
    {
        string path = FixturePaths.Get("render", "kit-table-ragged.rdoc");
        Document source = new DocumentReader().Read(path);
        var metadata = new Dictionary<string, MetadataValue>
        {
            ["caption"] = new(false, new[] { "Empty" }),
            ["columns"] = new(true, Array.Empty<string>()),
            ["rows"] = new(true, Array.Empty<string>())
        };
        Document document = source with { Metadata = metadata };
        string html = new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document));
        StringAssert.Contains(html, "<caption>Empty</caption><thead><tr></tr></thead><tbody></tbody>");
    }

    /// <summary>Rejects missing explicit component arguments at the import site.</summary>
    [TestMethod]
    public void TableRequiresExplicitInput()
    {
        string path = FixturePaths.Get("render", "kit-table-ragged.rdoc");
        Document source = new DocumentReader().Read(path);
        var metadata = new Dictionary<string, MetadataValue>(source.Metadata);
        metadata.Remove("rows");
        Document document = source with { Metadata = metadata };
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
        StringAssert.Contains(error.Message, "Missing variable 'rows'");
        Assert.AreEqual(path, error.SourcePath);
    }

    /// <summary>Reports missing values, unknown imports, cycles, and non-scalar interpolation.</summary>
    [TestMethod]
    [DataRow("missing-variable.rdoc", "Missing variable 'missing'")]
    [DataRow("missing-import.rdoc", "Unknown template 'absent'")]
    [DataRow("missing-with.rdoc", "Missing variable 'missing'")]
    [DataRow("restricted-context.rdoc", "Missing variable 'hidden'")]
    [DataRow("sequence-variable.rdoc", "is not a string")]
    [DataRow("sequence-argument.rdoc", "is not a string")]
    [DataRow("cycle.rdoc", "Import cycle: one -> two -> one")]
    [DataRow("case-sensitive.rdoc", "Missing variable 'Name'")]
    public void RenderRejectsInvalidEvaluation(string filename, string message)
    {
        string path = FixturePaths.Get("render", filename);
        Document document = new DocumentReader().Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(path, document)));
        StringAssert.Contains(error.Message, message);
        Assert.IsNotNull(error.SourcePath);
        Assert.IsTrue(error.Line.GetValueOrDefault() > 0);
        Assert.IsTrue(error.Column.GetValueOrDefault() > 0);
    }

    /// <summary>Reports an imported template's original file and position.</summary>
    [TestMethod]
    public void RenderReportsTemplateSourceLocation()
    {
        string input = FixturePaths.Get("render", "missing-inner.rdoc");
        string templatePath = FixturePaths.Get("render", "bundle.html");
        Document document = new DocumentReader().Read(input);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(input, document)));
        Assert.AreEqual(templatePath, error.SourcePath);
        Assert.AreEqual(2, error.Line);
        Assert.AreEqual(File.ReadLines(templatePath).Skip(1).First().IndexOf("{{ hidden }}", StringComparison.Ordinal) + 1, error.Column);
    }

    /// <summary>Reports document body positions relative to the header.</summary>
    [TestMethod]
    public void RenderReportsDocumentSourceLocation()
    {
        string input = FixturePaths.Get("render", "missing-variable.rdoc");
        Document document = new DocumentReader().Read(input);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new TemplateResolver().Resolve(input, document)));
        Assert.AreEqual(input, error.SourcePath);
        Assert.AreEqual(2, error.Line);
        Assert.AreEqual(1, error.Column);
    }

    /// <summary>Enforces ordinal case-sensitive lookups for caller-supplied maps.</summary>
    [TestMethod]
    public void RenderEnforcesCaseSensitiveMaps()
    {
        string path = FixturePaths.Get("render", "case-sensitive.rdoc");
        Document document = new DocumentReader().Read(path);
        document = document with
        {
            Metadata = new Dictionary<string, MetadataValue>(document.Metadata, StringComparer.OrdinalIgnoreCase)
        };
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateRenderer().Render(document, new Dictionary<string, Template>(StringComparer.OrdinalIgnoreCase)));
        StringAssert.Contains(error.Message, "Missing variable 'Name'");

        string importPath = FixturePaths.Get("render", "case-import.rdoc");
        Document importDocument = new DocumentReader().Read(importPath);
        var template = new Template("one", importPath, "ok");
        var templates = new Dictionary<string, Template>(StringComparer.OrdinalIgnoreCase) { ["one"] = template };
        var importError = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(importDocument, templates));
        StringAssert.Contains(importError.Message, "Unknown template 'ONE'");
    }

    /// <summary>Rejects externally supplied template keys that disagree with names.</summary>
    [TestMethod]
    public void RenderRejectsMismatchedTemplateRegistryKeys()
    {
        string path = FixturePaths.Get("render", "missing-import.rdoc");
        Document document = new DocumentReader().Read(path);
        var templates = new Dictionary<string, Template> { ["other"] = new Template("expected", path, "body") };
        Assert.ThrowsExactly<ArgumentException>(() => new TemplateRenderer().Render(document, templates));
    }
}
