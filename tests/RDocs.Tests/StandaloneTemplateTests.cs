using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises standalone template documents and nested includes.</summary>
[TestClass]
public sealed class StandaloneTemplateTests
{
    private readonly DocumentReader _documentReader = new();
    private readonly TemplateResolver _templateResolver = new();
    private readonly TemplateRenderer _templateRenderer = new();
    private readonly DocumentGenerator _documentGenerator = new();

    /// <summary>Renders optional section anchors safely without changing the default output.</summary>
    [TestMethod]
    public void SectionRendersOptionalEscapedId()
    {
        string path = FixturePaths.Get("render", "section.rdoc");
        Document document = _documentReader.Read(path);
        var templates = _templateResolver.Resolve(path, document);
        string html = _templateRenderer.Render(document, templates).Replace("\r\n", "\n");
        Assert.AreEqual("<section class=\"rdoc-section\">\n      <h2>Example</h2>\n      <p>Section text</p>\n    </section>\n" +
            "<section class=\"rdoc-section\" id=\"a&amp;&lt;b&gt;\">\n      <h2>Example</h2>\n      <p>Section text</p>\n    </section>\n", html);

        var metadata = new Dictionary<string, MetadataValue>(document.Metadata)
        {
            ["section_id"] = new(false, new[] { "x\" onmouseover=\"alert(1)" })
        };
        string escaped = _templateRenderer.Render(document with { Metadata = metadata }, templates);
        StringAssert.Contains(escaped, "id=\"x&quot; onmouseover=&quot;alert(1)\"");

        metadata["section_id"] = new(false, new[] { "" });
        string empty = _templateRenderer.Render(document with { Metadata = metadata }, templates);
        Assert.AreEqual(0, empty.Split(" id=\"").Length - 1);
    }

    /// <summary>Renders nested sidebar links and escaped values from the standalone component.</summary>
    [TestMethod]
    public void SidebarRendersNestedPages()
    {
        string path = FixturePaths.Get("render", "sidebar.rdoc");
        Document document = _documentReader.Read(path);
        string html = _templateRenderer.Render(document, _templateResolver.Resolve(path, document));
        string expected = File.ReadAllText(FixturePaths.Get("render", "sidebar.expected.html"));
        Assert.AreEqual(expected.Replace("\r\n", "\n"), html.Replace("\r\n", "\n"));
    }

