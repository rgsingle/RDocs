using RDocs.Core;
using RDocs.Core.Parsing.Yaml;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies the supported YAML data subset through the RDocs engine.
/// </summary>
[TestClass]
public sealed class RDocYamlDeserializerTests
{
    /// <summary>
    /// Supplies the engine used by each YAML test.
    /// </summary>
    private readonly RDocEngine _engine = new();

    /// <summary>
    /// Verifies mappings, sequences, comments, strings, and block scalars.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_DeserializesStructuredValues()
    {
        var document = _engine.Load(Fixture("complete.rdoc"));
        var person = (Dictionary<string, object?>)document.Data["person"]!;
        var tags = (List<object?>)person["tags"]!;

        Assert.AreEqual("It's RDocs", document.Data["name"]);
        Assert.AreEqual("C:\\Windows\\System32", document.Data["path"]);
        Assert.AreEqual(42, person["age"]);
        CollectionAssert.AreEqual(new object?[] { "parser", "yaml" }, tags.ToArray());
        Assert.AreEqual("Roses are red\nViolets are blue\n", document.Data["poem"]);
        Assert.AreEqual("A long paragraph split across lines\n", document.Data["description"]);
    }

    /// <summary>
    /// Verifies boolean, null, integer, floating-point, and radix scalar conversion.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_ConvertsScalars()
    {
        var document = _engine.Load(Fixture("complete.rdoc"));

        Assert.AreEqual(true, document.Data["enabled"]);
        Assert.AreEqual(false, document.Data["disabled"]);
        Assert.IsNull(document.Data["nil"]);
        Assert.IsNull(document.Data["tilde"]);
        Assert.IsNull(document.Data["missing"]);
        Assert.AreEqual(19.99d, document.Data["decimal"]);
        Assert.AreEqual(6.022e23d, document.Data["scientific"]);
        Assert.AreEqual(26, document.Data["hex"]);
        Assert.AreEqual(10, document.Data["octal"]);
        Assert.AreEqual(10, document.Data["binary"]);
    }

    /// <summary>
    /// Verifies timestamp conversion with and without an explicit offset.
    /// </summary>
    [TestMethod]
    public void Load_CompleteYaml_ConvertsTimestamps()
    {
        var document = _engine.Load(Fixture("complete.rdoc"));

        var created = (DateTime)document.Data["created"]!;
        var when = (DateTimeOffset)document.Data["when"]!;
        Assert.AreEqual(new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Unspecified), created);
        Assert.AreEqual(TimeSpan.FromHours(5.5), when.Offset);
        Assert.AreEqual(new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.FromHours(5.5)), when);
    }

    /// <summary>
    /// Verifies that duplicate mapping keys are source-located errors.
    /// </summary>
    [TestMethod]
    public void Load_DuplicateKey_ThrowsDocumentParseException()
    {
        var path = Fixture("duplicate.rdoc");

        var exception = Assert.ThrowsExactly<DocumentParseException>(() => _engine.Load(path));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(2, exception.Location.Value.Line);
        StringAssert.Contains(exception.Message, "Duplicate YAML mapping key");
    }

    /// <summary>
    /// Verifies that malformed indentation is rejected as YAML.
    /// </summary>
    [TestMethod]
    public void Load_MalformedYaml_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => _engine.Load(Fixture("malformed.rdoc")));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(3, exception.Location.Value.Line);
    }

    /// <summary>
    /// Verifies YAML metadata and include directives are returned separately.
    /// </summary>
    [TestMethod]
    public void Deserialize_Imports_AreSeparatedFromData()
    {
        var result = new SimpleYamlDeserializer(
            "\uFEFFname: RDocs\n%IMPORT:\n  - shared.rdoc\nitems:\n  - parser\n",
            "metadata.rdoc").Deserialize();

        Assert.HasCount(2, result.Data);
        Assert.IsFalse(result.Data.ContainsKey("%IMPORT"));
        Assert.HasCount(1, result.Imports);
        Assert.AreEqual("shared.rdoc", result.Imports[0].FilePath);
        Assert.AreEqual(3, result.Imports[0].Location.Line);
        Assert.AreEqual("parser", ((List<object?>)result.Data["items"]!)[0]);
    }

    /// <summary>
    /// Verifies YAML results own a read-only top-level data snapshot.
    /// </summary>
    [TestMethod]
    public void Deserialize_Data_IsReadOnlyTopLevelSnapshot()
    {
        var input = new Dictionary<string, object?>
        {
            ["name"] = "RDocs",
        };
        var result = new YamlDeserializationResult(input, []);

        input["name"] = "Changed";

        Assert.AreEqual("RDocs", result.Data["name"]);
        Assert.IsInstanceOfType<ReadOnlyDictionary<string, object?>>(result.Data);
    }

    /// <summary>
    /// Verifies BOM adjustment keeps YAML diagnostics at original source columns.
    /// </summary>
    [TestMethod]
    public void Deserialize_BomDuplicateKey_PreservesSourceLocation()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => new SimpleYamlDeserializer("\uFEFFname: first\nname: second\n", "bom.rdoc").Deserialize());

        Assert.AreEqual(2, exception.Location?.Line);
        Assert.AreEqual(1, exception.Location?.Column);
    }

    /// <summary>
    /// Gets a copied YAML fixture path.
    /// </summary>
    private static string Fixture(string fileName) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Yaml", fileName);
}
