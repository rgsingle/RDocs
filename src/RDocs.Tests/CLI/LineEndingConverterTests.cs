using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>Exercises conversion of rendered document line endings.</summary>
[TestClass]
public sealed class LineEndingConverterTests
{
    /// <summary>Preserves mixed endings by default and normalizes all newline forms when selected.</summary>
    [TestMethod]
    public void Convert_MixedEndings_PreservesOrNormalizes()
    {
        const string input = "a\r\nb\nc\rd\r\r\n";
        Assert.AreEqual(input, LineEndingConverter.Convert(input, null));
        Assert.AreEqual("a\nb\nc\nd\n\n", LineEndingConverter.Convert(input, LineEndingMode.Lf));
        Assert.AreEqual("a\r\nb\r\nc\r\nd\r\n\r\n", LineEndingConverter.Convert(input, LineEndingMode.CrLf));
        Assert.AreEqual("", LineEndingConverter.Convert("", LineEndingMode.Lf));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => LineEndingConverter.Convert(input, (LineEndingMode)42));
    }
}
