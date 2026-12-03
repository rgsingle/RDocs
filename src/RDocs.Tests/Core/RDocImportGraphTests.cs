using RDocs.Core;
using System;
using System.Collections.Generic;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies transitive import traversal and data precedence.
/// </summary>
[TestClass]
public sealed class RDocImportGraphTests
{
    /// <summary>
    /// Supplies the engine used by each import test.
    /// </summary>
    private readonly RDocEngine _engine = new();

    /// <summary>
    /// Verifies ordered, repeated, and transitive imports with local whole-mapping replacement.
    /// </summary>
    [TestMethod]
    public void Load_Imports_AppliesOrderedOverridesAndLocalData()
    {
        var document = _engine.Load(Fixture("root.rdoc"));
        var shared = (Dictionary<string, object?>)document.Data["shared"]!;

        Assert.AreEqual("local", document.Data["title"]);
        Assert.AreEqual(1, document.Data["fromFirst"]);
        Assert.AreEqual(true, document.Data["transitive"]);
        Assert.HasCount(1, shared);
        Assert.AreEqual("yes", shared["local"]);
    }

    /// <summary>
    /// Verifies that later imports override earlier imports at root keys.
    /// </summary>
    [TestMethod]
    public void Load_Imports_LaterImportReplacesEarlierMapping()
    {
        var document = _engine.Parse("%IMPORT:\n  - first.rdoc\n  - second.rdoc\n---\nRoot", Fixture("root.rdoc"));
        var shared = (Dictionary<string, object?>)document.Data["shared"]!;

        Assert.AreEqual("second", document.Data["title"]);
        Assert.HasCount(1, shared);
        Assert.AreEqual("second", shared["source"]);
    }

    /// <summary>
    /// Verifies that a shared diamond dependency is loaded only once.
    /// </summary>
    [TestMethod]
    public void Load_Diamond_LoadsSharedDocumentOnce()
    {
        var document = _engine.Load(Fixture("diamond.rdoc"));

        Assert.AreEqual("left", document.Data["loadedOnce"]);
        Assert.AreEqual("right", document.Data["branch"]);
    }

    /// <summary>
    /// Verifies that import cycles are rejected at the back edge.
    /// </summary>
    [TestMethod]
    public void Load_Cycle_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => _engine.Load(Fixture("cycle-a.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "Import cycle detected");
    }

    /// <summary>
    /// Verifies that missing imported documents become source-located parse errors.
    /// </summary>
    [TestMethod]
    public void Load_MissingImport_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => _engine.Load(Fixture("missing-root.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "Unable to read imported document");
    }

    /// <summary>
    /// Verifies that invalid imported documents are fully parsed and rejected.
    /// </summary>
    [TestMethod]
    public void Load_InvalidImport_ThrowsChildDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(() => _engine.Load(Fixture("invalid-root.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Location.Value.SourceName, "invalid-child.rdoc");
        StringAssert.Contains(exception.Message, "Duplicate YAML mapping key");
    }

    /// <summary>
    /// Gets a copied import fixture path.
    /// </summary>
    private static string Fixture(string fileName) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "Imports", fileName);
}
