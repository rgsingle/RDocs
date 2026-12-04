using RDocs.Core;
using System.Collections.ObjectModel;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies renderer configuration ownership and the unavailable rendering entry point.
/// </summary>
[TestClass]
public sealed class RDocRendererTests
{
    /// <summary>
    /// Verifies null documents are rejected with the argument name.
    /// </summary>
    [TestMethod]
    public void Constructor_NullDocument_ThrowsArgumentNullException()
    {
        var exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => new RDocRenderer(null!, new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>())));

        Assert.AreEqual("document", exception.ParamName);
    }

    /// <summary>
    /// Verifies null override dictionaries are rejected with the argument name.
    /// </summary>
    [TestMethod]
    public void Constructor_NullOverrides_ThrowsArgumentNullException()
    {
        var exception = Assert.ThrowsExactly<ArgumentNullException>(
            () => new RDocRenderer(CreateDocument(), null!));

        Assert.AreEqual("overrides", exception.ParamName);
    }

    /// <summary>
    /// Verifies an empty overlay retains the parsed document without modifying its data.
    /// </summary>
    [TestMethod]
    public void Constructor_EmptyOverrides_RetainsDocument()
    {
        var document = CreateDocument();
        var renderer = new RDocRenderer(
            document,
            new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>()));

        Assert.AreSame(document, renderer.Document);
        Assert.IsEmpty(renderer.Overrides);
        Assert.AreEqual("Original", document.Data["title"]);
    }

    /// <summary>
    /// Verifies null overrides, new keys and case-distinct entries remain separate from document data.
    /// </summary>
    [TestMethod]
    public void Constructor_Overrides_PreservesEntriesWithoutMergingDocumentData()
    {
        var document = CreateDocument();
        var entries = new Dictionary<string, object?>
        {
            ["title"] = null,
            ["Title"] = "Distinct",
            ["extra"] = 42,
        };
        var renderer = new RDocRenderer(document, new ReadOnlyDictionary<string, object?>(entries));

        Assert.HasCount(3, renderer.Overrides);
        Assert.IsTrue(renderer.Overrides.ContainsKey("title"));
        Assert.IsNull(renderer.Overrides["title"]);
        Assert.AreEqual("Distinct", renderer.Overrides["Title"]);
        Assert.AreEqual(42, renderer.Overrides["extra"]);
        Assert.AreEqual("Original", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("Title"));
        Assert.IsFalse(document.Data.ContainsKey("extra"));
    }

    /// <summary>
    /// Verifies caller entry mutations cannot change the snapshot, which uses ordinal lookup.
    /// </summary>
    [TestMethod]
    public void Constructor_SnapshotsEntriesWithOrdinalKeys()
    {
        var entries = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["title"] = "Override",
        };
        var overrides = new ReadOnlyDictionary<string, object?>(entries);
        var renderer = new RDocRenderer(CreateDocument(), overrides);

        entries["title"] = "Changed";
        entries["added"] = true;
        entries.Remove("title");

        Assert.AreNotSame(overrides, renderer.Overrides);
        Assert.HasCount(1, renderer.Overrides);
        Assert.AreEqual("Override", renderer.Overrides["title"]);
        Assert.IsFalse(renderer.Overrides.ContainsKey("Title"));
        Assert.IsFalse(renderer.Overrides.ContainsKey("added"));
    }

    /// <summary>
    /// Verifies the snapshot cannot be edited but intentionally shares nested values.
    /// </summary>
    [TestMethod]
    public void Constructor_SnapshotIsReadOnlyAndShallow()
    {
        var nested = new Dictionary<string, object?> { ["value"] = "Before" };
        var renderer = new RDocRenderer(
            CreateDocument(),
            new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["nested"] = nested }));

        Assert.ThrowsExactly<NotSupportedException>(
            () => ((IDictionary<string, object?>)renderer.Overrides).Add("new", 1));
        nested["value"] = "After";

        Assert.AreSame(nested, renderer.Overrides["nested"]);
        Assert.AreEqual("After", ((Dictionary<string, object?>)renderer.Overrides["nested"]!)["value"]);
    }

    /// <summary>
    /// Verifies rendering never reports placeholder success or changes document data.
    /// </summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("Literal text")]
    [DataRow("{{ title }}")]
    public void Render_AlwaysThrowsNotImplementedException(string template)
    {
        var document = CreateDocument(template);
        var renderer = new RDocRenderer(
            document,
            new ReadOnlyDictionary<string, object?>(
                new Dictionary<string, object?> { ["title"] = "Override" }));

        var exception = Assert.ThrowsExactly<NotImplementedException>(() => renderer.Render());

        StringAssert.Contains(exception.Message, "not implemented");
        Assert.AreEqual("Original", document.Data["title"]);
        Assert.AreEqual("Override", renderer.Overrides["title"]);
    }

    /// <summary>
    /// Parses a document from supplied text without reading a file.
    /// </summary>
    private static RDocDocument CreateDocument(string template = "{{ title }}") =>
        new(Path.GetFullPath("renderer.rdoc"), "title: Original\n---\n" + template);
}
