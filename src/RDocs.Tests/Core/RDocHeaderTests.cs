using RDocs.Core;

namespace RDocs.Tests.Core;

/// <summary>Verifies the parsed document header and its read-only collections.</summary>
[TestClass]
public sealed class RDocHeaderTests
{
    /// <summary>Checks an omitted YAML header exposes empty values and imports.</summary>
    [TestMethod]
    public void Header_EmptyYaml_ExposesEmptyCollections()
    {
        var document = new RDocDocument(Fixture("empty.rdoc"));

        Assert.AreEqual(string.Empty, document.Header.RawYAML);
        Assert.IsEmpty(document.Header.Data);
        Assert.IsEmpty(document.Header.EffectiveData);
        Assert.IsEmpty(document.Header.Imports);
    }

    /// <summary>Checks raw YAML retains comments and line endings.</summary>
    [TestMethod]
    public void Header_RawYaml_PreservesSourceText()
    {
        const string yaml = "# comment\r\ntitle: Example\r\n";
        var document = new RDocDocument(Fixture("raw.rdoc"));

        Assert.AreEqual(yaml, document.Header.RawYAML);
        Assert.AreEqual("Example", document.Header.Data["title"]);
        Assert.AreEqual("Example", document.Header.EffectiveData["title"]);
        Assert.IsEmpty(document.Header.Imports);
    }

    /// <summary>Checks UTF-8 input retains leading characters in documents and imports.</summary>
    [TestMethod]
    public void Header_Utf8Files_DoNotStripLeadingCharacters()
    {
        var fileDocument = new RDocDocument(Fixture("leading-key.rdoc"));
        Assert.AreEqual("\uFEFFtitle: root\n", fileDocument.Header.RawYAML);
        Assert.AreEqual("root", fileDocument.Header.Data["\uFEFFtitle"]);

        var importer = new RDocDocument(Fixture("import-leading.rdoc"));
        Assert.AreEqual("imported", importer.Header.EffectiveData["\uFEFFentry"]);
        Assert.IsFalse(importer.Header.EffectiveData.ContainsKey("entry"));
    }

    /// <summary>Checks a leading character does not become part of a recognized separator.</summary>
    [TestMethod]
    public void Header_LeadingCharacterBeforeSeparator_IsNotStripped()
    {
        var error = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(Fixture("leading-separator.rdoc")));

