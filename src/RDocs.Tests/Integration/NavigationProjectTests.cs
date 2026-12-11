using RDocs.Core.Projects;

namespace RDocs.Tests.Integration;

/// <summary>Exercises project navigation and contents through real project builds.</summary>
[TestClass]
public sealed class NavigationProjectTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-nav-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates a project with an evaluated document.</summary>
    [TestInitialize]
    public void SetUp()
    {
        Directory.CreateDirectory(Path.Combine(_root, "content"));
        File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"),
            "---\n# Guide\n## Hello world\n## Hello world\n### Explicit {{ \"{#hello-world}\" }}\n## Caf\u00e9 & tea\n");
    }

    /// <summary>Removes the temporary project.</summary>
    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>Builds encoded relative navigation and a TOC with collision-free heading IDs.</summary>
    [TestMethod]
    public void Build_NavigationAndToc_UsesDeclaredOutputsAndSharedIds()
    {
        string path = WriteProject("""
            sourceDirectory: content
            outputDirectory: output
            navigation:
              items:
                - label: Home & guide
                  page: index.html
                  children:
                    - label: Nested
                      page: "guide/My page.html"
                    - label: Help
                      href: https://example.com/help
            documents:
              - input: one.rdoc
                output: index.html
              - input: one.rdoc
                output: "guide/My page.html"
                toc:
                  enabled: true
                  minLevel: 2
                  maxLevel: 3
            """);
        using var project = RDocProject.Load(path);
        project.Render();
        project.Build();
        string root = File.ReadAllText(Path.Combine(_root, "output", "index.html"));
        string nested = File.ReadAllText(Path.Combine(_root, "output", "guide", "My page.html"));
        StringAssert.Contains(root, "href=\"guide/My%20page.html\"");
        StringAssert.Contains(nested, "href=\"../index.html\"");
        StringAssert.Contains(nested, "Home &amp; guide");
        StringAssert.Contains(nested, "aria-current=\"page\"");
        StringAssert.Contains(nested, "href=\"#hello-world-2\"");
        StringAssert.Contains(nested, "id=\"hello-world-2\"");
        StringAssert.Contains(nested, "id=\"hello-world-3\"");
        StringAssert.Contains(nested, "id=\"hello-world\"");
        StringAssert.Contains(nested, "href=\"#caf-tea\"");
        Assert.IsFalse(root.Contains("id=\"hello-world-2\"", StringComparison.Ordinal));
    }

    /// <summary>Reports invalid declarations at the offending configuration property.</summary>
    [TestMethod]
    [DataRow("page: missing.html", "page: missing.html")]
    [DataRow("href: javascript:alert", "href: javascript:alert")]
    [DataRow("fragment: test", "fragment: test")]
    public void Load_InvalidNavigation_ReportsSourceLocation(string item, string line)
    {
        string yaml = "sourceDirectory: content\noutputDirectory: output\nnavigation:\n  items:\n    - label: Test\n      " + item +
            "\ndocuments:\n  - input: one.rdoc\n    output: index.html\n";
        string path = WriteProject(yaml);
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(path));
        int lineNumber = Array.FindIndex(yaml.Split('\n'), value => value.Contains(line, StringComparison.Ordinal)) + 1;
        StringAssert.Contains(exception.Message, $"{path}:{lineNumber}:");
    }

    /// <summary>Rejects invalid TOC options and duplicate menu destinations.</summary>
    [TestMethod]
    public void Load_InvalidTocAndDuplicateDestination_RejectsConfiguration()
    {
        string toc = "sourceDirectory: content\noutputDirectory: output\ndocuments:\n  - input: one.rdoc\n    output: index.html\n    toc:\n      enabled: true\n      minLevel: 4\n      maxLevel: 2\n";
        var tocError = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(WriteProject(toc)));
        StringAssert.Contains(tocError.Message, ":8:");
        string menu = "sourceDirectory: content\noutputDirectory: output\nnavigation:\n  items:\n    - label: One\n      page: index.html\n    - label: Two\n      page: index.html\ndocuments:\n  - input: one.rdoc\n    output: index.html\n";
        var menuError = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(WriteProject(menu)));
        StringAssert.Contains(menuError.Message, "Duplicate navigation destination");
    }

    /// <summary>Rejects fragments containing a trailing newline instead of matching a partial value.</summary>
    [TestMethod]
    [DataRow("page: index.html\n      fragment: \"valid\\n\"")]
    [DataRow("href: \"#valid\\n\"")]
    public void Load_FragmentEndingInNewline_IsRejected(string destination)
    {
        string yaml = "sourceDirectory: content\noutputDirectory: output\nnavigation:\n  items:\n    - label: Test\n      " + destination +
            "\ndocuments:\n  - input: one.rdoc\n    output: index.html\n";
        var error = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(WriteProject(yaml)));
        StringAssert.Contains(error.Message, "fragment");
    }

    /// <summary>Points invalid sequence items to their own YAML line rather than the parent list.</summary>
    [TestMethod]
    public void Load_InvalidNavigationItem_ReportsItemLocation()
    {
        string yaml = "sourceDirectory: content\noutputDirectory: output\nnavigation:\n  items:\n    - label: Parent\n      children:\n        - invalid\ndocuments:\n  - input: one.rdoc\n    output: index.html\n";
        string path = WriteProject(yaml);
        var error = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(path));
        StringAssert.Contains(error.Message, $"{path}:7:");
    }

    /// <summary>Rejects excessive menu depth and TOC configuration on raw outputs.</summary>
    [TestMethod]
    public void Load_InvalidDepthAndRawToc_RejectsConfiguration()
    {
        string prefix = "sourceDirectory: content\noutputDirectory: output\n";
        string depth = prefix + "navigation:\n  items:\n    - label: One\n      children:\n        - label: Two\n          children:\n            - label: Three\n              children:\n                - label: Four\n                  page: index.html\ndocuments:\n  - input: one.rdoc\n    output: index.html\n";
        var error = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(WriteProject(depth)));
        StringAssert.Contains(error.Message, "at most three");
        StringAssert.Contains(error.Message, ":10:");
        string raw = prefix + "documents:\n  - input: one.rdoc\n    output: page.md\n    toc:\n      enabled: true\n";
        var rawError = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(WriteProject(raw)));
        StringAssert.Contains(rawError.Message, "only supported for HTML");
        StringAssert.Contains(rawError.Message, ":6:");
    }

    /// <summary>Reserves heading IDs before assigning disclosure identifiers and escapes labels.</summary>
    [TestMethod]
    public void Build_MenuAndHeadingIds_AvoidCollisionsAndEscapeLabels()
    {
        File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "---\n## Title {{ \"{#rdocs-nav-1}\" }}");
        string config = """
            sourceDirectory: content
            outputDirectory: output
            navigation:
              items:
                - label: "Guide <unsafe>"
                  children:
                    - label: Section
                      page: index.html
                      fragment: rdocs-nav-1
            documents:
              - input: one.rdoc
                output: index.html
                toc:
                  enabled: true
            """;
        using var project = RDocProject.Load(WriteProject(config));
        project.Render();
        project.Build();
        string html = File.ReadAllText(Path.Combine(_root, "output", "index.html"));
        StringAssert.Contains(html, "id=\"rdocs-nav-1\"");
        StringAssert.Contains(html, "aria-controls=\"rdocs-nav-2\"");
        StringAssert.Contains(html, "href=\"#rdocs-nav-1\"");
        StringAssert.Contains(html, "Guide &lt;unsafe&gt;");
    }

    /// <summary>Rejects missing slots and ambiguous heading IDs only when contents are requested.</summary>
    [TestMethod]
    public void Render_RequestedToc_RejectsMissingSlotAndDuplicateHeadingIds()
    {
        Directory.CreateDirectory(Path.Combine(_root, "templates"));
        File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<title>{{title}}</title><main>{{body}}</main>");
        string config = "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: output\ndocuments:\n  - input: one.rdoc\n    output: index.html\n    toc:\n      enabled: true\n";
        using (var project = RDocProject.Load(WriteProject(config)))
        {
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Render());
            StringAssert.Contains(error.InnerException!.Message, "{{toc}}");
        }
        File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<title>{{title}}</title>{{toc}}<main>{{body}}</main>");
        File.WriteAllText(Path.Combine(_root, "content", "one.rdoc"), "---\n## First {{ \"{#same}\" }}\n## Second {{ \"{#same}\" }}");
        using var duplicate = RDocProject.Load(WriteProject(config));
        var duplicateError = Assert.ThrowsExactly<RDocProjectBuildException>(() => duplicate.Render());
        StringAssert.Contains(duplicateError.InnerException!.Message, "Duplicate heading ID");
    }

    /// <summary>Requires a configured menu slot and a heading ID slot for an enabled contents list.</summary>
    [TestMethod]
    public void Render_CustomTemplates_RequireOptedInSlots()
    {
        Directory.CreateDirectory(Path.Combine(_root, "templates"));
        File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<title>{{title}}</title><main>{{body}}</main>{{toc}}");
        string config = "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: output\nnavigation:\n  items:\n    - label: Home\n      page: index.html\ndocuments:\n  - input: one.rdoc\n    output: index.html\n    toc:\n      enabled: true\n";
        using (var project = RDocProject.Load(WriteProject(config)))
        {
            var error = Assert.ThrowsExactly<RDocProjectBuildException>(() => project.Render());
            StringAssert.Contains(error.InnerException!.Message, "{{navigation}}");
        }
        File.WriteAllText(Path.Combine(_root, "templates", "page.html"), "<title>{{title}}</title>{{navigation}}<main>{{body}}</main>{{toc}}");
        File.WriteAllText(Path.Combine(_root, "templates", "heading.html"), "<h{{level}}>{{children}}</h{{level}}>");
        using var withHeading = RDocProject.Load(WriteProject(config));
        var headingError = Assert.ThrowsExactly<RDocProjectBuildException>(() => withHeading.Render());
        StringAssert.Contains(headingError.InnerException!.Message, "{{idAttribute}}");
    }

    /// <summary>Writes a project configuration and returns its path.</summary>
    private string WriteProject(string yaml)
    {
        string path = Path.Combine(_root, "project.yaml");
        File.WriteAllText(path, yaml);
        return path;
    }
}
