using RDocs.CLI;
using System.Security.AccessControl;
using System.Security.Principal;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies application routing, diagnostics, and exit codes.
/// </summary>
[TestClass]
public sealed class RDocApplicationTests
{
    /// <summary>Normalizes completed raw and HTML output while preserving default mixed endings.</summary>
    [TestMethod]
    [DataRow("lf", ".md")]
    [DataRow("crlf", ".md")]
    [DataRow("lf", ".html")]
    [DataRow("crlf", ".html")]
    public void Run_Render_LineEndings_ConvertsCompletedDocument(string mode, string extension)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "mixed.rdoc");
            string mixed = "# Mixed\r\n\n```\nfirst\r\nsecond\nthird\rfourth\n```\n";
            File.WriteAllText(input, "---\n" + mixed);
            string baseline = Path.Combine(directory, "default" + extension);
            string selected = Path.Combine(directory, "selected" + extension);
            var console = new MemoryConsole();
            var application = CreateApplication(console);
            Assert.AreEqual(0, application.Run(["render", input, baseline]), console.Error.ToString());
            Assert.AreEqual(0, application.Run(["render", input, selected, "--line-endings", mode]), console.Error.ToString());
            string original = File.ReadAllText(baseline);
            string converted = File.ReadAllText(selected);
            string expected = original.Replace("\r\n", "\n").Replace('\r', '\n');
            if (mode == "crlf")
                expected = expected.Replace("\n", "\r\n");
            Assert.AreEqual(expected, converted);
            if (extension == ".md")
                Assert.AreEqual(mixed, original);
            else
            {
                string newline = mode == "crlf" ? "\r\n" : "\n";
                StringAssert.Contains(converted, "<pre><code>first" + newline + "second" + newline +
                    "third" + newline + "fourth" + newline + "</code></pre>");
            }
            StringAssert.Contains(converted, "first");
            StringAssert.Contains(converted, "third");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Converts inline CSS without rewriting the selected template or stylesheet.</summary>
    [TestMethod]
    [DataRow("lf")]
    [DataRow("crlf")]
    public void Run_Render_LineEndings_LeavesCustomTemplateUnchanged(string mode)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "empty.rdoc");
            string template = Path.Combine(directory, "page.html");
            string stylesheet = Path.Combine(directory, "style.css");
            string output = Path.Combine(directory, "result.html");
            const string page = "<title>{{title}}</title>\r\n<style>{{style}}</style>\n<main>{{body}}</main>";
            const string css = "a\r\nb\nc\rd";
            File.WriteAllText(input, "---\n");
            File.WriteAllText(template, page);
            File.WriteAllText(stylesheet, css);
            var console = new MemoryConsole();
            Assert.AreEqual(0, CreateApplication(console).Run(
                ["render", input, output, "--templates", directory, "--line-endings", mode]), console.Error.ToString());
            string expected = "<title>Untitled</title>\n<style>a\nb\nc\nd</style>\n<main></main>";
            if (mode == "crlf")
                expected = expected.Replace("\n", "\r\n");
            Assert.AreEqual(expected, File.ReadAllText(output));
            Assert.AreEqual(page, File.ReadAllText(template));
            Assert.AreEqual(css, File.ReadAllText(stylesheet));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Normalizes each generated project document without changing copied assets.</summary>
    [TestMethod]
    [DataRow("lf")]
    [DataRow("crlf")]
    public void Run_Build_LineEndings_ConvertsDocumentsButNotAssets(string mode)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "content", "mixed.rdoc");
            File.WriteAllText(input, "---\n# Mixed\r\n\n```\nfirst\r\nsecond\nthird\rfourth\n```\n");
            string asset = Path.Combine(directory, "content", "static", "mixed.txt");
            byte[] assetBytes = System.Text.Encoding.UTF8.GetBytes("a\r\nb\nc\rd");
            File.WriteAllBytes(asset, assetBytes);
            string project = Path.Combine(directory, "project.yaml");
            const string yaml = "sourceDirectory: content\noutputDirectory: {0}\ndocuments:\n" +
                "  - input: mixed.rdoc\n    output: result.md\n  - input: mixed.rdoc\n    output: result.html\n" +
                "assets:\n  source: static\n  destination: assets\n";
            var console = new MemoryConsole();
            var application = CreateApplication(console);
            File.WriteAllText(project, string.Format(yaml, "baseline"));
            Assert.AreEqual(0, application.Run(["build", project]), console.Error.ToString());
            File.WriteAllText(project, string.Format(yaml, "converted"));
            Assert.AreEqual(0, application.Run(["build", project, "--line-endings", mode]), console.Error.ToString());
            foreach (string name in new[] { "result.md", "result.html" })
            {
                string original = File.ReadAllText(Path.Combine(directory, "baseline", name));
                string expected = original.Replace("\r\n", "\n").Replace('\r', '\n');
                if (mode == "crlf")
                    expected = expected.Replace("\n", "\r\n");
                Assert.AreEqual(expected, File.ReadAllText(Path.Combine(directory, "converted", name)));
            }
            CollectionAssert.AreEqual(assetBytes, File.ReadAllBytes(Path.Combine(directory, "converted", "assets", "mixed.txt")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "converted", "assets", "style.css")));
            Assert.AreEqual("---\n# Mixed\r\n\n```\nfirst\r\nsecond\nthird\rfourth\n```\n", File.ReadAllText(input));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Rejects invalid line-ending choices before reading input or publishing output.</summary>
    [TestMethod]
    public void Run_InvalidLineEndings_IsUsageFailure()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var console = new MemoryConsole();
            var application = CreateApplication(console);
            string output = Path.Combine(directory, "result.md");
            Assert.AreEqual((int)ExitCode.UsageFailure,
                application.Run(["render", Path.Combine(directory, "missing.rdoc"), output, "--line-endings", "native"]));
            Assert.IsFalse(File.Exists(output));
            StringAssert.Contains(console.Error.ToString(), "--line-endings");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>
    /// Verifies help succeeds and describes the render command.
    /// </summary>
    [TestMethod]
    public void Run_Help_ReturnsSuccessAndWritesHelp()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console);

        var exitCode = application.Run(["--help"]);

        Assert.AreEqual((int)ExitCode.Success, exitCode);
        StringAssert.Contains(console.Out.ToString(), "Usage: RDocs");
        StringAssert.Contains(console.Out.ToString(), "build");
        StringAssert.Contains(console.Out.ToString(), "Render an RDoc document");
        Assert.AreEqual(string.Empty, console.Error.ToString());
    }

    /// <summary>
    /// Verifies invalid arguments retain their usage diagnostic.
    /// </summary>
    [TestMethod]
    public void Run_InvalidArguments_ReturnsUsageFailureAndDiagnostic()
    {
        var console = new MemoryConsole();
        var application = CreateApplication(console);

        var exitCode = application.Run(["input.rdoc"]);

        Assert.AreEqual((int)ExitCode.UsageFailure, exitCode);
        Assert.AreEqual(
            "Error: Missing required argument '<output>' or option '--output'." +
            Environment.NewLine +
            "Usage: RDocs render <input> [output] [options]" +
            Environment.NewLine,
            console.Error.ToString());
        Assert.AreEqual(string.Empty, console.Out.ToString());
    }

    /// <summary>
    /// Verifies every documented invocation form renders the same output.
    /// </summary>
    [TestMethod]
    [DataRow("positional")]
    [DataRow("--output")]
    [DataRow("--output=...")]
    [DataRow("-o")]
    [DataRow("legacy")]
    public void Run_Render_WritesRenderedOutput(string invocation)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, "name: Ada\n---\nHello {{ name }}!");
            var console = new MemoryConsole();
            var application = CreateApplication(console);

            var exitCode = application.Run(CreateArguments(invocation, input, output));

            Assert.AreEqual((int)ExitCode.Success, exitCode);
            Assert.AreEqual("Hello Ada!", File.ReadAllText(output));
            Assert.AreEqual(string.Empty, console.Error.ToString());
            Assert.AreEqual(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Renders HTML by output extension and leaves other extensions as evaluated text.
    /// </summary>
    [TestMethod]
    [DataRow("result.html", true)]
    [DataRow("result.HTML", true)]
    [DataRow("result.htm", false)]
    [DataRow("result", false)]
    public void Run_Render_SelectsOutputByExtension(string filename, bool html)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string output = Path.Combine(directory, filename);
            string templates = Path.Combine(directory, "templates");
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration", "templates"), templates);
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            var console = new MemoryConsole();
            var arguments = html
                ? new[] { "render", input, output, "--templates", templates }
                : new[] { "render", input, output };

            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(arguments), console.Error.ToString());
            string content = File.ReadAllText(output);
            if (html)
                StringAssert.Contains(content, "<h1>Second</h1>");
            else
            {
                string source = File.ReadAllText(input);
                Assert.AreEqual(source[(source.IndexOf('\n') + 1)..], content);
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Leaves linked assets under a supplied custom page's control.</summary>
    [TestMethod]
    public void Run_StandaloneHtml_CustomPageDoesNotPublishStylesheet()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string output = Path.Combine(directory, "result.html");
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(
                ["render", input, output, "--templates", Path.Combine(AppContext.BaseDirectory, "templates")]),
                console.Error.ToString());
            StringAssert.Contains(File.ReadAllText(output), "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "style.css")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "rdocs.js")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Publishes the embedded stylesheet beside the HTML, not beside the input.</summary>
    [TestMethod]
    [DataRow("result.html")]
    [DataRow("result.HTML")]
    public void Run_HtmlRenderWithoutTemplates_UsesBuiltInKit(string filename)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string outputDirectory = Path.Combine(directory, "standalone");
            Directory.CreateDirectory(outputDirectory);
            string output = Path.Combine(outputDirectory, filename);
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(["render", input, output]),
                console.Error.ToString());
            StringAssert.Contains(File.ReadAllText(output), "<h1>Second</h1>");
            StringAssert.Contains(File.ReadAllText(output), "<link rel=\"stylesheet\" href=\"style.css\">");
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "templates", "style.css")),
                File.ReadAllBytes(Path.Combine(outputDirectory, "style.css")));
            StringAssert.Contains(File.ReadAllText(output), "<script src=\"rdocs.js\" defer></script>");
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "templates", "rdocs.js")),
                File.ReadAllBytes(Path.Combine(outputDirectory, "rdocs.js")));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "style.css")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Builds a project with an omitted template directory through the CLI.</summary>
    [TestMethod]
    public void Run_BuildWithoutTemplates_UsesBuiltInKit()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string project = Path.Combine(directory, "builtin.yaml");
            File.WriteAllText(project,
                "sourceDirectory: content\noutputDirectory: result\ndocuments:\n  - input: two.rdoc\n    output: nested/index.html\n");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(["build", project]),
                console.Error.ToString());
            string html = File.ReadAllText(Path.Combine(directory, "result", "nested", "index.html"));
            StringAssert.Contains(html, "<h1>Second</h1>");
            StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.IsFalse(File.Exists(Path.Combine(directory, "result", "nested", "style.css")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Uses an existing stylesheet without replacing or reading its contents.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_ProtectsExistingStylesheet()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "content", "two.rdoc");
            string css = Path.Combine(directory, "style.css");
            string output = Path.Combine(directory, "result.html");
            File.WriteAllText(css, "custom stylesheet");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run(["render", input, output]), console.Error.ToString());
            Assert.AreEqual("custom stylesheet", File.ReadAllText(css));
            StringAssert.Contains(File.ReadAllText(output), "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.AreEqual(0, Directory.GetFiles(directory, ".*.tmp").Length);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Preserves an existing global script during standalone HTML rendering.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_ProtectsExistingScript()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string script = Path.Combine(directory, "rdocs.js");
            File.WriteAllText(script, "custom script");
            var console = new MemoryConsole();
            Assert.AreEqual(0, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), Path.Combine(directory, "result.html")]),
                console.Error.ToString());
            Assert.AreEqual("custom script", File.ReadAllText(script));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Copies a script override when the embedded page is selected.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_PublishesScriptOverride()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string templates = Path.Combine(directory, "sparse");
            Directory.CreateDirectory(templates);
            File.WriteAllText(Path.Combine(templates, "rdocs.js"), "// customized");
            var console = new MemoryConsole();
            Assert.AreEqual(0, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), Path.Combine(directory, "result.html"),
                    "--templates", templates]), console.Error.ToString());
            Assert.AreEqual("// customized", File.ReadAllText(Path.Combine(directory, "rdocs.js")));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Reports script publication failures and leaves the HTML unpublished.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_ScriptFailureDoesNotPublishHtml()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "rdocs.js"));
            string output = Path.Combine(directory, "result.html");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), output]));
            StringAssert.Contains(console.Error.ToString(), "Unable to write script");
            Assert.IsFalse(File.Exists(output));
            Assert.IsTrue(File.Exists(Path.Combine(directory, "style.css")));
            Assert.AreEqual(0, Directory.GetFiles(directory, ".*.tmp").Length);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Does not overwrite an existing HTML destination or create a stylesheet.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_ExistingOutputDoesNotPublishStylesheet()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string output = Path.Combine(directory, "result.html");
            File.WriteAllText(output, "previous");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), output]));
            Assert.AreEqual("previous", File.ReadAllText(output));
            Assert.IsFalse(File.Exists(Path.Combine(directory, "style.css")));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Reports stylesheet publication errors without publishing HTML or leaving temporary files.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Run_BuiltInHtml_StylesheetFailureDoesNotPublishHtml(bool invalidOverride)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string templates = Path.Combine(directory, "sparse");
            Directory.CreateDirectory(templates);
            if (invalidOverride)
                Directory.CreateDirectory(Path.Combine(templates, "style.css"));
            else
                Directory.CreateDirectory(Path.Combine(directory, "style.css"));
            string output = Path.Combine(directory, "result.html");
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), output, "--templates", templates]));
            StringAssert.Contains(console.Error.ToString(), "Unable to write stylesheet");
            StringAssert.Contains(console.Error.ToString(), "style.css");
            Assert.IsFalse(File.Exists(output));
            Assert.AreEqual(0, Directory.GetFiles(directory, ".*.tmp").Length);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Skips even an unreadable stylesheet source when the output CSS already exists.</summary>
    [TestMethod]
    public void Run_BuiltInHtml_ExistingStylesheetSkipsOverrideRead()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string templates = Path.Combine(directory, "sparse");
            Directory.CreateDirectory(Path.Combine(templates, "style.css"));
            string css = Path.Combine(directory, "style.css");
            File.WriteAllBytes(css, [0xff, 0x00, 0x61]);
            var console = new MemoryConsole();
            Assert.AreEqual(0, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), Path.Combine(directory, "result.html"),
                    "--templates", templates]), console.Error.ToString());
            CollectionAssert.AreEqual(new byte[] { 0xff, 0x00, 0x61 }, File.ReadAllBytes(css));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>
    /// Reports a missing template directory as a processing failure without publishing output.
    /// </summary>
    [TestMethod]
    public void Run_HtmlRender_MissingTemplateDirectoryIsProcessingFailure()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string output = Path.Combine(directory, "result.html");
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            var console = new MemoryConsole();

            string templates = Path.Combine(directory, "missing");
            Assert.AreEqual((int)ExitCode.ProcessingFailure,
                CreateApplication(console).Run(["render", input, output, "--templates", templates]));
            StringAssert.Contains(console.Error.ToString(), templates);
            Assert.IsFalse(File.Exists(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Reports an unreadable stylesheet override without publishing output.</summary>
    [TestMethod]
    public void Run_HtmlRender_InvalidStylesheetOverrideIsProcessingFailure()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "content", "two.rdoc");
            string output = Path.Combine(directory, "result.html");
            File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title><style>{{style}}</style>{{body}}");
            Directory.CreateDirectory(Path.Combine(directory, "style.css"));
            var console = new MemoryConsole();
            Assert.AreEqual((int)ExitCode.ProcessingFailure,
                CreateApplication(console).Run(["render", input, output, "--templates", directory]));
            StringAssert.Contains(console.Error.ToString(), "style.css");
            Assert.IsFalse(File.Exists(output));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Renders a single file with a sparse component override and embedded page and CSS.</summary>
    [TestMethod]
    public void Run_HtmlRender_SparseOverrides_UseBuiltInsPerFile()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string templates = Path.Combine(directory, "sparse");
            Directory.CreateDirectory(templates);
            File.WriteAllText(Path.Combine(templates, "heading.html"), "<header>{{children}}</header>");
            File.WriteAllText(Path.Combine(templates, "style.css"), "body { color: red; }\r\n");
            string output = Path.Combine(directory, "result.html");
            var console = new MemoryConsole();
            Assert.AreEqual(0, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), output, "--templates", templates]),
                console.Error.ToString());
            string html = File.ReadAllText(output);
            StringAssert.Contains(html, "<title>Second</title>");
            StringAssert.Contains(html, "<header>Second</header>");
            StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.AreEqual("body { color: red; }\r\n", File.ReadAllText(Path.Combine(directory, "style.css")));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Rejects an existing override file that is locked against reads.</summary>
    [TestMethod]
    public void Run_HtmlRender_LockedOverride_DoesNotFallBack()
    {
        if (!OperatingSystem.IsWindows()) return;
        var directory = CreateTemporaryDirectory();
        try
        {
            string templates = Path.Combine(directory, "sparse");
            Directory.CreateDirectory(templates);
            string page = Path.Combine(templates, "page.html");
            File.WriteAllText(page, "<title>{{title}}</title>{{body}}");
            string output = Path.Combine(directory, "result.html");
            using (var locked = new FileStream(page, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var console = new MemoryConsole();
                Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(
                    ["render", Path.Combine(directory, "content", "two.rdoc"), output, "--templates", templates]));
                StringAssert.Contains(console.Error.ToString(), page);
                Assert.IsFalse(File.Exists(output));
            }
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    /// <summary>Rejects an inaccessible directory even when its selected page exists.</summary>
    [TestMethod]
    public void Run_HtmlRender_InaccessibleOverrideDirectory_Fails()
    {
        if (!OperatingSystem.IsWindows()) return;
        var directory = CreateTemporaryDirectory();
        string templates = Path.Combine(directory, "sparse");
        Directory.CreateDirectory(templates);
        File.WriteAllText(Path.Combine(templates, "page.html"), "<title>{{title}}</title>{{body}}");
        var info = new DirectoryInfo(templates);
        var restricted = info.GetAccessControl();
        var rule = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        bool applied = false;
        try
        {
            restricted.AddAccessRule(rule);
            info.SetAccessControl(restricted);
            applied = true;
            var console = new MemoryConsole();
            string output = Path.Combine(directory, "result.html");
            Assert.AreEqual((int)ExitCode.ProcessingFailure, CreateApplication(console).Run(
                ["render", Path.Combine(directory, "content", "two.rdoc"), output, "--templates", templates]));
            StringAssert.Contains(console.Error.ToString(), templates);
            Assert.IsFalse(File.Exists(output));
        }
        finally
        {
            if (applied)
            {
                restricted.RemoveAccessRuleSpecific(rule);
                info.SetAccessControl(restricted);
            }
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Ignores templates for raw output, even when a supplied directory is missing.
    /// </summary>
    [TestMethod]
    public void Run_RawRender_DoesNotReadTemplates()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string output = Path.Combine(directory, "result.md");
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            var console = new MemoryConsole();

            Assert.AreEqual((int)ExitCode.Success,
                CreateApplication(console).Run(["render", input, output, "--templates", Path.Combine(directory, "missing")]),
                console.Error.ToString());
            string source = File.ReadAllText(input);
            Assert.AreEqual(source[(source.IndexOf('\n') + 1)..], File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Preserves an existing HTML output when rendering a single file.
    /// </summary>
    [TestMethod]
    public void Run_HtmlRender_DoesNotOverwrite()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            string input = Path.Combine(directory, "input.rdoc");
            string output = Path.Combine(directory, "result.html");
            string templates = Path.Combine(directory, "templates");
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration", "templates"), templates);
            File.Copy(Path.Combine(directory, "content", "two.rdoc"), input);
            File.WriteAllText(output, "previous");
            var console = new MemoryConsole();

            Assert.AreEqual((int)ExitCode.ProcessingFailure,
                CreateApplication(console).Run(["render", input, output, "--templates", templates]));
            Assert.AreEqual("previous", File.ReadAllText(output));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies a missing input fails without creating the requested output.
    /// </summary>
    [TestMethod]
    public void Run_MissingInput_ReturnsProcessingFailureWithoutOutput()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "missing.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to load or render input");
            Assert.IsFalse(File.Exists(output));
            Assert.AreEqual(0, Directory.GetFiles(directory).Length);
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies parse and render failures do not create output files.
    /// </summary>
    [TestMethod]
    [DataRow("invalid document")]
    [DataRow("---\n{{ missing }}")]
    public void Run_ParseOrRenderFailure_DoesNotCreateOutput(string source)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, source);
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to load or render input");
            Assert.IsFalse(File.Exists(output));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies an existing destination is preserved and not overwritten.
    /// </summary>
    [TestMethod]
    public void Run_ExistingOutput_ReturnsProcessingFailureWithoutOverwriting()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "output.md");
        try
        {
            File.WriteAllText(input, "---\nRendered");
            File.WriteAllText(output, "existing");
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "already exists");
            Assert.AreEqual("existing", File.ReadAllText(output));
            Assert.AreEqual(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies an unavailable output directory reports a processing failure.
    /// </summary>
    [TestMethod]
    public void Run_UnavailableOutputDirectory_ReturnsProcessingFailure()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var input = Path.Combine(directory, "input.rdoc");
        var output = Path.Combine(directory, "missing", "output.md");
        try
        {
            File.WriteAllText(input, "---\nRendered");
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to write output");
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Renders the examples in the documentation and compares their displayed output.
    /// </summary>
    [TestMethod]
    [DataRow("README.md")]
    [DataRow("rdoc-format.md")]
    public void Run_DocumentedInlineExample_MatchesDisplayedOutput(string filename)
    {
        string documentation = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "documentation", filename))
            .Replace("\r\n", "\n");
        string inputText = ReadCodeBlock(documentation, "rdoc");
        string expected = ReadCodeBlock(documentation, "markdown");
        string directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string input = Path.Combine(directory, "example.rdoc");
        string output = Path.Combine(directory, "example.md");
        try
        {
            File.WriteAllText(input, inputText);
            var console = new MemoryConsole();

            Assert.AreEqual((int)ExitCode.Success,
                CreateApplication(console).Run(["render", input, "--output", output]), console.Error.ToString());
            Assert.AreEqual(expected, File.ReadAllText(output).Replace("\r\n", "\n"));
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Renders the README example as HTML with its linked standalone stylesheet.
    /// </summary>
    [TestMethod]
    public void Run_ReadmeExample_RendersHtmlWithLinkedStylesheet()
    {
        string readme = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "documentation", "README.md"))
            .Replace("\r\n", "\n");
        string directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string input = Path.Combine(directory, "example.rdoc");
        string output = Path.Combine(directory, "example.html");
        try
        {
            File.WriteAllText(input, ReadCodeBlock(readme, "rdoc"));
            var console = new MemoryConsole();

            Assert.AreEqual((int)ExitCode.Success, CreateApplication(console).Run([
                "render", input, "--output", output
            ]), console.Error.ToString());
            string html = File.ReadAllText(output);
            StringAssert.Contains(html, "<title>Project Notes</title>");
            StringAssert.Contains(html, "<h1>Project Notes</h1>");
            StringAssert.Contains(html, "<p>Write your notes here.</p>");
            StringAssert.Contains(html, "<link rel=\"stylesheet\" href=\"style.css\">");
            Assert.IsTrue(File.Exists(Path.Combine(directory, "style.css")));
            StringAssert.Contains(html, "<script src=\"rdocs.js\" defer></script>");
            Assert.IsTrue(File.Exists(Path.Combine(directory, "rdocs.js")));
        }
        finally
        {
            if (File.Exists(input))
                File.Delete(input);
            if (File.Exists(output))
                File.Delete(output);
            File.Delete(Path.Combine(directory, "style.css"));
            File.Delete(Path.Combine(directory, "rdocs.js"));
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Reads the first fenced code block with the requested language from documentation.
    /// </summary>
    private static string ReadCodeBlock(string documentation, string language)
    {
        string marker = $"```{language}\n";
        int start = documentation.IndexOf(marker, StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(0, start, $"Missing {language} example.");
        start += marker.Length;
        int end = documentation.IndexOf("```\n", start, StringComparison.Ordinal);
        Assert.IsGreaterThanOrEqualTo(start, end, $"Unclosed {language} example.");
        return documentation[start..end];
    }

    /// <summary>
    /// Verifies the documented quick-start example renders through the CLI.
    /// </summary>
    [TestMethod]
    public void Run_DocumentedQuickStartExample_RendersYamlControlFlowAndInclude()
    {
        var input = Path.Combine(AppContext.BaseDirectory, "examples", "quick-start.rdoc");
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var output = Path.Combine(directory, "quick-start.md");
        try
        {
            var console = new MemoryConsole();
            var exitCode = CreateApplication(console).Run(["render", input, output]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual(
                string.Join(
                    "\n",
                    "# Project Notes",
                    "",
                    "Simple source. Structured documents.",
                    "",
                    "Status: published.",
                    "",
                    "- Step 1",
                    "- Step 2",
                    "- Step 3",
                    "",
                    "*Generated with RDocs: Project Notes*",
                    ""),
                File.ReadAllText(output).Replace("\r\n", "\n"));
            var bytes = File.ReadAllBytes(output);
            Assert.IsFalse(
                bytes.Length >= 3 &&
                bytes[0] == 0xEF &&
                bytes[1] == 0xBB &&
                bytes[2] == 0xBF,
                "CLI output should be UTF-8 without a byte-order mark.");
        }
        finally
        {
            if (File.Exists(output))
                File.Delete(output);
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Verifies a project renders multiple documents using paths relative to its file.
    /// </summary>
    [TestMethod]
    public void Run_BuildProject_RendersEveryDeclaredDocument()
    {
        var directory = CreateTemporaryDirectory();
        var outputDirectory = Path.Combine(directory, "rendered");
        try
        {
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: rendered
                documents:
                  - input: two.rdoc
                    output: one.md
                  - input: raw.rdoc
                    output: two.txt
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            string firstSource = File.ReadAllText(Path.Combine(directory, "content", "two.rdoc"));
            string secondSource = File.ReadAllText(Path.Combine(directory, "content", "raw.rdoc"));
            Assert.AreEqual(firstSource[(firstSource.IndexOf('\n') + 1)..], File.ReadAllText(Path.Combine(outputDirectory, "one.md")));
            Assert.AreEqual(secondSource[(secondSource.IndexOf('\n') + 1)..], File.ReadAllText(Path.Combine(outputDirectory, "two.txt")));
            Assert.AreEqual(2, Directory.GetFiles(outputDirectory).Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies project data overrides imports and local values for every top-level entry.
    /// </summary>
    [TestMethod]
    public void Run_BuildProjectData_OverridesImportedAndLocalValuesForEveryDocument()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "defaults.rdoc"),
                "imported: from-import\n---\nignored");
            File.WriteAllText(Path.Combine(directory, "content", "one.rdoc"),
                "%IMPORT:\n  - defaults.rdoc\nlocal: from-local\nnullable: value\nmap:\n  keep: old\n  replace: old\nCase: original\n---\n" +
                "{{ imported }}|{{ local }}|{{ added }}|[{{ nullable }}]|{{ map[\"replace\"] }}|{{ Case }}|{{ case }}");
            File.WriteAllText(Path.Combine(directory, "content", "two.rdoc"),
                "---\n{{ imported }}|{{ local }}|{{ added }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                data:
                  imported: project-import
                  local: project-local
                  added: project-added
                  nullable: null
                  map:
                    replace: new
                  case: lower
                documents:
                  - input: one.rdoc
                    output: one.md
                  - input: two.rdoc
                    output: two.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual("project-import|project-local|project-added|[]|new|original|lower",
                File.ReadAllText(Path.Combine(directory, "out", "one.md")));
            Assert.AreEqual("project-import|project-local|project-added",
                File.ReadAllText(Path.Combine(directory, "out", "two.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies nested mappings replace whole document values rather than merging their keys.
    /// </summary>
    [TestMethod]
    public void Run_BuildProjectData_ReplacesNestedMappingShallowly()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "one.rdoc"),
                "map:\n  keep: local\n---\n{{ map[\"keep\"] }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                data:
                  map:
                    replace: project
                documents:
                  - input: one.rdoc
                    output: one.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            Assert.IsFalse(File.Exists(Path.Combine(directory, "out", "one.md")));
            StringAssert.Contains(console.Error.ToString(), "keep");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies project data reaches includes only through explicit WITH mappings.
    /// </summary>
    [TestMethod]
    public void Run_BuildProjectData_OnlyExplicitlyMappedValuesReachIncludes()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "child.rdoc"),
                "title: child\n---\n[{{ title }}:{{ mapped }}]");
            File.WriteAllText(Path.Combine(directory, "content", "one.rdoc"),
                "---\n{{ title }} {% INCLUDE \"child.rdoc\" WITH title AS mapped %}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                data:
                  title: project
                documents:
                  - input: one.rdoc
                    output: one.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual("project [child:project]", File.ReadAllText(Path.Combine(directory, "out", "one.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies a render-stage failure publishes no project outputs.
    /// </summary>
    [TestMethod]
    public void Run_BuildRenderFailure_PublishesNoDocuments()
    {
        var directory = CreateTemporaryDirectory();
        var outputDirectory = Path.Combine(directory, "out");
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "one.rdoc"), "---\nRendered");
            File.WriteAllText(Path.Combine(directory, "content", "two.rdoc"), "---\n{{ missing }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                documents:
                  - input: one.rdoc
                    output: one.md
                  - input: two.rdoc
                    output: two.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Project render stage failed");
            StringAssert.Contains(console.Error.ToString(), "two.rdoc");
            StringAssert.Contains(console.Out.ToString(), "rendered document:");
            Assert.IsFalse(console.Out.ToString().Contains("published document:", StringComparison.Ordinal));
            Assert.IsFalse(Directory.Exists(outputDirectory));
            Assert.IsFalse(File.Exists(Path.Combine(outputDirectory, "two.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies declared outputs are overwritten on a project build.
    /// </summary>
    [TestMethod]
    public void Run_BuildExistingDestination_OverwritesDeclaredOutputs()
    {
        var directory = CreateTemporaryDirectory();
        var outputDirectory = Path.Combine(directory, "out");
        Directory.CreateDirectory(outputDirectory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "one.rdoc"), "---\nOne");
            File.WriteAllText(Path.Combine(directory, "content", "two.rdoc"), "---\nTwo");
            File.WriteAllText(Path.Combine(outputDirectory, "one.md"), "existing");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                documents:
                  - input: one.rdoc
                    output: one.md
                  - input: two.rdoc
                    output: two.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual("One", File.ReadAllText(Path.Combine(outputDirectory, "one.md")));
            Assert.AreEqual("Two", File.ReadAllText(Path.Combine(outputDirectory, "two.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies output-directory failures are reported without creating partial files.
    /// </summary>
    [TestMethod]
    public void Run_BuildOutputDirectoryIsFile_ReturnsFailureWithoutPublishing()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "content", "input.rdoc"), "---\nRendered");
            File.WriteAllText(Path.Combine(directory, "out"), "not a directory");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                sourceDirectory: content
                outputDirectory: out
                documents:
                  - input: input.rdoc
                    output: result.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Project load stage failed");
            Assert.AreEqual("not a directory", File.ReadAllText(Path.Combine(directory, "out")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Builds arguments for each supported CLI invocation form.
    /// </summary>
    private static string[] CreateArguments(string invocation, string input, string output) =>
        invocation switch
        {
            "positional" => ["render", input, output],
            "--output" => ["render", input, "--output", output],
            "--output=..." => ["render", input, $"--output={output}"],
            "-o" => ["render", input, "-o", output],
            "legacy" => [input, output],
            _ => throw new ArgumentOutOfRangeException(nameof(invocation))
        };

    /// <summary>
    /// Creates a unique temporary directory for CLI integration tests.
    /// </summary>
    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"RDocs-{Guid.NewGuid():N}");
        CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SiteGeneration", "content"), Path.Combine(directory, "content"));
        return directory;
    }

    /// <summary>
    /// Copies a directory tree into a test-owned temporary location.
    /// </summary>
    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        foreach (var childDirectory in Directory.GetDirectories(source))
        {
            CopyDirectory(
                childDirectory,
                Path.Combine(destination, Path.GetFileName(childDirectory)));
        }
    }

    /// <summary>
    /// Creates an application around a captured console.
    /// </summary>
    private static RDocApplication CreateApplication(MemoryConsole console) =>
        new(new CommandLineParser(), new DiagnosticPresenter(), console);
}