        StringAssert.Contains(error.Message, "missing a '---' separator");
    }

    /// <summary>Checks framing preserves leading characters in the template text.</summary>
    [TestMethod]
    public void Header_LeadingCharacterInTemplate_IsPreserved()
    {
        var document = new RDocDocument(Fixture("leading-template.rdoc"));

        Assert.AreEqual(string.Empty, document.Header.RawYAML);
        Assert.AreEqual("\uFEFFtext", document.Template.Text);
    }

    /// <summary>Checks direct imports preserve operands and order while values follow merge precedence.</summary>
    [TestMethod]
    public void Header_Imports_ListsOnlyDirectOperandsAndMergesData()
    {
        const string yaml = "%IMPORT:\n  - ./one.rdoc\n  - two.rdoc\n%IMPORT:\n  - ./one.rdoc\nshared: local\n";
        var document = new RDocDocument(Fixture("root.rdoc"));

        Assert.AreEqual(yaml, document.Header.RawYAML);
        Assert.AreEqual(2, document.Header.ImportDirectives.Count);
        Assert.AreEqual("%IMPORT", document.Header.ImportDirectives[0].Name);
        Assert.AreEqual(1, document.Header.ImportDirectives[0].Location.Line);
        Assert.AreEqual(4, document.Header.ImportDirectives[1].Location.Line);
        Assert.AreEqual(document.FilePath, document.Header.ImportDirectives[0].ItemLocations[0].SourceName);
        Assert.AreEqual(2, document.Header.ImportDirectives[0].ItemLocations[0].Line);
        Assert.AreEqual(3, document.Header.ImportDirectives[0].ItemLocations[1].Line);
        Assert.AreEqual(5, document.Header.ImportDirectives[1].ItemLocations[0].Line);
        CollectionAssert.AreEqual(
            new object?[] { "./one.rdoc", "two.rdoc" },
            ((List<object?>)document.Header.ImportDirectives[0].Value!).ToArray());
        CollectionAssert.AreEqual(new[] { "./one.rdoc", "two.rdoc", "./one.rdoc" }, document.Header.Imports.ToArray());
        string directory = Path.GetDirectoryName(document.FilePath)!;
        CollectionAssert.AreEqual(
            new[]
            {
                Path.GetFullPath(Path.Combine(directory, "./one.rdoc")),
                Path.GetFullPath(Path.Combine(directory, "two.rdoc")),
                Path.GetFullPath(Path.Combine(directory, "./one.rdoc")),
            },
            document.Header.ResolvedImports.ToArray());
        Assert.IsFalse(document.Header.Data.ContainsKey("baseData"));
        Assert.AreEqual("yes", document.Header.EffectiveData["baseData"]);
        Assert.AreEqual("yes", document.Header.EffectiveData["other"]);
        Assert.AreEqual("local", document.Header.Data["shared"]);
        Assert.AreEqual("local", document.Header.EffectiveData["shared"]);
        Assert.IsFalse(document.Header.EffectiveData.ContainsKey("%IMPORT"));

        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IDictionary<string, object?>)document.Header.Data).Add("new", 1));
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IDictionary<string, object?>)document.Header.EffectiveData).Add("new", 1));
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<string>)document.Header.Imports)[0] = "changed.rdoc");
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<string>)document.Header.ResolvedImports)[0] = "changed.rdoc");
        Assert.ThrowsExactly<NotSupportedException>(() =>
            ((IList<RDocs.Core.Parsing.Yaml.YamlDirective>)document.Header.ImportDirectives).Add(
                document.Header.ImportDirectives[0]));
        Assert.AreEqual("./one.rdoc", document.Header.Imports[0]);
    }

    /// <summary>Checks effective-data loading returns and stores the recursively merged mapping.</summary>
    [TestMethod]
    public void Header_LoadEffectiveData_ReturnsAndCachesTheMergedData()
    {
        string path = Fixture("root.rdoc");
        string rawText = File.ReadAllText(path);
        var framed = RDocDocument.Split(rawText, path);
        var header = new RDocHeader(framed.RawYAML, path);

        Assert.ThrowsExactly<InvalidOperationException>(() => header.LoadEffectiveData());

        header.ResolveAndValidateImports();
        var effectiveData = header.LoadEffectiveData();

        Assert.AreSame(header.EffectiveData, effectiveData);
        Assert.AreSame(effectiveData, header.LoadEffectiveData());
        Assert.AreEqual("yes", effectiveData["baseData"]);
        Assert.AreEqual("local", effectiveData["shared"]);
        Assert.IsFalse(header.Data.ContainsKey("baseData"));
        Assert.AreEqual("local", header.Data["shared"]);
    }

    /// <summary>Checks each header retains its direct imports and resulting precedence.</summary>
    [TestMethod]
    public void Header_RepeatedImports_PreservesOrderAndEffectiveValues()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DocumentCases", "imports", "order");
        var once = new RDocDocument(Path.Combine(directory, "once.rdoc")).Header;
        var repeated = new RDocDocument(Path.Combine(directory, "repeated.rdoc")).Header;

        CollectionAssert.AreEqual(new[] { "one.rdoc", "two.rdoc" }, once.Imports.ToArray());
        CollectionAssert.AreEqual(new[] { "one.rdoc", "two.rdoc", "one.rdoc" }, repeated.Imports.ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                Path.GetFullPath(Path.Combine(directory, "one.rdoc")),
                Path.GetFullPath(Path.Combine(directory, "two.rdoc")),
                Path.GetFullPath(Path.Combine(directory, "one.rdoc")),
            },
            repeated.ResolvedImports.ToArray());
        Assert.IsEmpty(once.Data);
        Assert.IsEmpty(repeated.Data);
        Assert.AreEqual("two", once.EffectiveData["entry"]);
        Assert.AreEqual("one", repeated.EffectiveData["entry"]);
    }

    /// <summary>Checks RDocHeader exposes only the intended public properties.</summary>
    [TestMethod]
    public void Header_PublicProperties_ExposeTheHeaderContract()
    {
        var propertyNames = typeof(RDocHeader).GetProperties().Select(property => property.Name).ToArray();

        CollectionAssert.AreEquivalent(
            new[] { "RawYAML", "Imports", "Data", "ResolvedImports", "EffectiveData" },
            propertyNames);
    }

    /// <summary>Checks invalid import declarations still identify the source location.</summary>
    [TestMethod]
    public void Header_InvalidImport_ReportsSourceLocation()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DocumentCases", "imports", "missing-root.rdoc");
        var error = Assert.ThrowsExactly<DocumentParseException>(
            () => new RDocDocument(path));

        Assert.AreEqual(path, error.Location?.SourceName);
        Assert.AreEqual(2, error.Location?.Line);
        Assert.IsInstanceOfType<FileNotFoundException>(error.InnerException);
    }

    /// <summary>Gets the path to a checked-in header fixture.</summary>
    private static string Fixture(string filename) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "HeaderCases", filename);
}
