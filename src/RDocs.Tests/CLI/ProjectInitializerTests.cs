using RDocs.CLI;
using RDocs.Core.Projects;

namespace RDocs.Tests.CLI;

/// <summary>Exercises non-destructive initialization of runnable projects.</summary>
[TestClass]
public sealed class ProjectInitializerTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-init-test-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates an isolated parent directory.</summary>
    [TestInitialize]
    public void SetUp() => Directory.CreateDirectory(_root);

    /// <summary>Removes the isolated test directory.</summary>
    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    /// <summary>Creates and builds the complete example in a new or empty directory.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Init_NewOrEmptyDirectory_CreatesRunnableProject(bool existing)
    {
        string target = Path.Combine(_root, "project");
        if (existing)
            Directory.CreateDirectory(target);
        var console = new MemoryConsole();
        var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
        Assert.AreEqual(0, application.Run(["init", target]), console.Error.ToString());
        string source = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs.Core", "Rendering", "HTML", "Templates");
        string templates = Path.Combine(target, "html-templates");
        var expected = Directory.GetFiles(source, "*.html").Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var actual = Directory.GetFiles(templates).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        CollectionAssert.AreEqual(expected, actual);
        CollectionAssert.Contains(actual, "procedure-title.html");
        CollectionAssert.Contains(actual, "procedure-step-title.html");
        CollectionAssert.Contains(actual, "procedure-next.html");
        foreach (string? name in expected)
            CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(source, name!)), File.ReadAllBytes(Path.Combine(templates, name!)));
        string css = Path.Combine(target, "assets", "style.css");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(source, "style.css")), File.ReadAllBytes(css));
        string script = Path.Combine(target, "assets", "rdocs.js");
        CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(source, "rdocs.js")), File.ReadAllBytes(script));
        using (var project = RDocProject.Load(Path.Combine(target, "project.yaml")))
        {
            Assert.AreEqual(templates, project.TemplateDirectory);
            Assert.AreEqual(Path.Combine(target, "assets"), project.Assets!.SourceDirectory);
            Assert.AreEqual(Path.Combine(target, "output", "assets"), project.Assets.DestinationDirectory);
        }
        Assert.IsFalse(File.Exists(Path.Combine(templates, "style.css")));
        Assert.IsFalse(File.Exists(Path.Combine(templates, "rdocs.js")));
        string procedureTemplate = Path.Combine(target, "content", "_includes", "procedure.rdoc");
        Assert.IsTrue(File.Exists(procedureTemplate));
        StringAssert.Contains(File.ReadAllText(procedureTemplate), "ProcedureTemplate.ValidateMap");
        File.AppendAllText(css, "\nbody { color: rebeccapurple; }\n");
        File.AppendAllText(Path.Combine(target, "content", "index.rdoc"),
            "\n:::procedure Setup\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure\n");
        File.WriteAllBytes(Path.Combine(target, "assets", "user.bin"), [0xff, 0x00, 0x61]);
        string projectPath = Path.Combine(target, "project.yaml");
        File.WriteAllText(projectPath, File.ReadAllText(projectPath).Replace("    output: index.html\n",
            "    output: index.html\n  - input: index.rdoc\n    output: guide/index.html\n"));
        Assert.AreEqual(0, application.Run(["build", Path.Combine(target, "project.yaml")]), console.Error.ToString());
        StringAssert.Contains(File.ReadAllText(Path.Combine(target, "output", "index.html")), "<h1>Welcome</h1>");
        StringAssert.Contains(File.ReadAllText(Path.Combine(target, "output", "index.html")), "href=\"assets/style.css\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(target, "output", "guide", "index.html")), "href=\"../assets/style.css\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(target, "output", "index.html")), "src=\"assets/rdocs.js\"");
        StringAssert.Contains(File.ReadAllText(Path.Combine(target, "output", "guide", "index.html")), "src=\"../assets/rdocs.js\"");
        string nestedHtml = File.ReadAllText(Path.Combine(target, "output", "guide", "index.html"));
        StringAssert.Contains(nestedHtml, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Next</button>");
        Assert.IsFalse(nestedHtml.Contains("onclick=", StringComparison.OrdinalIgnoreCase));
        CollectionAssert.AreEqual(File.ReadAllBytes(css), File.ReadAllBytes(Path.Combine(target, "output", "assets", "style.css")));
        CollectionAssert.AreEqual(File.ReadAllBytes(script), File.ReadAllBytes(Path.Combine(target, "output", "assets", "rdocs.js")));
        CollectionAssert.AreEqual(new byte[] { 0xff, 0x00, 0x61 }, File.ReadAllBytes(Path.Combine(target, "output", "assets", "user.bin")));
        Assert.IsFalse(File.ReadAllText(Path.Combine(target, "output", "index.html")).Contains("<style>", StringComparison.Ordinal));
    }

    /// <summary>Rejects occupied targets and missing parents without changing their contents.</summary>
    [TestMethod]
    public void Init_InvalidTargets_PreservesExistingContent()
    {
        string target = Path.Combine(_root, "project");
        Directory.CreateDirectory(target);
        string existing = Path.Combine(target, "keep.txt");
        File.WriteAllText(existing, "keep");
        var console = new MemoryConsole();
        var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
        Assert.AreEqual((int)ExitCode.ProcessingFailure, application.Run(["init", target]));
        StringAssert.Contains(console.Error.ToString(), "not empty");
        Assert.AreEqual("keep", File.ReadAllText(existing));
        Assert.AreEqual(1, Directory.GetFileSystemEntries(target).Length);
        string file = Path.Combine(_root, "existing");
        File.WriteAllText(file, "preserve");
        Assert.AreEqual((int)ExitCode.ProcessingFailure, application.Run(["init", file]));
        Assert.AreEqual("preserve", File.ReadAllText(file));
        Assert.AreEqual((int)ExitCode.ProcessingFailure, application.Run(["init", Path.Combine(_root, "missing", "project")]));
        Assert.IsFalse(Directory.Exists(Path.Combine(_root, "missing")));
    }

    /// <summary>Preserves concurrent content and reports partial publication into an existing directory.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Init_ConcurrentFile_PreservesItAndReportsPartialProject(bool conflictingDirectory)
    {
        string target = Path.Combine(_root, "project");
        Directory.CreateDirectory(target);
        string concurrent = conflictingDirectory
            ? Path.Combine(target, "content", "new-user-file.txt")
            : Path.Combine(target, "new-user-file.txt");
        var exception = Assert.ThrowsExactly<IOException>(() => ProjectInitializer.Create(target, name =>
        {
            if (name == "project.yaml")
            {
                if (conflictingDirectory)
                    Directory.CreateDirectory(Path.GetDirectoryName(concurrent)!);
                File.WriteAllText(concurrent, "user content");
            }
        }));
        StringAssert.Contains(exception.Message, "changed during initialization");
        Assert.AreEqual(target, exception.Data["RDocs.InitPartialTarget"]);
        Assert.AreEqual("user content", File.ReadAllText(concurrent));
        Assert.IsTrue(File.Exists(Path.Combine(target, "project.yaml")));
        Assert.IsFalse(Directory.Exists(Path.Combine(target, "html-templates")));
        Assert.IsFalse(Directory.Exists(Path.Combine(target, "assets")));
        Assert.AreEqual(0, Directory.GetDirectories(_root, ".rdocs-init-*").Length);
    }

    /// <summary>Validates command arguments and both command help routes.</summary>
    [TestMethod]
    public void Init_Parser_ValidatesArgumentsAndHelp()
    {
        var parser = new CommandLineParser();
        Assert.IsFalse(parser.Parse(["init"]).IsSuccess);
        Assert.IsFalse(parser.Parse(["init", "one", "two"]).IsSuccess);
        Assert.IsFalse(parser.Parse(["init", "--help", "one"]).IsSuccess);
        Assert.AreEqual(CommandKind.Init, parser.Parse(["init", "project"]).Command!.Kind);
        Assert.AreEqual("init", parser.Parse(["init", "--help"]).Command!.HelpTarget);
        Assert.AreEqual("init", parser.Parse(["help", "init"]).Command!.HelpTarget);
    }
}
