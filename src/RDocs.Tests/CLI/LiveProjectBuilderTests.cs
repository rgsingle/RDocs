using RDocs.CLI;
using System.Diagnostics;

namespace RDocs.Tests.CLI;

/// <summary>Exercises continuous project reconciliation with real files and rendering.</summary>
[TestClass]
public sealed class LiveProjectBuilderTests
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-live-" + Guid.NewGuid().ToString("N"));
    private readonly MemoryConsole _console = new();
    private LiveProjectBuilder _builder = null!;

    /// <summary>Creates a project with two documents and a recursive asset tree.</summary>
    [TestInitialize]
    public void SetUp()
    {
        Directory.CreateDirectory(Path.Combine(_root, "content", "static"));
        File.WriteAllText(Path.Combine(_root, "project.yaml"),
            "sourceDirectory: content\noutputDirectory: output\ndocuments:\n" +
            "  - input: one.rdoc\n    output: one.html\n" +
            "  - input: two.rdoc\n    output: two.md\n" +
            "assets:\n  source: static\n  destination: assets\n");
        File.WriteAllText(Content("one.rdoc"), "---\n# First");
        File.WriteAllText(Content("two.rdoc"), "---\nSecond");
        File.WriteAllText(Content("static", "file.txt"), "asset");
        _builder = new LiveProjectBuilder(Path.Combine(_root, "project.yaml"), null, _console);
    }

    /// <summary>Removes the test project.</summary>
    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    /// <summary>Overwrites declared outputs while rebuilding only changed downstream documents and assets.</summary>
    [TestMethod]
    public void Reconcile_ChangesAndDeletion_UpdatesAffectedOutputs()
    {
        Directory.CreateDirectory(Path.Combine(_root, "output"));
        Directory.CreateDirectory(Output("assets"));
        File.WriteAllText(Output("one.html"), "old");
        File.WriteAllText(Output("assets", "file.txt"), "old asset");
        _builder.Reconcile();
        string original = File.ReadAllText(Output("one.html"));
        StringAssert.Contains(original, "<h1>First</h1>");
        Assert.AreEqual("asset", File.ReadAllText(Output("assets", "file.txt")));
        File.WriteAllText(Output("one.html"), "external edit");
        File.WriteAllText(Content("two.rdoc"), "---\nChanged");
        File.WriteAllText(Content("static", "file.txt"), "new asset");
        _builder.Reconcile();
        Assert.AreEqual("external edit", File.ReadAllText(Output("one.html")));
        Assert.AreEqual("Changed", File.ReadAllText(Output("two.md")));
        Assert.AreEqual("new asset", File.ReadAllText(Output("assets", "file.txt")));
        File.Delete(Content("static", "file.txt"));
        _builder.Reconcile();
        Assert.IsFalse(File.Exists(Output("assets", "file.txt")));
    }

    /// <summary>Retains the full menu when live rendering a single selected output.</summary>
    [TestMethod]
    public void Reconcile_NavigationChanges_RebuildsEachPageWithFullProjectContext()
    {
        string config = "sourceDirectory: content\noutputDirectory: output\nnavigation:\n  items:\n    - label: Other\n      page: nested/two.html\ndocuments:\n  - input: one.rdoc\n    output: one.html\n  - input: two.rdoc\n    output: nested/two.html\n    toc:\n      enabled: true\n";
        File.WriteAllText(Path.Combine(_root, "project.yaml"), config);
        File.WriteAllText(Content("two.rdoc"), "---\n# Second\n## Details");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "href=\"nested/two.html\"");
        StringAssert.Contains(File.ReadAllText(Output("nested", "two.html")), "href=\"#details\"");
        File.WriteAllText(Path.Combine(_root, "project.yaml"), config.Replace("label: Other", "label: Updated", StringComparison.Ordinal));
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Updated");
        StringAssert.Contains(File.ReadAllText(Output("nested", "two.html")), "Updated");
    }

    /// <summary>Replaces an owned asset file when its source becomes a directory.</summary>
    [TestMethod]
    public void Reconcile_AssetFileBecomesDirectory_UpdatesOutput()
    {
        _builder.Reconcile();
        File.Delete(Content("static", "file.txt"));
        Directory.CreateDirectory(Content("static", "file.txt"));
        File.WriteAllText(Content("static", "file.txt", "nested.txt"), "nested");

        _builder.Reconcile();

        Assert.AreEqual("nested", File.ReadAllText(Output("assets", "file.txt", "nested.txt")));
    }

    /// <summary>Preserves a modified asset blocking an asset-directory transition.</summary>
    [TestMethod]
    public void Reconcile_ModifiedAssetBlocksDirectory_PreservesUserFile()
    {
        _builder.Reconcile();
        File.WriteAllText(Output("assets", "file.txt"), "user edit");
        File.Delete(Content("static", "file.txt"));
        Directory.CreateDirectory(Content("static", "file.txt"));
        File.WriteAllText(Content("static", "file.txt", "nested.txt"), "nested");

        _builder.Reconcile();

        Assert.AreEqual("user edit", File.ReadAllText(Output("assets", "file.txt")));
        StringAssert.Contains(_console.Error.ToString(), "modified");
    }

    /// <summary>Replaces a session-created asset directory when its source becomes a file.</summary>
    [TestMethod]
    public void Reconcile_AssetDirectoryBecomesFile_UpdatesOutput()
    {
        Directory.CreateDirectory(Content("static", "group"));
        File.WriteAllText(Content("static", "group", "nested.txt"), "nested");
        _builder.Reconcile();
        File.Delete(Content("static", "group", "nested.txt"));
        Directory.Delete(Content("static", "group"));
        File.WriteAllText(Content("static", "group"), "replacement");

        _builder.Reconcile();

        Assert.AreEqual("replacement", File.ReadAllText(Output("assets", "group")));
    }

    /// <summary>Does not remove unrelated files when a former asset directory blocks a new file.</summary>
    [TestMethod]
    public void Reconcile_AssetDirectoryWithUserFile_PreservesDirectory()
    {
        Directory.CreateDirectory(Content("static", "group"));
        File.WriteAllText(Content("static", "group", "nested.txt"), "nested");
        _builder.Reconcile();
        File.WriteAllText(Output("assets", "group", "user.txt"), "keep");
        File.Delete(Content("static", "group", "nested.txt"));
        Directory.Delete(Content("static", "group"));
        File.WriteAllText(Content("static", "group"), "replacement");

        _builder.Reconcile();

        Assert.AreEqual("keep", File.ReadAllText(Output("assets", "group", "user.txt")));
        Assert.AreEqual("nested", File.ReadAllText(Output("assets", "group", "nested.txt")));
        StringAssert.Contains(_console.Error.ToString(), "not owned");
    }

    /// <summary>Tracks a shared transitive import and nested include without rebuilding unrelated outputs.</summary>
    [TestMethod]
    public void Reconcile_TransitiveDependencies_RebuildsDependentDocument()
    {
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"child.rdoc\" %}");
        File.WriteAllText(Content("child.rdoc"), "%IMPORT:\n  - shared.rdoc\n---\n{{ title }}");
        File.WriteAllText(Content("shared.rdoc"), "title: Before\n---\n");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Before");
        File.WriteAllText(Output("two.md"), "external edit");
        File.WriteAllText(Content("shared.rdoc"), "title: After\n---\n");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "After");
        Assert.AreEqual("external edit", File.ReadAllText(Output("two.md")));
    }

    /// <summary>Rebuilds all outputs sharing an import outside the source directory.</summary>
    [TestMethod]
    public void Reconcile_SharedExternalImport_RebuildsBothOutputs()
    {
        string shared = Path.Combine(_root, "shared.rdoc");
        File.WriteAllText(shared, "title: Before\n---\n");
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"child.rdoc\" %}");
        File.WriteAllText(Content("child.rdoc"), "%IMPORT:\n  - ../shared.rdoc\n---\n{{ title }}");
        File.WriteAllText(Content("two.rdoc"), "%IMPORT:\n  - ../shared.rdoc\n---\n{{ title }}");
        _builder.Reconcile();

        File.WriteAllText(shared, "title: After\n---\n");
        _builder.Reconcile();

        StringAssert.Contains(File.ReadAllText(Output("one.html")), "After");
        Assert.AreEqual("After", File.ReadAllText(Output("two.md")));
    }

    /// <summary>Recovers when a renamed dependency is restored and mirrors an asset rename.</summary>
    [TestMethod]
    public void Reconcile_Renames_RebuildsAndRemovesOwnedOldAsset()
    {
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"child.rdoc\" %}");
        File.WriteAllText(Content("child.rdoc"), "---\nchild");
        _builder.Reconcile();
        File.Move(Content("child.rdoc"), Content("renamed.rdoc"));
        File.Move(Content("static", "file.txt"), Content("static", "renamed.txt"));
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Build error");
        Assert.IsFalse(File.Exists(Output("assets", "file.txt")));
        Assert.AreEqual("asset", File.ReadAllText(Output("assets", "renamed.txt")));

        File.Move(Content("renamed.rdoc"), Content("child.rdoc"));
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "child");
    }

    /// <summary>Retains old dependencies after failure without repeatedly rebuilding for an already observed edit.</summary>
    [TestMethod]
    public void Reconcile_FailedDependencyChange_DoesNotSpinOnOldInputs()
    {
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"child.rdoc\" %}");
        File.WriteAllText(Content("child.rdoc"), "---\nchild");
        _builder.Reconcile();
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"missing.rdoc\" %}");
        File.WriteAllText(Content("child.rdoc"), "---\nchanged");
        _builder.Reconcile();
        string errors = _console.Error.ToString();
        _builder.Reconcile();
        Assert.AreEqual(errors, _console.Error.ToString());
    }

    /// <summary>Publishes an escaped HTML error and replaces it on recovery; raw failures retain their output.</summary>
    [TestMethod]
    public void Reconcile_RenderFailures_WritesSafeHtmlAndRecovers()
    {
        _builder.Reconcile();
        string previousHtml = File.ReadAllText(Output("one.html"));
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"a&b.rdoc\" %}");
        File.WriteAllText(Content("two.rdoc"), "---\n{{ missing }}");
        _builder.Reconcile();
        string error = File.ReadAllText(Output("one.html"));
        Assert.AreNotEqual(previousHtml, error);
        StringAssert.Contains(error, "Build error");
        StringAssert.Contains(error, "a&amp;b.rdoc");
        Assert.AreEqual("Second", File.ReadAllText(Output("two.md")));
        File.WriteAllText(Content("a&b.rdoc"), "---\nRecovered");
        File.WriteAllText(Content("two.rdoc"), "---\nRecovered raw");
        _builder.Reconcile();
        string recovered = File.ReadAllText(Output("one.html"));
        StringAssert.Contains(recovered, "Recovered");
        Assert.IsFalse(recovered.Contains("Build error", StringComparison.Ordinal));
        Assert.AreEqual("Recovered raw", File.ReadAllText(Output("two.md")));
    }

    /// <summary>Replaces a prior nested HTML output on initial failure and restores that same destination.</summary>
    [TestMethod]
    public void Reconcile_InitialHtmlFailure_ReplacesPriorOutputAtDeclaredPath()
    {
        string configurationPath = Path.Combine(_root, "project.yaml");
        File.WriteAllText(configurationPath, File.ReadAllText(configurationPath)
            .Replace("output: one.html", "output: nested/one.html"));
        Directory.CreateDirectory(Output("nested"));
        File.WriteAllText(Output("nested", "one.html"), "stale output");
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"missing.rdoc\" %}");

        _builder.Reconcile();

        StringAssert.Contains(File.ReadAllText(Output("nested", "one.html")), "missing.rdoc");
        Assert.IsFalse(File.Exists(Output("one.html")));
        File.WriteAllText(Content("missing.rdoc"), "---\nRecovered");
        _builder.Reconcile();
        string result = File.ReadAllText(Output("nested", "one.html"));
        StringAssert.Contains(result, "Recovered");
        Assert.IsFalse(result.Contains("Build error", StringComparison.Ordinal));
    }

    /// <summary>Reports a blocked error-page destination and retries without requiring an input change.</summary>
    [TestMethod]
    public async Task Reconcile_ErrorPageWriteFailure_ReportsAndRetries()
    {
        Directory.CreateDirectory(Output("one.html"));
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"missing.rdoc\" %}");
        _builder.Reconcile();
        StringAssert.Contains(_console.Error.ToString(), "Could not publish error page");

        Directory.Delete(Output("one.html"));
        await WaitFor(() =>
        {
            _builder.Reconcile();
            return File.Exists(Output("one.html"));
        });
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "missing.rdoc");
        File.WriteAllText(Content("missing.rdoc"), "---\nRecovered");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Recovered");
    }

    /// <summary>Recovers when a declared source is initially missing.</summary>
    [TestMethod]
    public void Reconcile_MissingSource_PublishesErrorAndRecovers()
    {
        File.Delete(Content("one.rdoc"));
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Build error");
        File.WriteAllText(Content("one.rdoc"), "---\n# Restored");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Restored");
    }

    /// <summary>Recovers when the project file is absent at startup.</summary>
    [TestMethod]
    public void Reconcile_MissingProject_RecoversWhenCreated()
    {
        string path = Path.Combine(_root, "project.yaml");
        string project = File.ReadAllText(path);
        File.Delete(path);
        _builder.Reconcile();
        StringAssert.Contains(_console.Error.ToString(), "Project load failed");
        File.WriteAllText(path, project);
        _builder.Reconcile();
        Assert.IsTrue(File.Exists(Output("one.html")));
        StringAssert.Contains(_console.Out.ToString(), "Project load recovered");
    }

    /// <summary>Applies the requested newline format to generated documents and error pages.</summary>
    [TestMethod]
    public void Reconcile_LineEndings_NormalizesDocumentAndErrorPage()
    {
        _builder = new LiveProjectBuilder(Path.Combine(_root, "project.yaml"), LineEndingMode.CrLf, _console);
        File.WriteAllText(Content("two.rdoc"), "---\nFirst\nSecond");
        _builder.Reconcile();
        Assert.AreEqual("First\r\nSecond", File.ReadAllText(Output("two.md")));
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"missing.rdoc\" %}");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Build error");
    }

    /// <summary>Preserves modified obsolete files and unknown pre-existing files.</summary>
    [TestMethod]
    public void Reconcile_ObsoleteOutputs_DoesNotDeleteModifiedOrUnknownFiles()
    {
        _builder.Reconcile();
        File.WriteAllText(Output("assets", "file.txt"), "user edit");
        File.WriteAllText(Output("assets", "unknown.txt"), "keep");
        File.Delete(Content("static", "file.txt"));
        _builder.Reconcile();
        Assert.AreEqual("user edit", File.ReadAllText(Output("assets", "file.txt")));
        Assert.AreEqual("keep", File.ReadAllText(Output("assets", "unknown.txt")));
        StringAssert.Contains(_console.Error.ToString(), "modified after publication");
    }

    /// <summary>Reloads configuration and preserves outputs from a previous output root.</summary>
    [TestMethod]
    public void Reconcile_ConfigChanges_RebuildsAtNewRootAndRecoversInvalidConfig()
    {
        _builder.Reconcile();
        string configuration = File.ReadAllText(Path.Combine(_root, "project.yaml"));
        File.WriteAllText(Path.Combine(_root, "project.yaml"), "not valid: [");
        _builder.Reconcile();
        Assert.IsTrue(File.Exists(Output("one.html")));
        File.WriteAllText(Path.Combine(_root, "project.yaml"), configuration.Replace("outputDirectory: output", "outputDirectory: newer"));
        _builder.Reconcile();
        Assert.IsTrue(File.Exists(Path.Combine(_root, "newer", "one.html")));
        Assert.IsTrue(File.Exists(Output("one.html")));
    }

    /// <summary>Rebuilds HTML when an override appears or disappears without republishing raw output.</summary>
    [TestMethod]
    public void Reconcile_OverrideChanges_RebuildsHtmlOnly()
    {
        string configuration = File.ReadAllText(Path.Combine(_root, "project.yaml"));
        File.WriteAllText(Path.Combine(_root, "project.yaml"), configuration + "templateDirectory: templates\n");
        Directory.CreateDirectory(Path.Combine(_root, "templates"));
        _builder.Reconcile();
        File.WriteAllText(Output("two.md"), "external edit");
        string template = Path.Combine(_root, "templates", "page.html");
        File.WriteAllText(template, "<html><title>{{title}}</title><body>Custom {{body}}</body></html>");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "Custom");
        Assert.AreEqual("external edit", File.ReadAllText(Output("two.md")));
        File.Delete(template);
        _builder.Reconcile();
        Assert.IsFalse(File.ReadAllText(Output("one.html")).Contains("Custom", StringComparison.Ordinal));
    }

    /// <summary>Rejects document dependencies inside output instead of creating a feedback loop.</summary>
    [TestMethod]
    public void Reconcile_OutputDependency_ReportsAnErrorPage()
    {
        Directory.CreateDirectory(Path.Combine(_root, "output"));
        File.WriteAllText(Output("dependency.rdoc"), "---\ncontent");
        File.WriteAllText(Content("one.rdoc"), "---\n{% INCLUDE \"../output/dependency.rdoc\" %}");
        _builder.Reconcile();
        StringAssert.Contains(File.ReadAllText(Output("one.html")), "inside the output directory");
    }

    /// <summary>Runs until cancellation and notices edits made while it is active.</summary>
    [TestMethod]
    public async Task Run_ContinuouslyBuildsAndStops()
    {
        using var cancellation = new CancellationTokenSource();
        var task = Task.Run(() => _builder.Run(cancellation.Token));
        try
        {
            await WaitFor(() => File.Exists(Output("two.md")));
            File.WriteAllText(Content("two.rdoc"), "---\nLive update");
            await WaitFor(() => File.ReadAllText(Output("two.md")) == "Live update");
        }
        finally
        {
            cancellation.Cancel();
            await task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    /// <summary>Starts the real CLI and verifies that it remains alive and rebuilds after an edit.</summary>
    [TestMethod]
    public async Task Cli_BuildLive_RemainsRunningAndRebuilds()
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(RDocApplication).Assembly.Location);
        start.ArgumentList.Add("build-live");
        start.ArgumentList.Add(Path.Combine(_root, "project.yaml"));
        using var process = Process.Start(start)!;
        try
        {
            await WaitFor(() => process.HasExited || File.Exists(Output("two.md")));
            if (process.HasExited)
                Assert.Fail("CLI exited before the initial build: " + await process.StandardError.ReadToEndAsync());
            File.WriteAllText(Content("two.rdoc"), "---\nCLI update");
            await WaitFor(() => process.HasExited || File.ReadAllText(Output("two.md")) == "CLI update");
            Assert.IsFalse(process.HasExited);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
            await process.WaitForExitAsync();
        }
    }

    /// <summary>Waits for an observable result with a bounded timeout.</summary>
    private static async Task WaitFor(Func<bool> predicate)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        while (!predicate())
        {
            if (DateTime.UtcNow >= until)
                Assert.Fail("Timed out waiting for live output.");
            await Task.Delay(50);
        }
    }

    /// <summary>Resolves a path in the test source tree.</summary>
    private string Content(params string[] parts) => Path.Combine([_root, "content", .. parts]);
    /// <summary>Resolves a path in the test output tree.</summary>
    private string Output(params string[] parts) => Path.Combine([_root, "output", .. parts]);
}
