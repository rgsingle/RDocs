using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises document parsing and UTF-8 input.</summary>
[TestClass]
public sealed class DocumentReaderTests
{
    /// <summary>Preserves the body and metadata value shapes.</summary>
    [TestMethod]
    public void ParsePreservesBodyAndDistinguishesMetadataValues()
    {
        Document document = new DocumentReader().Read(FixturePaths.Get("headers", "valid.rdoc"));
        Assert.AreEqual(FixturePaths.Get("headers", "valid.rdoc"), document.SourcePath);
        Assert.AreEqual("body\r\n---\n", document.Body);
        Assert.IsFalse(document.Metadata["title"].IsSequence);
        Assert.AreEqual("Example", document.Metadata["title"].Values[0]);
        Assert.IsTrue(document.Metadata["tags"].IsSequence);
        CollectionAssert.AreEqual(new[] { "first", "second" }, document.Metadata["tags"].Values.ToArray());
        CollectionAssert.AreEqual(new[] { "../kit/a.html" }, document.Includes.ToArray());
        Assert.AreEqual(new SourceLocation(2, 5), document.IncludeLocations![0]);
    }

    /// <summary>Rejects malformed or unsupported header forms.</summary>
    [TestMethod]
    [DataRow("missing-separator.rdoc")]
    [DataRow("duplicate-key.rdoc")]
    [DataRow("bad-key.rdoc")]
    [DataRow("unknown-directive.rdoc")]
    [DataRow("empty-include.rdoc")]
    [DataRow("inline-include.rdoc")]
    [DataRow("duplicate-include.rdoc")]
    [DataRow("bad-indent.rdoc")]
    [DataRow("nested-sequence.rdoc")]
    [DataRow("unfinished-quote.rdoc")]
    [DataRow("flow-sequence.rdoc")]
    [DataRow("comment-value.rdoc")]
    [DataRow("nested-scalar.rdoc")]
    [DataRow("tab-after-colon.rdoc")]
    [DataRow("extra-space-scalar.rdoc")]
    [DataRow("extra-space-sequence.rdoc")]
    [DataRow("tab-indent-comment.rdoc")]
    public void ParseRejectsInvalidHeaders(string filename)
    {
        var exception = Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentReader().Read(FixturePaths.Get("headers", filename)));
        Assert.AreEqual(FixturePaths.Get("headers", filename), exception.SourcePath);
        Assert.IsGreaterThan(0, exception.Line.GetValueOrDefault());
        Assert.IsGreaterThan(0, exception.Column.GetValueOrDefault());
    }

    /// <summary>Reads optional UTF-8 BOMs and rejects invalid encoding.</summary>
    [TestMethod]
    public void ReadAcceptsUtf8BomAndRejectsInvalidUtf8()
    {
        Assert.AreEqual("body\r\n", new DocumentReader().Read(FixturePaths.Get("headers", "utf8-bom.rdoc")).Body);
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentReader().Read(FixturePaths.Get("invalid-utf8.bin")));
        Assert.AreEqual(FixturePaths.Get("invalid-utf8.bin"), error.SourcePath);
    }

    /// <summary>Handles an empty header and quoted empty scalar.</summary>
    [TestMethod]
    public void ParseAcceptsEmptyHeaderAndEmptyQuotedString()
    {
        Assert.AreEqual("", new DocumentReader().Read(FixturePaths.Get("headers", "empty-header.rdoc")).Body);
        Assert.AreEqual("", new DocumentReader().Read(FixturePaths.Get("headers", "empty-scalar.rdoc")).Metadata["title"].Values[0]);
    }

    /// <summary>Reports the precise location of a malformed header entry.</summary>
    [TestMethod]
    public void HeaderErrorsIdentifyTheirSourceLocation()
    {
        string path = FixturePaths.Get("headers", "empty-include.rdoc");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new DocumentReader().Read(path));
        Assert.AreEqual(path, error.SourcePath);
        Assert.AreEqual(1, error.Line);
        Assert.AreEqual(1, error.Column);
        StringAssert.Contains(error.Message, $"{path}(1,1)");
    }
}
