using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocDocumentTests
{
    /// <summary>
    /// Verifies YAML variables cannot be reused in any loop binding position.
    /// </summary>
    [TestMethod]
    [DataRow("collision-for.rdoc")]
    [DataRow("collision-foreach.rdoc")]
    [DataRow("collision-tuple.rdoc")]
    [DataRow("collision-index.rdoc")]
    public void Render_LoopBindingCollidingWithData_ThrowsLocatedError(string fixture)
    {
        var path = DocumentFixture(fixture);
        var document = new RDocDocument(path);
        var renderer = new RDocRenderer(document,
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
        var exception = Assert.ThrowsExactly<TemplateParseException>(() => renderer.RenderMarkdown());
        StringAssert.Contains(exception.Message, "clash");
        Assert.AreEqual(path, exception.Location?.SourceName);
        Assert.AreEqual(document.RawText.LastIndexOf("clash", StringComparison.Ordinal), exception.Location?.Offset);
        Assert.AreEqual(3, exception.Location?.Line);
    }

    /// <summary>
    /// Verifies INCLUDE targets may reuse visible data names.
    /// </summary>
    [TestMethod]
    [DataRow("include-alias.rdoc")]
    [DataRow("include-direct.rdoc")]
    public void Constructor_IncludeBindingMatchingData_IsAccepted(string fixture)
    {
        var document = new RDocDocument(DocumentFixture(fixture));
        Assert.IsTrue(document.Template.Sections.Count > 0);
    }

    /// <summary>
    /// Verifies reserved INCLUDE aliases report the alias location in a document.
    /// </summary>
    [TestMethod]
    public void Constructor_IncludeReservedAlias_ThrowsLocatedError()
    {
        var path = DocumentFixture("include-reserved.rdoc");
        var raw = File.ReadAllText(path);
        var error = Assert.ThrowsExactly<TemplateParseException>(() => new RDocDocument(path));
        Assert.AreEqual(path, error.Location?.SourceName);
        Assert.AreEqual(raw.IndexOf("Math", StringComparison.Ordinal), error.Location?.Offset);
        Assert.AreEqual(3, error.Location?.Line);
        StringAssert.Contains(error.Message, "Math");
    }

    /// <summary>
    /// Performs the constructor exposes file path operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesFilePath()
    {
        var document = CreateDocument();

        Assert.AreEqual(DocumentFixture("example.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Performs the constructor exposes data operation.
    /// </summary>
    [TestMethod]
    public void Constructor_ExposesData()
    {
        var document = CreateDocument();

        Assert.AreEqual("RDocs", document.Header.Data["title"]);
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
        var document = new RDocDocument(DocumentFixture("body.rdoc"));

        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual(DocumentFixture("body.rdoc"), document.FilePath);
    }

    /// <summary>
    /// Verifies that construction rejects relative file paths.
    /// </summary>
    [TestMethod]
    public void Constructor_RelativeFilePath_ThrowsLocatedParseException()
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
        Assert.AreEqual("It's RDocs", document.Header.Data["name"]);
    }

    /// <summary>
    /// Verifies that the document retains its constructor inputs and framed raw sections.
    /// </summary>
    [TestMethod]
    public void Constructor_StoresPathRawTextAndSplitSections()
    {
        var path = DocumentFixture("crlf.rdoc");
        const string raw = "title: Example\r\n---\r\n# {{ title }}\r\n";

        var document = new RDocDocument(path);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(raw, document.RawText);
        Assert.AreEqual("title: Example\r\n", document.Header.RawYAML);
        Assert.AreEqual("# {{ title }}\r\n", document.Template.Text);
    }

    /// <summary>
    /// Verifies a leading character is retained in YAML keys and CRLF source locations.
    /// </summary>
    [TestMethod]
    public void Constructor_LeadingCharacterAndCrLf_PreservesTemplateAndLocations()
    {
        var document = new RDocDocument(DocumentFixture("leading-crlf.rdoc"));

        Assert.AreEqual("Example", document.Header.Data["\uFEFFtitle"]);
        Assert.IsFalse(document.Header.Data.ContainsKey("title"));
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
    [DataRow("empty-no-newline.rdoc")]
    [DataRow("part")]
    [DataRow("empty-crlf.rdoc")]
    public void Constructor_EmptyBody_ProducesNoSections(string fixture)
    {
        var document = new RDocDocument(DocumentFixture(fixture));

        Assert.IsEmpty(document.Template.Text);
        Assert.IsEmpty(document.Template.Sections);
    }

    [TestMethod]
    public void Constructor_Imports_MergeInOrderAndIgnoreImportedTemplates()
    {
        var document = new RDocDocument(DocumentFixture("imports", "merged", "root.rdoc"));
        Assert.IsFalse(document.Header.Data.ContainsKey("baseData"));
        Assert.AreEqual("yes", document.Header.EffectiveData["baseData"]);
        Assert.AreEqual("yes", document.Header.EffectiveData["first"]);
        Assert.AreEqual("yes", document.Header.EffectiveData["onlySecond"]);
        Assert.AreEqual("parent", document.Header.EffectiveData["shared"]);
        var map = (Dictionary<string, object?>)document.Header.EffectiveData["map"]!;
        Assert.AreEqual("second", map["b"]);
        Assert.IsFalse(map.ContainsKey("a"));
        Assert.IsFalse(document.Header.EffectiveData.ContainsKey("%IMPORT"));
        var renderer = new RDocRenderer(document, new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(
            new Dictionary<string, object?> { ["shared"] = "override" }));
        Assert.AreEqual("override", renderer.RenderMarkdown());
    }

    [TestMethod]
    public void Constructor_Imports_LaterImportsOverrideEarlierAndCanBeRepeated()
    {
        var document = new RDocDocument(DocumentFixture("imports", "order", "once.rdoc"));
        var repeated = new RDocDocument(DocumentFixture("imports", "order", "repeated.rdoc"));
        Assert.AreEqual("two", document.Header.EffectiveData["entry"]);
        Assert.AreEqual("one", repeated.Header.EffectiveData["entry"]);
    }

    [TestMethod]
    public void Constructor_Imports_LocalNullAndCaseDistinctKeysReplaceOnlyMatchingValues()
    {
        var document = new RDocDocument(DocumentFixture("imports", "null", "root.rdoc"));
        Assert.IsTrue(document.Header.Data.ContainsKey("name"));
        Assert.IsNull(document.Header.Data["name"]);
        Assert.IsFalse(document.Header.Data.ContainsKey("Name"));
        Assert.AreEqual("distinct", document.Header.EffectiveData["Name"]);
    }

    [TestMethod]
    public void Constructor_Imports_SharedDependencyIsLoaded()
    {
        var document = new RDocDocument(DocumentFixture("imports", "diamond", "root.rdoc"));
        Assert.AreEqual("yes", document.Header.EffectiveData["shared"]);
        Assert.AreEqual("yes", document.Header.EffectiveData["left"]);
        Assert.AreEqual("yes", document.Header.EffectiveData["right"]);
    }

    [TestMethod]
    [DataRow("invalid-scalar.rdoc")]
    [DataRow("invalid-mapping.rdoc")]
    [DataRow("invalid-number.rdoc")]
    [DataRow("invalid-blank.rdoc")]
    [DataRow("invalid-empty.rdoc")]
    public void Constructor_InvalidImport_ThrowsLocatedError(string fixture)
    {
        var path = DocumentFixture("imports", fixture);
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(path));

        Assert.AreEqual(path, exception.Location?.SourceName);
        StringAssert.Contains(exception.Message, "%IMPORT");
    }

    [TestMethod]
    [DataRow("late-data.rdoc", 2)]
    [DataRow("late-second.rdoc", 4)]
    public void Constructor_ImportAfterData_ThrowsBeforeLoading(string fixture, int line)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(DocumentFixture("imports", fixture)));

        Assert.AreEqual(line, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "precede");
    }

    [TestMethod]
    public void Constructor_MissingImport_ReportsImportLocationAndCause()
    {
        var path = DocumentFixture("imports", "missing-root.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(path));
        Assert.AreEqual(path, exception.Location?.SourceName);
        Assert.AreEqual(2, exception.Location?.Line);
        Assert.IsInstanceOfType<FileNotFoundException>(exception.InnerException);
    }

    [TestMethod]
    public void Constructor_ImportedDocumentWithLateImport_ReportsChildLocation()
    {
        var child = DocumentFixture("imports", "late-child", "child.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(DocumentFixture("imports", "late-child", "root.rdoc")));
        Assert.AreEqual(child, exception.Location?.SourceName);
        Assert.AreEqual(2, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "precede");
    }

    [TestMethod]
    public void Constructor_AbsoluteImport_ThrowsLocatedError()
    {
        var path = DocumentFixture("imports", "absolute.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(path));
        Assert.AreEqual(2, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "relative");
    }

    [TestMethod]
    public void Constructor_InvalidImportedYaml_ReportsChildLocation()
    {
        var child = DocumentFixture("imports", "bad-child", "child.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(DocumentFixture("imports", "bad-child", "root.rdoc")));
        Assert.AreEqual(child, exception.Location?.SourceName);
        Assert.AreEqual(2, exception.Location?.Line);
    }

    /// <summary>
    /// Verifies unsupported root directives are rejected at their source location.
    /// </summary>
    [TestMethod]
    [DataRow("other.rdoc", 1)]
    [DataRow("other-duplicate.rdoc", 1)]
    public void Constructor_UnknownDirective_ThrowsLocatedError(string fixture, int line)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(DocumentFixture(fixture)));

        Assert.AreEqual(line, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "Unknown YAML directive '%OTHER'");
    }

    [TestMethod]
    public void Constructor_LateDirective_ThrowsForUnknownDirective()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(DocumentFixture("imports", "late-directive.rdoc")));

        Assert.AreEqual(1, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "Unknown YAML directive '%OTHER'");
        Assert.DoesNotContain("precede", exception.Message);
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
    /// Verifies circular imports are rejected.
    /// </summary>
    [TestMethod]
    [DataRow("self.rdoc", "self.rdoc")]
    [DataRow("indirect-root.rdoc", "indirect-root.rdoc")]
    [DataRow("normalized.rdoc", "normalized.rdoc")]
    public void Constructor_ImportCycle_Throws(string root, string target)
    {
        WithImportFixtures(directory =>
        {
            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(Path.Combine(directory, root)));

            StringAssert.Contains(exception.Message, "Circular %IMPORT");
            StringAssert.Contains(exception.Message, Path.Combine(directory, target));
        });
    }

    /// <summary>
    /// Verifies import path comparison follows the platform's case conventions.
    /// </summary>
    [TestMethod]
    public void Constructor_ImportPaths_UsePlatformCaseComparison()
    {
        var root = DocumentFixture("imports", "case", "root.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => new RDocDocument(root));
        if (OperatingSystem.IsWindows())
        {
            StringAssert.Contains(exception.Message, "Circular %IMPORT");
        }
        else
            Assert.IsInstanceOfType<FileNotFoundException>(exception.InnerException);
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

            Assert.AreEqual("left", document.Header.EffectiveData["entry"]);
            Assert.AreEqual("distinct", document.Header.EffectiveData["Name"]);
            Assert.AreEqual("yes", document.Header.EffectiveData["local"]);
            Assert.AreEqual("left", new RDocRenderer(document, new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>())).RenderMarkdown().Trim());
        });
    }

    /// <summary>
    /// Verifies an included document rejects circular imports.
    /// </summary>
    [TestMethod]
    public void Render_IncludeWithImportCycle_Throws()
    {
        WithImportFixtures(directory =>
        {
            var renderer = new RDocRenderer(new RDocDocument(Path.Combine(directory, "include-root.rdoc")), new System.Collections.ObjectModel.ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));
            var exception = Assert.ThrowsExactly<DocumentParseException>(() => renderer.RenderMarkdown());

            StringAssert.Contains(exception.Message, "Circular %IMPORT");
        });
    }

    /// <summary>
    /// Verifies long cyclic chains are rejected without recursive validation calls.
    /// </summary>
    [TestMethod]
    public void Constructor_DeepImportCycle_Throws()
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
        return new RDocDocument(DocumentFixture("example.rdoc"));
    }

    /// <summary>Gets a checked-in document fixture path.</summary>
    private static string DocumentFixture(params string[] parts) =>
        Path.Combine([AppContext.BaseDirectory, "Fixtures", "DocumentCases", .. parts]);

    /// <summary>
    /// Gets a copied YAML fixture path.
    /// </summary>
    private static string Fixture(string fileName) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Yaml", fileName));

}
