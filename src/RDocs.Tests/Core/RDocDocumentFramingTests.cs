using RDocs.Core;
using System;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies RDocs YAML/template source framing behavior.
/// </summary>
[TestClass]
public sealed class RDocDocumentFramingTests
{
    /// <summary>
    /// Verifies that a template-only document begins with the separator.
    /// </summary>
    [TestMethod]
    public void Load_WithoutYaml_UsesSeparatorAsFirstLine()
    {
        var document = new RDocDocument(Fixture("Framing", "without-yaml.rdoc"));

        Assert.IsEmpty(document.Header.Data);
        Assert.AreEqual("# No YAML\nbody\n", document.Template.Text);
    }

    /// <summary>
    /// Verifies that separators after the first are retained in the template.
    /// </summary>
    [TestMethod]
    public void Load_LaterSeparator_RemainsLiteralTemplateContent()
    {
        var document = new RDocDocument(Fixture("Framing", "later-separator.rdoc"));

        Assert.AreEqual("Example", document.Header.Data["title"]);
        Assert.AreEqual("Before\n---\nAfter\n", document.Template.Text);
    }

    /// <summary>
    /// Verifies that omitted YAML cannot leave blank lines before the separator.
    /// </summary>
    [TestMethod]
    public void Parse_BlanksBeforeOnlySeparator_ThrowsLocatedException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() =>
            new RDocDocument(Fixture("DocumentCases", "blank-before-separator.rdoc")));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(2, exception.Location.Value.Line);
    }

    /// <summary>
    /// Verifies that a missing section separator is rejected.
    /// </summary>
    [TestMethod]
    public void Parse_MissingSeparator_ThrowsDocumentParseException()
    {
        Assert.ThrowsExactly<DocumentParseException>(() =>
            new RDocDocument(Fixture("DocumentCases", "missing-separator.rdoc")));
    }

    /// <summary>
    /// Gets a copied test fixture path.
    /// </summary>
    private static string Fixture(
        params string[] parts
    ) => Path.Combine([AppContext.BaseDirectory, "Fixtures", .. parts]);
}
