using RDocs.Core;

namespace RDocs.Tests.Core;

[TestClass]
public sealed class RDocDocumentTests
{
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

        Assert.AreEqual("# {{ title }}", document.Template);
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
    /// Verifies that import references are extracted before rendering.
    /// </summary>
    [TestMethod]
    public void Constructor_ExtractsImports()
    {
        var directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "shared.rdoc"), "---\nImported");
            var document = new RDocDocument(
                Path.Combine(directory, "example.rdoc"),
                "%IMPORT:\n  - shared.rdoc\n---\nBody");

            Assert.HasCount(1, document.Imports);
            Assert.IsFalse(document.Data.ContainsKey("%IMPORT"));
            Assert.AreEqual("shared.rdoc", Path.GetFileName(document.Imports[0].FilePath));
            Assert.AreEqual(1, document.Imports[0].SeparatorLocation.Line);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies constructor eagerly loads direct and transitive child documents.
    /// </summary>
    [TestMethod]
    public void Constructor_EagerlyLoadsDirectAndTransitiveImports()
    {
        var document = new RDocDocument(Fixture("root.rdoc"));

        Assert.HasCount(2, document.Imports);
        Assert.AreEqual("first.rdoc", Path.GetFileName(document.Imports[0].FilePath));
        Assert.AreEqual("second.rdoc", Path.GetFileName(document.Imports[1].FilePath));
        Assert.AreEqual(
            "transitive.rdoc",
            Path.GetFileName(document.Imports[1].Imports[0].FilePath));
        Assert.AreEqual(true, document.Imports[1].Imports[0].Data["transitive"]);
    }

    /// <summary>
    /// Verifies eager children retain their own YAML data without parent merging.
    /// </summary>
    [TestMethod]
    public void Constructor_ImportsPreserveLocalData()
    {
        var document = new RDocDocument(Fixture("root.rdoc"));
        var shared = (Dictionary<string, object?>)document.Data["shared"]!;

        Assert.AreEqual("local", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("fromFirst"));
        Assert.IsFalse(document.Data.ContainsKey("transitive"));
        Assert.AreEqual("first", document.Imports[0].Data["title"]);
        Assert.AreEqual("second", document.Imports[1].Data["title"]);
        Assert.AreEqual("yes", shared["local"]);
        Assert.HasCount(1, shared);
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
        var path = Path.GetFullPath(Fixture("first.rdoc"));

        var document = new RDocDocument(path);

        Assert.AreEqual(path, document.FilePath);
        Assert.AreEqual(path, document.TemplateSections[0].Location.SourceName);
        Assert.AreEqual("first", document.Data["title"]);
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
        Assert.AreEqual("title: Example\r\n", document.Yaml);
        Assert.AreEqual("# {{ title }}\r\n", document.Template);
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
        Assert.AreEqual("{{ title }}", document.Template);
        var expression = (RDocs.Core.Parsing.Templates.ExpressionTemplateSection)document.TemplateSections[0];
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

        Assert.IsEmpty(document.Template);
        Assert.IsEmpty(document.TemplateSections);
    }

    /// <summary>
    /// Verifies repeated import paths each construct an independent eager child.
    /// </summary>
    [TestMethod]
    public void Constructor_RepeatedImport_LoadsEachOccurrence()
    {
        WithTemporaryDirectory(directory =>
        {
            File.WriteAllText(Path.Combine(directory, "shared.rdoc"), "---\nImported");
            var document = new RDocDocument(
                Path.Combine(directory, "root.rdoc"),
                "%IMPORT:\n  - shared.rdoc\n%IMPORT:\n  - shared.rdoc\n---\nBody");

            Assert.HasCount(2, document.Imports);
            Assert.AreNotSame(document.Imports[0], document.Imports[1]);
            Assert.AreEqual(document.Imports[0].FilePath, document.Imports[1].FilePath);
        });
    }

    /// <summary>
    /// Verifies import value validation belongs to document construction and retains source locations.
    /// </summary>
    [TestMethod]
    [DataRow("%IMPORT: shared.rdoc\n", 1, 10)]
    [DataRow("%IMPORT:\n  source: shared.rdoc\n", 2, 3)]
    [DataRow("%IMPORT:\n  - 42\n", 2, 5)]
    [DataRow("%IMPORT:\n  - \"  \"\n", 2, 5)]
    [DataRow("%IMPORT:\n", 1, 10)]
    [DataRow("%IMPORT:\n  - first.rdoc\n%IMPORT:\n", 3, 10)]
    public void Constructor_InvalidImportValue_ThrowsLocatedParseException(string yaml, int line, int column)
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(AbsolutePath("root.rdoc"), yaml + "---\nBody"));

        Assert.AreEqual(line, exception.Location?.Line);
        Assert.AreEqual(column, exception.Location?.Column);
    }

    /// <summary>
    /// Verifies later invalid entries are diagnosed before imports are loaded, with original offsets.
    /// </summary>
    [TestMethod]
    public void Constructor_InvalidLaterImport_PreservesLocationAndValidatesBeforeLoading()
    {
        const string yaml = "\uFEFF%IMPORT:\r\n  - missing.rdoc\r\n  - 42\r\n";
        var path = AbsolutePath("root.rdoc");
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(path, yaml + "---\r\nBody"));

        Assert.AreEqual(path, exception.Location?.SourceName);
        Assert.AreEqual(3, exception.Location?.Line);
        Assert.AreEqual(5, exception.Location?.Column);
        Assert.AreEqual(yaml.IndexOf("42", StringComparison.Ordinal), exception.Location?.Offset);
        StringAssert.Contains(exception.Message, "non-empty string");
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
    /// Verifies absolute import paths are rejected at the import source location.
    /// </summary>
    [TestMethod]
    public void Constructor_AbsoluteImportPath_ThrowsLocatedDocumentParseException()
    {
        var rooted = AbsolutePath("shared.rdoc").Replace("\\", "/");
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(
                AbsolutePath("root.rdoc"),
                $"%IMPORT:\n  - \"{rooted}\"\n---\nBody"));

        Assert.AreEqual(2, exception.Location?.Line);
        Assert.AreEqual(5, exception.Location?.Column);
        StringAssert.Contains(exception.Message, "must be relative");
    }

    /// <summary>
    /// Verifies invalid import paths preserve the parsing cause and directive location.
    /// </summary>
    [TestMethod]
    public void Constructor_InvalidImportPath_ThrowsLocatedDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(
                AbsolutePath("root.rdoc"),
                "%IMPORT:\n  - \"invalid\0path.rdoc\"\n---\nBody"));

        Assert.AreEqual(2, exception.Location?.Line);
        StringAssert.Contains(exception.Message, "Invalid %IMPORT path");
        Assert.IsInstanceOfType<ArgumentException>(exception.InnerException);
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
    /// Verifies missing imports preserve the import location and underlying I/O cause.
    /// </summary>
    [TestMethod]
    public void Constructor_MissingImport_WrapsIoFailureAtDirective()
    {
        WithTemporaryDirectory(directory =>
        {
            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(
                    Path.Combine(directory, "root.rdoc"),
                    "%IMPORT:\n  - missing.rdoc\n---\nBody"));

            Assert.AreEqual(Path.Combine(directory, "root.rdoc"), exception.Location?.SourceName);
            Assert.AreEqual(2, exception.Location?.Line);
            StringAssert.Contains(exception.Message, "Unable to read imported document");
            Assert.IsInstanceOfType<FileNotFoundException>(exception.InnerException);
        });
    }

    /// <summary>
    /// Verifies invalid imported documents retain their own diagnostic source.
    /// </summary>
    [TestMethod]
    public void Constructor_InvalidImport_PreservesChildDiagnostic()
    {
        WithTemporaryDirectory(directory =>
        {
            var childPath = Path.Combine(directory, "invalid.rdoc");
            File.WriteAllText(childPath, "name: Invalid");
            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocDocument(
                    Path.Combine(directory, "root.rdoc"),
                    "%IMPORT:\n  - invalid.rdoc\n---\nBody"));

            Assert.AreEqual(childPath, exception.Location?.SourceName);
            Assert.AreEqual(1, exception.Location?.Line);
            StringAssert.Contains(exception.Message, "separator");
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
    /// Gets a copied import fixture path.
    /// </summary>
    private static string Fixture(string fileName) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Imports", fileName));

    /// <summary>
    /// Creates an absolute path without requiring the target to exist.
    /// </summary>
    private static string AbsolutePath(string path) =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
}
