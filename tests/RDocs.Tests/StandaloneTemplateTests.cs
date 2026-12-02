using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises standalone template documents and nested includes.</summary>
[TestClass]
public sealed class StandaloneTemplateTests
{
    /// <summary>Includes an HTML definition alongside an RDocs definition with no metadata.</summary>
    [TestMethod]
    public void AuthoringExampleCombinesTemplateFormats()
    {
        string path = FixturePaths.Get("examples", "authoring.rdoc");
        Document document = DocumentReader.Read(path);
        var templates = TemplateResolver.Resolve(path, document);
        Assert.AreEqual(FixturePaths.Get("examples", "footer.html"), templates["example_footer"].Path);
        Assert.AreEqual(FixturePaths.Get("templates", "HTMLKit", "page_end.rdoc"), templates["page_end"].Path);
        var defaults = templates["page_end"].Defaults;
        Assert.IsNotNull(defaults);
        Assert.HasCount(0, defaults);
        string html = TemplateRenderer.Render(document, templates);
        StringAssert.Contains(html, "<footer>Made with RDocs &amp; HTMLKit</footer>");
        StringAssert.Contains(html, "</main>");
        StringAssert.Contains(html, "</html>");
    }

    /// <summary>Layers defaults under full or explicitly selected caller values.</summary>
    [TestMethod]
    public void DefaultsAndOverridesFlowThroughNestedImports()
    {
        string path = FixturePaths.Get("standalone", "main.rdoc");
        Document document = DocumentReader.Read(path);
        string output = TemplateRenderer.Render(document, TemplateResolver.Resolve(path, document));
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
            TemplateResolver.Resolve(path, DocumentReader.Read(path)));
        Assert.AreEqual(FixturePaths.Get("standalone", "invalid-default.rdoc"), error.SourcePath);
        Assert.AreEqual(1, error.Line);
    }

    /// <summary>Reports missing variables at the definition's actual body location.</summary>
    [TestMethod]
    public void MissingDefaultReportsTemplateBodyLocation()
    {
        string path = FixturePaths.Get("standalone", "missing.rdoc");
        Document document = DocumentReader.Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            TemplateRenderer.Render(document, TemplateResolver.Resolve(path, document)));
        Assert.AreEqual(FixturePaths.Get("standalone", "missing-default.rdoc"), error.SourcePath);
        Assert.AreEqual(2, error.Line);
        StringAssert.Contains(error.Message, "Missing variable 'absent'");
    }

    /// <summary>Requires every explicit source even when the target has a default.</summary>
    [TestMethod]
    public void MissingOverrideSourceDoesNotFallBackToDefault()
    {
        string path = FixturePaths.Get("standalone", "missing-override.rdoc");
        Document document = DocumentReader.Read(path);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            TemplateRenderer.Render(document, TemplateResolver.Resolve(path, document)));
        Assert.AreEqual(path, error.SourcePath);
        StringAssert.Contains(error.Message, "Missing variable 'absent'");
    }

    /// <summary>Rejects recursive file includes before rendering.</summary>
    [TestMethod]
    public void IncludeCyclesAreRejected()
    {
        string path = FixturePaths.Get("standalone", "cycle.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() =>
            TemplateResolver.Resolve(path, DocumentReader.Read(path)));
        StringAssert.Contains(error.Message, "Include cycle");
    }

    /// <summary>Protects include-only documents as well as definitions from replacement.</summary>
    [TestMethod]
    public void IncludeOnlyDocumentsCannotBeOutput()
    {
        string path = FixturePaths.Get("standalone", "main.rdoc");
        string bundle = FixturePaths.Get("standalone", "kit", "bundle.rdoc");
        string before = File.ReadAllText(bundle);
        Assert.ThrowsExactly<RDocsFormatException>(() => DocumentGenerator.Generate(path, bundle));
        Assert.AreEqual(before, File.ReadAllText(bundle));
    }

    /// <summary>Manifest preflight protects include-only and nested documents across pages.</summary>
    [TestMethod]
    [DataRow("kit/bundle.rdoc")]
    [DataRow("kit/parts/greeting.rdoc")]
    public void ManifestProtectsEveryNestedInclude(string target)
    {
        string directory = Path.Combine(Path.GetTempPath(), $"rdocs-standalone-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string source = FixturePaths.Get("standalone");
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(directory, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
            string manifest = Path.Combine(directory, "site.yaml");
            File.WriteAllText(manifest, $"documents:\n  - source: main.rdoc\n    output: {target}\n");
            string protectedFile = Path.Combine(directory, target.Replace('/', Path.DirectorySeparatorChar));
            byte[] before = File.ReadAllBytes(protectedFile);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { "build", manifest }, output, error));
            StringAssert.Contains(error.ToString(), "included template");
            CollectionAssert.AreEqual(before, File.ReadAllBytes(protectedFile));
        }
        finally { Directory.Delete(directory, true); }
    }
}
