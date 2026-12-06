using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocDocumentTests
{
    /// <summary>
    /// Verifies YAML variables cannot be reused in any loop binding position.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR clash IN 1 %}{% ENDFOR %}")]
    [DataRow("{% FOREACH clash IN items %}{% ENDFOR %}")]
    [DataRow("{% FOREACH first, clash IN items %}{% ENDFOR %}")]
    [DataRow("{% FOREACH first IN items INDEX clash %}{% ENDFOR %}")]
    public void Render_LoopBindingCollidingWithData_ThrowsLocatedError(string template)
    {
        var path = AbsolutePath("collision.rdoc");
        var raw = "clash: 1\n---\n" + template;
        var document = new RDocDocument(path, raw);
        var renderer = new RDocRenderer(document,
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        StringAssert.Contains(exception.Message, "clash");
        Assert.AreEqual(path, exception.Location?.SourceName);
        Assert.AreEqual(raw.LastIndexOf("clash", StringComparison.Ordinal), exception.Location?.Offset);
        Assert.AreEqual(3, exception.Location?.Line);
    }

    /// <summary>
    /// Verifies INCLUDE targets may reuse visible data names.
    /// </summary>
    [TestMethod]
    [DataRow("{% INCLUDE \"part\" WITH source AS clash %}")]
    [DataRow("{% INCLUDE \"part\" WITH clash %}")]
    public void Constructor_IncludeBindingMatchingData_IsAccepted(string template)
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "part"), "---\n");
            var document = new RDocDocument(Path.Combine(directory, "collision.rdoc"), "clash: 1\n---\n" + template);
            Assert.IsTrue(document.Template.Sections.Count > 0);
        });
    }

    /// <summary>
    /// Verifies reserved INCLUDE aliases report the alias location in a document.
    /// </summary>
    [TestMethod]
    public void Constructor_IncludeReservedAlias_ThrowsLocatedError()
    {
        WithTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "reserved-include.rdoc");
            File.WriteAllText(Path.Combine(directory, "part"), "---\n");
            const string raw = "data: 1\n---\n{% INCLUDE \"part\" WITH data AS Math %}";
            var error = Assert.ThrowsExactly<TemplateParseException>(() => new RDocDocument(path, raw));
            Assert.AreEqual(path, error.Location?.SourceName);
            Assert.AreEqual(raw.IndexOf("Math", StringComparison.Ordinal), error.Location?.Offset);
            Assert.AreEqual(3, error.Location?.Line);
            StringAssert.Contains(error.Message, "Math");
        });
    }

    /// <summary>
    /// Performs the constructor exposes file path operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesFilePath()
    {
        var document = CreateDocument();

        Assert.AreEqual(AbsolutePath("example.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Performs the constructor exposes data operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesData()
    {
        var document = CreateDocument();

        Assert.AreEqual("RDocs", document.Data["title"]);
    }

    /// <summary>
    /// Performs the constructor exposes template operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesTemplate()
    {
        var document = CreateDocument();

        Assert.AreEqual("# {{ title }}", document.Template.Text);
    }

    /// <summary>
    /// Verifies that the parsed document retains its path and raw text.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesPathAndRawText()
    {
        var raw = "title: RDocs\n---\nBody";
        var document = new RDocDocument(AbsolutePath("example.rdoc"), raw);

        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual(AbsolutePath("example.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Verifies that construction rejects relative file paths.
    /// </summary>
    [TestMethod]
    public void Constructor_RelativeFilePath_ThrowsLocatedParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument("relative/example.rdoc", "---\nBody"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual("relative/example.rdoc", exception.Location.Value.SourceName);
        StringAssert.Contains(exception.Message, "must be absolute");
    }

    /// <summary>
    /// Verifies the path-only constructor also rejects relative file paths before reading.
    /// </summary>
    [TestMethod]
    public void Constructor_PathOnlyRelativeFilePath_ThrowsLocatedParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument("relative/example.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual("relative/example.rdoc", exception.Location.Value.SourceName);
        StringAssert.Contains(exception.Message, "must be absolute");
    }

    /// <summary>
    /// Verifies the path-only constructor reads and parses the file.
    /// </summary>
    [TestMethod]
    public void Constructor_FilePath_ReadsDocument()
    {
        var path = Path.GetFullPath(Fixture("complete.rdoc"));

        var document = new RDocDocument(path);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(path, document.Template.Sections[0].Location.SourceName);
        Assert.AreEqual("It's RDocs", document.Data["name"]);
    }

    /// <summary>
    /// Verifies that the document retains its constructor inputs and framed raw sections.
    /// </summary>
    [TestMethod]
    public void Constructor_StoresPathRawTextAndSplitSections()
    {
        var path = AbsolutePath("docs/example.rdoc");
        const string raw = "title: Example\r\n---\r\n# {{ title }}\r\n";

        var document = new RDocDocument(path, raw);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual("title: Example\r\n", document.RawYaml);
        Assert.AreEqual("# {{ title }}\r\n", document.RawTemplate);
        Assert.AreEqual("# {{ title }}\r\n", document.Template.Text);
    }

    /// <summary>
    /// Verifies BOM-prefixed metadata and CRLF source locations.
    /// </summary>
    [TestMethod]
    public void Constructor_BomAndCrLf_PreservesTemplateAndLocations()
    {
        var document = new RDocDocument(
            AbsolutePath("bom.rdoc"),
            "\uFEFFtitle: Example\r\n---\r\n{{ title }}");

        Assert.AreEqual("Example", document.Data["title"]);
        Assert.AreEqual("{{ title }}", document.Template.Text);
        var expression = (RDocs.Core.Parsing.Templates.ExpressionTemplateSection)document.Template.Sections[0];
        Assert.AreEqual(3, expression.Location.Line);
        Assert.AreEqual(4, expression.Location.Column);
        Assert.AreEqual(25, expression.Location.Offset);
    }

    /// <summary>
    /// Verifies an empty body produces no parsed template sections.
    /// </summary>
    [TestMethod]
    [DataRow("---")]
    [DataRow("---\n")]
    [DataRow("---\r\n")]
    public void Constructor_EmptyBody_ProducesNoSections(string raw)
    {
        var document = new RDocDocument(AbsolutePath("empty.rdoc"), raw);

        Assert.IsEmpty(document.Template.Text);
        Assert.IsEmpty(document.Template.Sections);
    }

    [TestMethod]
    public void Constructor_Imports_MergeInOrderAndIgnoreImportedTemplates()
    {
        WithTemporaryDirectory(directory =>
        {
            Directory.CreateDirectory(Path.Combine(directory, "nested"));
            File.WriteAllText(Path.Combine(directory, "base.rdoc"), "baseData: yes\nshared: base\n---\n{% INVALID %}");
            File.WriteAllText(Path.Combine(directory, "nested", "first.rdoc"), "%IMPORT:\n  - ../base.rdoc\nfirst: yes\nshared: first\nmap:\n  a: first\n---\n{{ unterminated");
            File.WriteAllText(Path.Combine(directory, "second.rdoc"), "shared: second\nmap:\n  b: second\nonlySecond: yes\n---\n{% CALL \"removed\" %}");
            var path = Path.Combine(directory, "parent.rdoc");
            var document = new RDocDocument(path, "%IMPORT:\n  - nested/first.rdoc\n%IMPORT:\n  - second.rdoc\nshared: parent\nlocal: yes\n---\n{{ shared }}");

            Assert.AreEqual("yes", document.Data["baseData"]);
            Assert.AreEqual("yes", document.Data["first"]);
            Assert.AreEqual("yes", document.Data["onlySecond"]);
            Assert.AreEqual("parent", document.Data["shared"]);
            var map = (Dictionary<string, object?>)document.Data["map"]!;
            Assert.AreEqual("second", map["b"]);
            Assert.IsFalse(map.ContainsKey("a"));
            Assert.IsFalse(document.Data.ContainsKey("%IMPORT"));
            var renderer = new RDocRenderer(document, new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["shared"] = "override" }));
            Assert.AreEqual("override", renderer.RenderMarkdown());
        });
    }

    [TestMethod]
    public void Constructor_Imports_LaterImportsOverrideEarlierAndCanBeRepeated()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "one.rdoc"), "entry: one\n---\n");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"), "entry: two\n---\n");
            var path = Path.Combine(directory, "root.rdoc");
            var document = new RDocDocument(path, "%IMPORT:\n  - one.rdoc\n  - two.rdoc\n---\n");
            var repeated = new RDocDocument(path, "%IMPORT:\n  - one.rdoc\n  - two.rdoc\n  - one.rdoc\n---\n");

            Assert.AreEqual("two", document.Data["entry"]);
            Assert.AreEqual("one", repeated.Data["entry"]);
        });
    }

    [TestMethod]
    public void Constructor_Imports_LocalNullAndCaseDistinctKeysReplaceOnlyMatchingValues()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "data.rdoc"), "name: imported\nName: distinct\n---\n");
            var document = new RDocDocument(Path.Combine(directory, "root.rdoc"), "%IMPORT:\n  - data.rdoc\nname: null\n---\n");

            Assert.IsTrue(document.Data.ContainsKey("name"));
            Assert.IsNull(document.Data["name"]);
            Assert.AreEqual("distinct", document.Data["Name"]);
        });
    }

    [TestMethod]
    public void Constructor_Imports_SharedDependencyIsLoaded()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "shared.rdoc"), "shared: yes\n---\n");
            File.WriteAllText(Path.Combine(directory, "left.rdoc"), "%IMPORT:\n  - shared.rdoc\nleft: yes\n---\n");
            File.WriteAllText(Path.Combine(directory, "right.rdoc"), "%IMPORT:\n  - shared.rdoc\nright: yes\n---\n");
            var document = new RDocDocument(Path.Combine(directory, "root.rdoc"), "%IMPORT:\n  - left.rdoc\n  - right.rdoc\n---\n");

            Assert.AreEqual("yes", document.Data["shared"]);
            Assert.AreEqual("yes", document.Data["left"]);
            Assert.AreEqual("yes", document.Data["right"]);
        });
    }

    [TestMethod]
    [DataRow("%IMPORT: shared.rdoc\n")]
    [DataRow("%IMPORT:\n  source: shared.rdoc\n")]
    [DataRow("%IMPORT:\n  - 42\n")]
    [DataRow("%IMPORT:\n  - \"  \"\n")]
    [DataRow("%IMPORT:\n")]
    public void Constructor_InvalidImport_ThrowsLocatedError(string yaml)
    {
        var path = AbsolutePath("root.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(path, yaml + "---\nBody"));

        Assert.AreEqual(path, exception.Location?.SourceName);
        StringAssert.Contains(exception.Message, "%IMPORT");
    }

    [TestMethod]
    [DataRow("name: local\n%IMPORT:\n  - missing.rdoc\n", 2)]
    [DataRow("%OTHER: value\n%IMPORT:\n  - missing.rdoc\n", 2)]
    [DataRow("%IMPORT:\n  - missing.rdoc\nname: local\n%IMPORT:\n  - missing.rdoc\n", 4)]
    public void Constructor_ImportAfterData_ThrowsBeforeLoading(string yaml, int line)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(AbsolutePath("root.rdoc"), yaml + "---\nBody"));

        Assert.AreEqual(line, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "precede");
    }

    [TestMethod]
    public void Constructor_MissingImport_ReportsImportLocationAndCause()
    {
        WithTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "root.rdoc");
            var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(path, "%IMPORT:\n  - missing.rdoc\n---\n"));
            Assert.AreEqual(path, exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            Assert.IsInstanceOfType<FileNotFoundException>(exception.InnerException);
        });
    }

    [TestMethod]
    public void Constructor_ImportedDocumentWithLateImport_ReportsChildLocation()
    {
        WithTemporaryDirectory(directory =>
        {
            var child = Path.Combine(directory, "child.rdoc");
            File.WriteAllText(child, "entry: 1\n%IMPORT:\n  - missing.rdoc\n---\n");
            var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(Path.Combine(directory, "root.rdoc"), "%IMPORT:\n  - child.rdoc\n---\n"));
            Assert.AreEqual(child, exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            StringAssert.Contains(exception.Message, "precede");
        });
    }

    [TestMethod]
    public void Constructor_AbsoluteImport_ThrowsLocatedError()
    {
        var path = AbsolutePath("root.rdoc");
        var absolute = AbsolutePath("child.rdoc").Replace("\\", "/");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(path, $"%IMPORT:\n  - \"{absolute}\"\n---\n"));
        Assert.AreEqual(2, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "relative");
    }

    [TestMethod]
    public void Constructor_InvalidImportedYaml_ReportsChildLocation()
    {
        WithTemporaryDirectory(directory =>
        {
            var child = Path.Combine(directory, "child.rdoc");
            File.WriteAllText(child, "x: 1\nx: 2\n---\nignored");
            var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(Path.Combine(directory, "root.rdoc"), "%IMPORT:\n  - child.rdoc\n---\n"));
            Assert.AreEqual(child, exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
        });
    }

    /// <summary>
    /// Verifies unrelated directives retain their prior data and duplicate-key behavior.
    /// </summary>
    [TestMethod]
    public void Constructor_OtherDirective_RemainsDataAndRejectsDuplicates()
    {
        var path = AbsolutePath("root.rdoc");
        var document = new RDocDocument(path, "%OTHER: value\n---\nBody");
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(path, "%OTHER: first\n%OTHER: second\n---\nBody"));

        Assert.AreEqual("value", document.Data["%OTHER"]);
        Assert.AreEqual(2, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "Duplicate YAML mapping key");
    }

    /// <summary>
    /// Verifies the direct path constructor exposes the underlying file I/O failure.
    /// </summary>
    [TestMethod]
    public void Constructor_MissingFile_PreservesIoException()
    {
        WithTemporaryDirectory(directory =>
        {
            var path = Path.Combine(directory, "missing.rdoc");

            var exception = Assert.ThrowsExactly<FileNotFoundException>(() => new RDocDocument(path));

            Assert.AreEqual(path, exception.FileName);
        });
    }

    /// <summary>
    /// Verifies cycles are reported at the import that closes the active path.
    /// </summary>
    [TestMethod]
    [DataRow("self.rdoc", "self.rdoc", "self.rdoc")]
    [DataRow("indirect-root.rdoc", "indirect-child.rdoc", "indirect-root.rdoc")]
    [DataRow("normalized.rdoc", "normalized.rdoc", "normalized.rdoc")]
    public void Constructor_ImportCycle_ReportsClosingImport(string root, string source, string target)
    {
        WithImportFixtures(directory =>
        {
            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(Path.Combine(directory, root)));

            Assert.AreEqual(Path.Combine(directory, source), exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            Assert.IsTrue(exception.Location?.Column > 0);
            StringAssert.Contains(exception.Message, "Circular %IMPORT");
            StringAssert.Contains(exception.Message, Path.Combine(directory, target));
        });
    }

    /// <summary>
    /// Verifies supplied root text is validated rather than rereading the root file.
    /// </summary>
    [TestMethod]
    public void Constructor_ImportCycle_UsesSuppliedRootText()
    {
        WithImportFixtures(directory =>
        {
            var path = Path.Combine(directory, "diamond.rdoc");
            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(path, "%IMPORT:\n  - diamond.rdoc\n---\n"));

            Assert.AreEqual(path, exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            StringAssert.Contains(exception.Message, path);
        });
    }

    /// <summary>
    /// Verifies import path comparison follows the platform's case conventions.
    /// </summary>
    [TestMethod]
    public void Constructor_ImportPaths_UsePlatformCaseComparison()
    {
        WithTemporaryDirectory(directory =>
        {
            var root = Path.Combine(directory, "root.rdoc");
            if (OperatingSystem.IsWindows())
            {
                var exception = Assert.ThrowsExactly<DocumentParseException>(
                    () => new RDocDocument(root, "%IMPORT:\n  - ROOT.rdoc\n---\n"));
                Assert.AreEqual(root, exception.Location?.SourceName);
                StringAssert.Contains(exception.Message, "Circular %IMPORT");
            }
            else
            {
                File.WriteAllText(Path.Combine(directory, "ROOT.rdoc"), "entry: distinct\n---\n");
                var document = new RDocDocument(root, "%IMPORT:\n  - ROOT.rdoc\n---\n");
                Assert.AreEqual("distinct", document.Data["entry"]);
            }
        });
    }

    /// <summary>
    /// Verifies shared and repeated imports retain ordered merge precedence.
    /// </summary>
    [TestMethod]
    public void Constructor_SharedAndRepeatedImports_PreservePrecedence()
    {
        WithImportFixtures(directory =>
        {
            var document = new RDocDocument(Path.Combine(directory, "diamond.rdoc"));

            Assert.AreEqual("left", document.Data["entry"]);
            Assert.AreEqual("distinct", document.Data["Name"]);
            Assert.AreEqual("yes", document.Data["local"]);
            Assert.AreEqual("left", new RDocRenderer(document, new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>())).RenderMarkdown().Trim());
        });
    }

    /// <summary>
    /// Verifies an included document runs its own import validation.
    /// </summary>
    [TestMethod]
    public void Render_IncludeWithImportCycle_ReportsIncludedSource()
    {
        WithImportFixtures(directory =>
        {
            var renderer = new RDocRenderer(new RDocDocument(Path.Combine(directory, "include-root.rdoc")), new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
            var exception = Assert.ThrowsExactly<DocumentParseException>(() => renderer.RenderMarkdown());

            Assert.AreEqual(Path.Combine(directory, "self.rdoc"), exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            StringAssert.Contains(exception.Message, "Circular %IMPORT");
        });
    }

    /// <summary>
    /// Verifies long cyclic chains are checked without recursive validation calls.
    /// </summary>
    [TestMethod]
    public void Constructor_DeepImportCycle_ReportsClosingImport()
    {
        WithTemporaryDirectory(directory =>
        {
            const int count = 1500;
            for (var index = 0; index < count; index++)
            {
                var next = (index + 1) % count;
                File.WriteAllText(Path.Combine(directory, $"{index}.rdoc"), $"%IMPORT:\n  - {next}.rdoc\n---\n");
            }

            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(Path.Combine(directory, "0.rdoc")));

            Assert.AreEqual(Path.Combine(directory, $"{count - 1}.rdoc"), exception.Location?.SourceName);
            StringAssert.Contains(exception.Message, Path.Combine(directory, "0.rdoc"));
        });
    }

    /// <summary>
    /// Copies import fixtures to an isolated directory for a test.
    /// </summary>
    private static void WithImportFixtures(Action<string> action)
    {
        WithTemporaryDirectory(directory =>
        {
            var fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Imports");
            foreach (var file in Directory.GetFiles(fixtures))
                File.Copy(file, Path.Combine(directory, Path.GetFileName(file)));
            action(directory);
        });
    }

    /// <summary>
    /// Runs a test action with an isolated temporary directory and removes it afterward.
    /// </summary>
    private static void WithTemporaryDirectory(Action<string> action)
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            action(directory);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Creates document.
    /// </summary>
    private static RDocDocument CreateDocument()
    {
        return new RDocDocument(
            AbsolutePath("example.rdoc"),
            "title: RDocs\n---\n# {{ title }}");
    }

    /// <summary>
    /// Gets a copied YAML fixture path.
    /// </summary>
    private static string Fixture(string fileName) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Yaml", fileName));

    /// <summary>
    /// Creates an absolute path without requiring the target to exist.
    /// </summary>
    private static string AbsolutePath(string path) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
}
