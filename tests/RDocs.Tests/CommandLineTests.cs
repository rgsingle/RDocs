using System.Diagnostics;
using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises CLI exit codes, diagnostics, and output safety.</summary>
[TestClass]
public sealed class CommandLineTests
{
    /// <summary>Displays help without performing processing.</summary>
    [TestMethod]
    public void HelpPrintsUsageAndSucceeds()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(0, CommandLine.Run(new[] { "--help" }, output, error));
        StringAssert.Contains(output.ToString(), "Usage:");
        StringAssert.Contains(output.ToString(), "relative to the declaring .rdoc file");
        StringAssert.Contains(output.ToString(), "working directory");
        StringAssert.Contains(output.ToString(), "rdocs docs/index.rdoc --output site/index.html");
        StringAssert.Contains(output.ToString(), "rdocs build examples/site.yaml");
        StringAssert.Contains(output.ToString(), "1  Processing error");
        StringAssert.Contains(output.ToString(), "2  Invalid command usage");
        Assert.AreEqual("", error.ToString());
        Assert.AreEqual(0, CommandLine.Run(new[] { "input.rdoc", "--help" }, output, error));
    }

    /// <summary>Resolves the default and explicit output paths.</summary>
    [TestMethod]
    public void ResolvePathsUsesDocumentSiblingOrCurrentDirectory()
    {
        string input = FixturePaths.Get("resolver", "docs", "example.rdoc");
        CommandLinePaths defaultPaths = CommandLine.ResolvePaths(input, null);
        Assert.AreEqual(input, defaultPaths.InputPath);
        Assert.AreEqual(Path.ChangeExtension(input, ".html"), defaultPaths.OutputPath);
        CommandLinePaths explicitPaths = CommandLine.ResolvePaths(input, "output.html");
        Assert.AreEqual(Path.GetFullPath("output.html"), explicitPaths.OutputPath);
    }

    /// <summary>Reports invalid arguments with the usage exit code.</summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("--root")]
    [DataRow("-o")]
    [DataRow("a.rdoc b.rdoc")]
    [DataRow("a.rdoc -o out.html -o other.html")]
    [DataRow("build site.yaml extra")]
    [DataRow("build site.yaml --output out.html")]
    public void InvalidArgumentsReturnUsageError(string arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(2, CommandLine.Run(arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries), output, error));
        StringAssert.Contains(error.ToString(), "Usage:");
    }

    /// <summary>Generates the expected UTF-8 output and replaces an existing file.</summary>
    [TestMethod]
    public void ValidInputOverwritesOutputWithExpectedHtml()
    {
        string input = FixturePaths.Get("render", "success.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        try
        {
            File.Copy(FixturePaths.Get("cli", "existing-output.txt"), target);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { input, "-o", target }, output, error), error.ToString());
            CollectionAssert.AreEqual(File.ReadAllBytes(FixturePaths.Get("render", "success.expected.html")), File.ReadAllBytes(target));
            Assert.AreEqual("", error.ToString());
        }
        finally { File.Delete(target); }
    }

    /// <summary>Writes the default sibling output path.</summary>
    [TestMethod]
    public void DefaultOutputIsSiblingHtml()
    {
        string input = FixturePaths.Get("render", "default-output.rdoc");
        string target = Path.ChangeExtension(input, ".html");
        Assert.IsFalse(File.Exists(target), "Default output path must be unused before the test.");
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { input }, output, error), error.ToString());
            CollectionAssert.AreEqual(File.ReadAllBytes(FixturePaths.Get("render", "default-output.expected.html")), File.ReadAllBytes(target));
        }
        finally { File.Delete(target); }
    }

    /// <summary>Generates the checked-in full-page example exactly.</summary>
    [TestMethod]
    public void ExampleGeneratesCheckedInStandalonePage()
    {
        string input = FixturePaths.Get("examples", "example.rdoc");
        string expected = FixturePaths.Get("examples", "example-output.html");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-example-{Guid.NewGuid():N}.html");
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { input, "--output", target }, output, error), error.ToString());
            CollectionAssert.AreEqual(File.ReadAllBytes(expected), File.ReadAllBytes(target));
            Assert.AreEqual("", error.ToString());
        }
        finally { File.Delete(target); }
    }

    /// <summary>Generates the practical authoring example as a complete page.</summary>
    [TestMethod]
    public void AuthoringExampleGeneratesPage()
    {
        string input = FixturePaths.Get("examples", "authoring.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-authoring-{Guid.NewGuid():N}.html");
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { input, "-o", target }, output, error), error.ToString());
            string html = File.ReadAllText(target);
            StringAssert.Contains(html, "<!doctype html>");
            StringAssert.Contains(html, "<nav aria-label=\"Page navigation\">");
            StringAssert.Contains(html, "<caption>Supported inputs</caption>");
            StringAssert.Contains(html, "Generate &amp; review the page.");
            StringAssert.Contains(html, "topic=docs&amp;lang=en");
            StringAssert.Contains(html, "<footer>Made with RDocs &amp; HTMLKit</footer>");
            StringAssert.Contains(html, "</html>");
        }
        finally { File.Delete(target); }
    }

    /// <summary>Generates the documented first document with the optional HTMLKit.</summary>
    [TestMethod]
    public void QuickStartGeneratesExpectedStandalonePage()
    {
        string input = FixturePaths.Get("quickstart.rdoc");
        string expected = FixturePaths.Get("quickstart.expected.html");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-quickstart-{Guid.NewGuid():N}.html");
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(0, CommandLine.Run(new[] { input, "-o", target }, output, error), error.ToString());
            CollectionAssert.AreEqual(File.ReadAllBytes(expected), File.ReadAllBytes(target));
        }
        finally { File.Delete(target); }
    }

    /// <summary>Leaves existing output untouched when rendering fails.</summary>
    [TestMethod]
    public void RenderingFailureDoesNotReplaceExistingOutput()
    {
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        try
        {
            File.Copy(FixturePaths.Get("cli", "existing-output.txt"), target);
            byte[] original = File.ReadAllBytes(target);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("render", "missing-import.rdoc"), "-o", target }, output, error));
            StringAssert.Contains(error.ToString(), "Unknown template");
            CollectionAssert.AreEqual(original, File.ReadAllBytes(target));
        }
        finally { File.Delete(target); }
    }

    /// <summary>Does not create an output file when rendering fails.</summary>
    [TestMethod]
    public void RenderingFailureDoesNotCreateOutput()
    {
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("render", "missing-variable.rdoc"), "-o", target }, output, error));
            Assert.IsFalse(File.Exists(target));
            StringAssert.Contains(error.ToString(), "Missing variable");
        }
        finally { File.Delete(target); }
    }

    /// <summary>Removes the temporary output if the destination cannot be replaced.</summary>
    [TestMethod]
    public void OutputFailureDoesNotLeavePartialFiles()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}");
        string target = Path.Combine(directory, "existing-directory");
        Directory.CreateDirectory(target);
        try
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("render", "success.rdoc"), "-o", target }, output, error));
            Assert.IsTrue(Directory.Exists(target));
            Assert.IsEmpty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(target);
            Directory.Delete(directory);
        }
    }

    /// <summary>Generates an explicit relative output from the process working directory.</summary>
    [TestMethod]
    public void ProgramGeneratesRelativeOutputInWorkingDirectory()
    {
        string name = $"rdocs-output-{Guid.NewGuid():N}.html";
        string path = Path.Combine(Path.GetTempPath(), name);
        try
        {
            var start = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetTempPath()
            };
            start.ArgumentList.Add(typeof(Program).Assembly.Location);
            start.ArgumentList.Add(FixturePaths.Get("render", "success.rdoc"));
            start.ArgumentList.Add("--output");
            start.ArgumentList.Add(name);
            using Process process = Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd();
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode, error);
            Assert.AreEqual("", output);
            CollectionAssert.AreEqual(File.ReadAllBytes(FixturePaths.Get("render", "success.expected.html")), File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }

    /// <summary>Reports malformed documents and unreadable includes.</summary>
    [TestMethod]
    public void InvalidDocumentAndMissingIncludeReturnProcessingError()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("headers", "missing-separator.rdoc") }, output, error));
        StringAssert.Contains(error.ToString(), "RDocs:");
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("cli", "missing-include.rdoc") }, output, error));
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("cli", "absolute-include.rdoc") }, output, error));
        StringAssert.Contains(error.ToString(), "Include path must be relative");
        StringAssert.Contains(error.ToString(), $"{FixturePaths.Get("cli", "absolute-include.rdoc")}(2,5)");
    }

    /// <summary>Reports a missing include at its source without replacing output.</summary>
    [TestMethod]
    public void MissingIncludeReportsLocationAndPreservesOutput()
    {
        string input = FixturePaths.Get("cli", "missing-include.rdoc");
        string target = Path.Combine(Path.GetTempPath(), $"rdocs-output-{Guid.NewGuid():N}.html");
        try
        {
            File.Copy(FixturePaths.Get("cli", "existing-output.txt"), target);
            byte[] original = File.ReadAllBytes(target);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Assert.AreEqual(1, CommandLine.Run(new[] { input, "-o", target }, output, error));
            StringAssert.Contains(error.ToString(), $"{input}(2,5)");
            StringAssert.Contains(error.ToString(), Path.Combine(Path.GetDirectoryName(input)!, "missing.html"));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(target));
        }
        finally { File.Delete(target); }
    }

    /// <summary>Explains missing output directories without creating them.</summary>
    [TestMethod]
    public void MissingOutputDirectoryReportsGuidance()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"rdocs-missing-{Guid.NewGuid():N}");
        string target = Path.Combine(directory, "output.html");
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.AreEqual(1, CommandLine.Run(new[] { FixturePaths.Get("render", "success.rdoc"), "-o", target }, output, error));
        StringAssert.Contains(error.ToString(), target);
        StringAssert.Contains(error.ToString(), directory);
        StringAssert.Contains(error.ToString(), "exists and is writable");
        Assert.IsFalse(Directory.Exists(directory));
    }

    /// <summary>Checks the actual program entry point.</summary>
    [TestMethod]
    public void ProgramEntryPointExposesHelp()
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.ArgumentList.Add("--help");
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, error);
        StringAssert.Contains(output, "Usage:");
    }
}
