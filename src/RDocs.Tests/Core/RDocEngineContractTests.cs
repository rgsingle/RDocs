using RDocs.Core;
using System;
using System.Collections.Generic;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies the public loading and deferred rendering contract.
/// </summary>
[TestClass]
public sealed class RDocEngineContractTests
{
    /// <summary>
    /// Supplies the engine used by each contract test.
    /// </summary>
    private readonly RDocEngine _engine = new();

    /// <summary>
    /// Verifies parsing and document source metadata.
    /// </summary>
    [TestMethod]
    public void Parse_ReturnsParsedDocument()
    {
        var document = _engine.Parse("value: 7\n---\n{{ value }}", "logical/example.rdoc");

        Assert.AreEqual("logical/example.rdoc", document.SourceName);
        Assert.AreEqual(7, document.Data["value"]);
        Assert.AreEqual("{{ value }}", document.Template);
    }

    /// <summary>
    /// Verifies that parsed documents render through the template pipeline.
    /// </summary>
    [TestMethod]
    public void Render_ReturnsRenderedTemplate()
    {
        var document = new RDocDocument(new RDocSource("---\nBody", "example.rdoc"));

        Assert.AreEqual("Body", _engine.Render(document));
    }

    /// <summary>
    /// Verifies that path rendering reports missing documents as parse errors.
    /// </summary>
    [TestMethod]
    public void RenderPath_MissingFile_ThrowsDocumentParseException()
    {
        Assert.ThrowsExactly<DocumentParseException>(() => _engine.RenderPath("Fixtures/Imports/not-present.rdoc"));
    }
}
