using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises output safety guarantees of complete generation.</summary>
[TestClass]
public sealed class DocumentGeneratorTests
{
    /// <summary>Never replaces the source document or an included template.</summary>
    [TestMethod]
    public void GenerateProtectsInputAndIncludedTemplates()
    {
        string input = FixturePaths.Get("render", "success.rdoc");
        string inputTemplate = FixturePaths.Get("render", "bundle.html");
        byte[] sourceBefore = File.ReadAllBytes(input);
        byte[] templateBefore = File.ReadAllBytes(inputTemplate);
        Assert.ThrowsExactly<RDocsFormatException>(() => DocumentGenerator.Generate(input, input));
        Assert.ThrowsExactly<RDocsFormatException>(() => DocumentGenerator.Generate(input, inputTemplate));
        CollectionAssert.AreEqual(sourceBefore, File.ReadAllBytes(input));
        CollectionAssert.AreEqual(templateBefore, File.ReadAllBytes(inputTemplate));
    }
}
