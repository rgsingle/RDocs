using RDocs.CLI;
using RDocs.Tests.CLI;

namespace RDocs.Tests.Integration;

/// <summary>Checks procedures through initialized project builds and published assets.</summary>
[TestClass]
[TestCategory("Integration")]
public sealed class ProcedureProjectTests
{
    /// <summary>Preserves ordinary pages and publishes stable hooks and nested asset URLs for procedures.</summary>
    [TestMethod]
    public void Build_ProcedureAndOrdinaryPage_PreservesBaselineAndAssetPaths()
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-procedure-project-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string root = Path.Combine(parent, "project");
            var console = new MemoryConsole();
            var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual(0, application.Run(["init", root]), console.Error.ToString());
            string projectPath = Path.Combine(root, "project.yaml");
            File.WriteAllText(projectPath, File.ReadAllText(projectPath).Replace("    output: index.html\n",
                "    output: index.html\n  - input: index.rdoc\n    output: guide/index.html\n"));

            Assert.AreEqual(0, application.Run(["build", projectPath]), console.Error.ToString());
            string ordinary = File.ReadAllText(Path.Combine(root, "output", "guide", "index.html"));
            StringAssert.Contains(ordinary, "<h1>Welcome</h1><p>Your RDocs project is ready.</p>");
            StringAssert.Contains(ordinary, "src=\"../assets/rdocs.js\"");
            Assert.IsFalse(ordinary.Contains("data-rdocs-", StringComparison.Ordinal));

            File.AppendAllText(Path.Combine(root, "content", "index.rdoc"),
                "\n:::procedure Setup\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure\n");
            Assert.AreEqual(0, application.Run(["build", projectPath]), console.Error.ToString());
            string html = File.ReadAllText(Path.Combine(root, "output", "guide", "index.html"));
            StringAssert.Contains(html, "src=\"../assets/rdocs.js\"");
            StringAssert.Contains(html, "data-rdocs-procedure");
            StringAssert.Contains(html, "data-rdocs-next=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Next</button>");
            Assert.IsFalse(html.Contains("onclick=", StringComparison.OrdinalIgnoreCase));
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(root, "assets", "rdocs.js")),
                File.ReadAllBytes(Path.Combine(root, "output", "assets", "rdocs.js")));
        }
        finally { Directory.Delete(parent, true); }
    }
}
