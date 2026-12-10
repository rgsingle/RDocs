using System.Diagnostics;

namespace RDocs.Tests.CLI;

/// <summary>Exercises the independently published CLI and its embedded templates.</summary>
[TestClass]
public sealed class PublishedApplicationTests
{
    /// <summary>Publishes to an empty directory and exercises built-in and editable templates.</summary>
    [TestMethod]
    public void Publish_UsesEmbeddedTemplatesAndExportsEditableProject()
    {
        string root = Path.Combine(Path.GetTempPath(), "rdocs-publish-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string publish = Path.Combine(root, "publish");
            string project = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs", "RDocs.csproj"));
            string configuration = Directory.GetParent(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))!.Name;
            Run("dotnet", root, "publish", project, "-c", configuration, "--no-build", "--no-restore",
                "--disable-build-servers", "-m:1", "-o", publish);
            Assert.IsFalse(Directory.Exists(Path.Combine(publish, "templates")));

            string executable = Path.Combine(publish, OperatingSystem.IsWindows() ? "RDocs.exe" : "RDocs");
            Assert.IsTrue(File.Exists(executable));
            string input = Path.Combine(root, "input.rdoc");
            File.WriteAllText(input, "---\n# Published example\n");
            string output = Path.Combine(root, "built-in.html");
            Run(executable, root, "render", input, output);
            StringAssert.Contains(File.ReadAllText(output), "<h1>Published example</h1>");
            Assert.IsTrue(File.Exists(Path.Combine(root, "style.css")));

            string initialized = Path.Combine(root, "project");
            Run(executable, root, "init", initialized);
            string templates = Path.Combine(initialized, "html-templates");
            Assert.IsTrue(File.Exists(Path.Combine(templates, "page.html")));
            Assert.IsTrue(File.Exists(Path.Combine(initialized, "assets", "style.css")));
            File.WriteAllText(Path.Combine(templates, "heading.html"), "<h{{level}} class=\"custom\">{{children}}</h{{level}}>");
            string overridden = Path.Combine(root, "override.html");
            Run(executable, root, "render", input, overridden, "--templates", templates);
            StringAssert.Contains(File.ReadAllText(overridden), "<h1 class=\"custom\">Published example</h1>");
            Run(executable, root, "build", Path.Combine(initialized, "project.yaml"));
            StringAssert.Contains(File.ReadAllText(Path.Combine(initialized, "output", "index.html")), "<h1 class=\"custom\">Welcome</h1>");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Runs a CLI command and reports both output streams on failure.</summary>
    private static void Run(string executable, string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
    }
}