    /// <summary>Renders the supported depth and rejects deeper sidebars without truncation.</summary>
    [TestMethod]
    public void SidebarEnforcesImportDepth()
    {
        string path = FixturePaths.Get("render", "sidebar.rdoc");
        /* Renders a generated chain through the real standalone template. */
        string RenderDepth(int levels)
        {
            var source = new System.Text.StringBuilder("%INCLUDE:\n  - ../templates/HTMLKit/navigation.rdoc\nlabel: Docs\npages:\n");
            for (int i = 0; i < levels; i++)
            {
                source.Append(' ', 2 + i * 4).Append("- title: Page\n");
                source.Append(' ', 4 + i * 4).Append("href: page.html\n");
                if (i + 1 < levels) source.Append(' ', 4 + i * 4).Append("children:\n");
            }
            source.Append("---\n{% IMPORT sidebar WITH label, pages %}");
            Document document = new YamlParser().ParseDocument(source.ToString(), path);
            return _templateRenderer.Render(document, _templateResolver.Resolve(path, document));
        }

        string html = RenderDepth(63);
        Assert.AreEqual(63, html.Split("href=\"page.html\"").Length - 1);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => RenderDepth(64));
        StringAssert.Contains(error.Message, "Import depth limit");
    }

    /// <summary>Renders the standalone procedure with escaped object fields in order.</summary>
    [TestMethod]
    public void ProcedureRendersObjectStepsSafely()
    {
        string path = FixturePaths.Get("render", "procedure.rdoc");
        Document document = _documentReader.Read(path);
        string html = _templateRenderer.Render(document, _templateResolver.Resolve(path, document));
        StringAssert.Contains(html, "Fixture &lt;procedure&gt;");
        StringAssert.Contains(html, "&lt;script&gt;alert(1)&lt;/script&gt;");
        StringAssert.Contains(html, "data-type=\"input\" data-pattern=\"^OK$\" data-fail-pattern=\"^ERROR$\"");
        StringAssert.Contains(html, "data-type=\"file\" data-pattern=\"^DONE$\" data-fail-pattern=\"\"");
        StringAssert.Contains(html, "class=\"rdoc-procedure-next\" type=\"button\" hidden>Next</button>");
        StringAssert.Contains(html, "class=\"rdoc-procedure-progress\" role=\"status\" aria-live=\"polite\"");
        Assert.IsTrue(html.IndexOf("data-type=\"check\"", StringComparison.Ordinal) <
            html.IndexOf("data-type=\"text\"", StringComparison.Ordinal));
    }

    /// <summary>Allows the optional procedure to be included beside the core starter.</summary>
    [TestMethod]
    public void ProcedureCanBeIncludedWithStarter()
    {
        string path = FixturePaths.Get("render", "procedure.rdoc");
        Document source = _documentReader.Read(path);
        Document document = source with
        {
            Includes = new[] { "../templates/HTMLKit/starter.rdoc", "../templates/HTMLKit/procedure.rdoc" }
        };
        string html = _templateRenderer.Render(document, _templateResolver.Resolve(path, document));
        StringAssert.Contains(html, "Fixture &lt;procedure&gt;");
    }

    /// <summary>Includes an HTML definition alongside an RDocs definition with no metadata.</summary>
    [TestMethod]
    public void AuthoringExampleCombinesTemplateFormats()
    {
        string path = FixturePaths.Get("examples", "authoring.rdoc");
        Document document = _documentReader.Read(path);
        var templates = _templateResolver.Resolve(path, document);
        Assert.AreEqual(FixturePaths.Get("examples", "footer.html"), templates["example_footer"].Path);
        Assert.AreEqual(FixturePaths.Get("templates", "HTMLKit", "page_end.rdoc"), templates["page_end"].Path);
        var defaults = templates["page_end"].Defaults;
        Assert.IsNotNull(defaults);
        Assert.HasCount(0, defaults);
        string html = _templateRenderer.Render(document, templates);
        StringAssert.Contains(html, "<footer>Made with RDocs &amp; HTMLKit</footer>");
        StringAssert.Contains(html, "</main>");
        StringAssert.Contains(html, "</html>");
    }

    /// <summary>Layers defaults under full or explicitly selected caller values.</summary>
    [TestMethod]
    public void DefaultsAndOverridesFlowThroughNestedImports()
    {
        string path = FixturePaths.Get("standalone", "main.rdoc");
        Document document = _documentReader.Read(path);
        string output = _templateRenderer.Render(document, _templateResolver.Resolve(path, document));
        Assert.AreEqual("Caller &amp; title|Default suffix|onetwo|visible\n" +
            "Explicit &lt;value&gt;|Default suffix|onetwo\n" +
            "[Explicit &lt;value&gt;|Default suffix|onetwo]\n", output.Replace("\r\n", "\n"));
    }

    /// <summary>Reports invalid defaults at the included document's header.</summary>
    [TestMethod]
    public void InvalidDefaultReportsSource()
    {
        string path = FixturePaths.Get("standalone", "invalid.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            _templateResolver.Resolve(path, _documentReader.Read(path)));
        Assert.AreEqual(FixturePaths.Get("standalone", "invalid-default.rdoc"), error.SourcePath);
        Assert.AreEqual(1, error.Line);
    }

    /// <summary>Reports missing variables at the definition's actual body location.</summary>
    [TestMethod]
    public void MissingDefaultReportsTemplateBodyLocation()
    {
        string path = FixturePaths.Get("standalone", "missing.rdoc");
        Document document = _documentReader.Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            _templateRenderer.Render(document, _templateResolver.Resolve(path, document)));
        Assert.AreEqual(FixturePaths.Get("standalone", "missing-default.rdoc"), error.SourcePath);
        Assert.AreEqual(2, error.Line);
        StringAssert.Contains(error.Message, "Missing variable 'absent'");
    }

    /// <summary>Requires every explicit source even when the target has a default.</summary>
    [TestMethod]
    public void MissingOverrideSourceDoesNotFallBackToDefault()
    {
        string path = FixturePaths.Get("standalone", "missing-override.rdoc");
        Document document = _documentReader.Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            _templateRenderer.Render(document, _templateResolver.Resolve(path, document)));
        Assert.AreEqual(path, error.SourcePath);
        StringAssert.Contains(error.Message, "Missing variable 'absent'");
    }

    /// <summary>Rejects recursive file includes before rendering.</summary>
    [TestMethod]
    public void IncludeCyclesAreRejected()
    {
        string path = FixturePaths.Get("standalone", "cycle.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            _templateResolver.Resolve(path, _documentReader.Read(path)));
        StringAssert.Contains(error.Message, "Include cycle");
    }

    /// <summary>Protects include-only documents as well as definitions from replacement.</summary>
    [TestMethod]
    public void IncludeOnlyDocumentsCannotBeOutput()
    {
        string path = FixturePaths.Get("standalone", "main.rdoc");
        string bundle = FixturePaths.Get("standalone", "kit", "bundle.rdoc");
        string before = File.ReadAllText(bundle);
        Assert.ThrowsExactly<RDocsFormatException>(() => _documentGenerator.Generate(path, bundle));
        Assert.AreEqual(before, File.ReadAllText(bundle));
    }

    /// <summary>Manifest preflight protects include-only and nested documents across pages.</summary>
    [TestMethod]
    [DataRow("protect-bundle.yaml", "kit/bundle.rdoc")]
    [DataRow("protect-greeting.yaml", "kit/parts/greeting.rdoc")]
    public void ManifestProtectsEveryNestedInclude(string manifestFixture, string target)
    {
        string manifest = FixturePaths.Get("standalone", "manifests", manifestFixture);
        string protectedFile = FixturePaths.Get("standalone", target);
        byte[] before = File.ReadAllBytes(protectedFile);
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
        StringAssert.Contains(error.ToString(), "included template");
        CollectionAssert.AreEqual(before, File.ReadAllBytes(protectedFile));
    }
}
