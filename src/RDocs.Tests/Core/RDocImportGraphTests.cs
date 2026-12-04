using RDocs.Core;
using System;
using System.Collections.Generic;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies eager RDocDocument import graph construction.
/// </summary>
[TestClass]
public sealed class RDocImportGraphTests
{
    /// <summary>
    /// Supplies the engine used by each import test.
    /// </summary>
    private readonly RDocEngine _engine = new();

    /// <summary>
    /// Verifies direct imports are stored as fully parsed child documents.
    /// </summary>
    [TestMethod]
    public void Load_Imports_StoresEagerDirectDocuments()
    {
        var document = _engine.Load(Fixture("root.rdoc"));

        Assert.HasCount(2, document.Imports);
        Assert.IsInstanceOfType<RDocDocument>(document.Imports[0]);
        Assert.AreEqual("first.rdoc", Path.GetFileName(document.Imports[0].FilePath));
        Assert.AreEqual($"First template{Environment.NewLine}", document.Imports[0].Template);
        Assert.AreEqual(1, document.Imports[1].Imports.Count);
    }

    /// <summary>
    /// Verifies transitive imports are stored on their direct parent.
    /// </summary>
    [TestMethod]
    public void Load_Imports_StoresTransitiveDocuments()
    {
        var document = _engine.Load(Fixture("root.rdoc"));
        var second = document.Imports[1];

        Assert.HasCount(1, second.Imports);
        Assert.AreEqual("transitive.rdoc", Path.GetFileName(second.Imports[0].FilePath));
        Assert.AreEqual(true, second.Imports[0].Data["transitive"]);
    }

    /// <summary>
    /// Verifies construction does not merge imported data into the parent.
    /// </summary>
    [TestMethod]
    public void Load_Imports_PreservesEachDocumentsLocalData()
    {
        var document = _engine.Load(Fixture("root.rdoc"));
        var first = document.Imports[0];
        var second = document.Imports[1];
        var shared = (Dictionary<string, object?>)document.Data["shared"]!;

        Assert.AreEqual("local", document.Data["title"]);
        Assert.IsFalse(document.Data.ContainsKey("fromFirst"));
        Assert.IsFalse(document.Data.ContainsKey("transitive"));
        Assert.AreEqual("first", first.Data["title"]);
        Assert.AreEqual("second", second.Data["title"]);
        Assert.HasCount(1, shared);
        Assert.AreEqual("yes", shared["local"]);
    }

    /// <summary>
    /// Verifies shared imports are parsed as separate child documents.
    /// </summary>
    [TestMethod]
    public void Load_Diamond_CreatesSeparateDocumentInstances()
    {
        var document = _engine.Load(Fixture("diamond.rdoc"));
        var leftShared = document.Imports[0].Imports[0];
        var rightShared = document.Imports[1].Imports[0];

        Assert.AreNotSame(leftShared, rightShared);
        Assert.AreEqual("shared", leftShared.Data["loadedOnce"]);
    }

    /// <summary>
    /// Verifies separate graph constructions do not share child instances.
    /// </summary>
    [TestMethod]
    public void Load_SeparateGraphs_DoNotShareDocumentInstances()
    {
        var first = _engine.Load(Fixture("diamond.rdoc"));
        var second = _engine.Load(Fixture("diamond.rdoc"));

        Assert.AreNotSame(first, second);
        Assert.AreNotSame(first.Imports[0].Imports[0], second.Imports[0].Imports[0]);
    }

    /// <summary>
    /// Verifies construction rejects a cycle at its back edge.
    /// </summary>
    [TestMethod]
    public void Load_Cycle_ThrowsSourceLocatedDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => _engine.Load(Fixture("cycle-a.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Location.Value.SourceName, "cycle-b.rdoc");
        StringAssert.Contains(exception.Message, "Import cycle detected");
    }

    /// <summary>
    /// Verifies supplied root content still resolves imports relative to its source name.
    /// </summary>
    [TestMethod]
    public void Parse_Imports_ResolveRelativeToSourceName()
    {
        var document = _engine.Parse(
            "%IMPORT:\n  - first.rdoc\n  - second.rdoc\n---\nRoot",
            Fixture("root.rdoc"));

        Assert.HasCount(2, document.Imports);
        Assert.AreEqual("first", document.Imports[0].Data["title"]);
        Assert.AreEqual("second", document.Imports[1].Data["title"]);
    }

    /// <summary>
    /// Verifies missing imported documents become source-located parse errors.
    /// </summary>
    [TestMethod]
    public void Load_MissingImport_ThrowsDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => _engine.Load(Fixture("missing-root.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Message, "Unable to read imported document");
    }

    /// <summary>
    /// Verifies invalid imported documents retain the child source diagnostic.
    /// </summary>
    [TestMethod]
    public void Load_InvalidImport_ThrowsChildDocumentParseException()
    {
        var exception = Assert.ThrowsExactly<DocumentParseException>(
            () => _engine.Load(Fixture("invalid-root.rdoc")));

        Assert.IsNotNull(exception.Location);
        StringAssert.Contains(exception.Location.Value.SourceName, "invalid-child.rdoc");
        StringAssert.Contains(exception.Message, "Duplicate YAML mapping key");
    }

    /// <summary>
    /// Gets a copied import fixture path.
    /// </summary>
    private static string Fixture(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Imports", fileName);
}
