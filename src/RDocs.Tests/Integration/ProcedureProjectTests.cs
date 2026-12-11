using RDocs.CLI;
using RDocs.Tests.CLI;

namespace RDocs.Tests.Integration;

/// <summary>Checks procedures through initialized project builds and published assets.</summary>
[TestClass]
[TestCategory("Integration")]
public sealed class ProcedureProjectTests
{
    /// <summary>Rebuilds edited procedure includes, components and assets, including HTML error recovery.</summary>
    [TestMethod]
    public void LiveBuild_ProcedureTemplateEdits_RebuildAndRecover()
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-live-procedure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string root = Path.Combine(parent, "project");
            var console = new MemoryConsole();
            var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual(0, application.Run(["init", root]), console.Error.ToString());
            File.Copy(Path.Combine(AppContext.BaseDirectory, "examples", "procedure-input-validation.rdoc"),
                Path.Combine(root, "content", "index.rdoc"), true);
            var builder = new LiveProjectBuilder(Path.Combine(root, "project.yaml"), null, console);
            builder.Reconcile();
            string output = Path.Combine(root, "output", "index.html");
            StringAssert.Contains(File.ReadAllText(output), "Guard is fitted");
            string include = Path.Combine(root, "content", "_includes", "procedure.rdoc");
            string original = File.ReadAllText(include);
            File.AppendAllText(include, "\nCustomized procedure template.\n");
            builder.Reconcile();
            StringAssert.Contains(File.ReadAllText(output), "Customized procedure template.");
            File.AppendAllText(include, "{% IF %}");
            builder.Reconcile();
            Assert.IsFalse(File.ReadAllText(output).Contains("data-rdocs-input", StringComparison.Ordinal));
            Assert.IsTrue(console.Error.ToString().Length > 0);
            File.WriteAllText(include, original);
            string component = Path.Combine(root, "html-templates", "procedure-input.html");
            File.AppendAllText(component, "<span>Custom control note</span>");
            string script = Path.Combine(root, "assets", "rdocs.js");
            File.AppendAllText(script, "\n// Project-owned procedure customization.\n");
            builder.Reconcile();
            StringAssert.Contains(File.ReadAllText(output), "Custom control note");
            CollectionAssert.AreEqual(File.ReadAllBytes(script),
                File.ReadAllBytes(Path.Combine(root, "output", "assets", "rdocs.js")));
        }
        finally { Directory.Delete(parent, true); }
    }

    /// <summary>Rejects YAML attributes that are invalid for the selected input type.</summary>
    [TestMethod]
    [DataRow("checkbox", "          validate: 'value > 0'\n", "not valid for this input type")]
    [DataRow("string", "          validate: 'true'\n          pass: 'OK'\n", "not valid for this input type")]
    [DataRow("number", "", "requires a 'validate' attribute")]
    [DataRow("checkbox", "          required: 'false'\n", "must be a YAML boolean")]
    public void Build_YamlProcedureTemplate_RejectsInvalidInputFields(string type, string fields, string expectedError)
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-invalid-procedure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string root = Path.Combine(parent, "project");
            var console = new MemoryConsole();
            var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual(0, application.Run(["init", root]), console.Error.ToString());
            File.WriteAllText(Path.Combine(root, "content", "index.rdoc"),
                "procedure:\n  title: Check\n  steps:\n    - title: First\n      body: Inspect\n      inputs:\n" +
                $"        - type: {type}\n          label: Test\n{fields}" +
                "---\n{% INCLUDE \"_includes/procedure.rdoc\" WITH procedure AS procedureData %}\n");
            Assert.AreEqual(1, application.Run(["build", Path.Combine(root, "project.yaml")]));
            StringAssert.Contains(console.Error.ToString(), expectedError);
            Assert.IsFalse(File.Exists(Path.Combine(root, "output", "index.html")));
        }
        finally { Directory.Delete(parent, true); }
    }

    /// <summary>Builds an initialized project's YAML data through the packaged reusable RDoc template.</summary>
    [TestMethod]
    public void Build_YamlProcedureTemplate_RendersAllInputTypes()
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-yaml-procedure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string root = Path.Combine(parent, "project");
            var console = new MemoryConsole();
            var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
            Assert.AreEqual(0, application.Run(["init", root]), console.Error.ToString());
            string source = "procedure:\n" +
                "  title: \"Inspect equipment\"\n" +
                "  steps:\n" +
                "    - title: \"Check\"\n" +
                "      body: \"Inspect the guard and measure voltage.\"\n" +
                "      inputs:\n" +
                "        - type: checkbox\n" +
                "          label: \"Guard is fitted\"\n" +
                "        - type: number\n" +
                "          label: \"Voltage\"\n" +
                "          validate: \"value >= 10 && value <= 15\"\n" +
                "        - type: string\n" +
                "          name: serial\n" +
                "          label: \"Serial number\"\n" +
                "          pass: '^SN-[0-9]+$'\n" +
                "          fail: '^SN-0+$'\n" +
                "        - type: file\n" +
                "          label: \"Inspection log\"\n" +
                "          required: false\n" +
                "          pass: 'RESULT: PASS'\n" +
                "          fail: 'RESULT: FAIL'\n" +
                "          flags: i\n" +
                "    - title: \"Finish\"\n" +
                "      body: \"Record the result.\"\n" +
                "      inputs: []\n" +
                "---\n" +
                "{% INCLUDE \"_includes/procedure.rdoc\" WITH procedure AS procedureData %}\n";
            File.WriteAllText(Path.Combine(root, "content", "index.rdoc"), source);
            Assert.AreEqual(0, application.Run(["build", Path.Combine(root, "project.yaml")]), console.Error.ToString());
            string html = File.ReadAllText(Path.Combine(root, "output", "index.html"));
            StringAssert.Contains(html, "Inspect equipment");
            StringAssert.Contains(html, "Guard is fitted");
            StringAssert.Contains(html, "data-rdocs-config=");
            StringAssert.Contains(html, "&quot;type&quot;:&quot;number&quot;");
            StringAssert.Contains(html, "Serial number");
            StringAssert.Contains(html, "Inspection log");
            Assert.AreEqual(4, html.Split("data-rdocs-input ", StringSplitOptions.None).Length - 1);
            Assert.IsFalse(console.Error.ToString().Contains("Unknown identifier", StringComparison.Ordinal));
        }
        finally { Directory.Delete(parent, true); }
    }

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
