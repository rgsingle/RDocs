using RDocs.CLI;

namespace RDocs.Tests.CLI;

/// <summary>
/// Verifies application routing, diagnostics, and exit codes.
/// </summary>
[TestClass]
public sealed class RDocApplicationTests
{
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
                    Environment.NewLine,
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
                File.ReadAllText(output));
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
            File.WriteAllText(Path.Combine(directory, "one.rdoc"), "name: One\n---\n# {{ name }}");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"), "---\nPlain text");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                outputDirectory: rendered
                documents:
                  - input: one.rdoc
                    output: one.md
                  - input: two.rdoc
                    output: two.txt
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual("# One", File.ReadAllText(Path.Combine(outputDirectory, "one.md")));
            Assert.AreEqual("Plain text", File.ReadAllText(Path.Combine(outputDirectory, "two.txt")));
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
            File.WriteAllText(Path.Combine(directory, "defaults.rdoc"),
                "imported: from-import\n---\nignored");
            File.WriteAllText(Path.Combine(directory, "one.rdoc"),
                "%IMPORT:\n  - defaults.rdoc\nlocal: from-local\nnullable: value\nmap:\n  keep: old\n  replace: old\nCase: original\n---\n" +
                "{{ imported }}|{{ local }}|{{ added }}|[{{ nullable }}]|{{ map[\"replace\"] }}|{{ Case }}|{{ case }}");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"),
                "---\n{{ imported }}|{{ local }}|{{ added }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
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
            File.WriteAllText(Path.Combine(directory, "one.rdoc"),
                "map:\n  keep: local\n---\n{{ map[\"keep\"] }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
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
            Assert.IsFalse(Directory.Exists(Path.Combine(directory, "out")));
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
            File.WriteAllText(Path.Combine(directory, "child.rdoc"),
                "title: child\n---\n[{{ title }}:{{ mapped }}]");
            File.WriteAllText(Path.Combine(directory, "one.rdoc"),
                "---\n{{ title }} {% INCLUDE \"child.rdoc\" WITH title AS mapped %}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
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
    /// Verifies the checked-in batch project renders its included quick-start example.
    /// </summary>
    [TestMethod]
    public void Run_DocumentedBuildProject_RendersQuickStartExample()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var exampleSource = Path.Combine(AppContext.BaseDirectory, "examples");
            CopyDirectory(exampleSource, directory);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "build-project.yaml")]);

            Assert.AreEqual((int)ExitCode.Success, exitCode, console.Error.ToString());
            Assert.AreEqual(
                string.Join(
                    Environment.NewLine,
                    "# Batch Project Notes",
                    "",
                    "Simple source. Structured documents.",
                    "",
                    "Status: published.",
                    "",
                    "- Step 1",
                    "- Step 2",
                    "- Step 3",
                    "",
                    "*Generated with RDocs: Batch Project Notes*",
                    ""),
                File.ReadAllText(Path.Combine(directory, "output", "quick-start.md")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies invalid entries, paths, and destinations fail before output creation.
    /// </summary>
    [TestMethod]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - input: one.rdoc
            output: same.md
          - input: two.rdoc
            output: same.md
        """,
        "duplicates destination")]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - input: one.rdoc
            output: ../escape.md
        """,
        "must be a file name")]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - input: missing.rdoc
            output: missing.md
        """,
        "does not exist")]
    [DataRow(
        """
        outputDirectory: out
        documents: []
        """,
        "must be a YAML sequence")]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - input: one.rdoc
            output: one.md
            target: site
        """,
        "unsupported property")]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - output: one.md
        """,
        "documents[0].input must be a non-empty string")]
    [DataRow(
        """
        outputDirectory: out
        documents:
          - input: one.txt
            output: one.md
        """,
        "must use the .rdoc extension")]
    [DataRow(
        """
        documents:
          - input: one.rdoc
            output: one.md
        """,
        "project.outputDirectory must be a non-empty string")]
    [DataRow(
        """
        outputDirectory: out
        data: null
        documents:
          - input: one.rdoc
            output: one.md
        """,
        "Project property 'data' must be a YAML mapping")]
    [DataRow(
        """
        outputDirectory: out
        data:
          - value
        documents:
          - input: one.rdoc
            output: one.md
        """,
        "Project property 'data' must be a YAML mapping")]
    [DataRow("outputDirectory: out\ndocuments:\n - input: one.rdoc\n  output: one.md", "Unable to load build project")]
    public void Run_BuildInvalidProject_ReturnsFailureWithoutOutput(
        string projectYaml,
        string expectedDiagnostic)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "one.rdoc"), "---\nOne");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"), "---\nTwo");
            var projectPath = Path.Combine(directory, "project.yaml");
            File.WriteAllText(projectPath, projectYaml);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(["build", projectPath]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), expectedDiagnostic);
            Assert.IsFalse(Directory.Exists(Path.Combine(directory, "out")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies a render failure prevents all project outputs from being published.
    /// </summary>
    [TestMethod]
    public void Run_BuildRenderFailure_DoesNotPublishEarlierDocuments()
    {
        var directory = CreateTemporaryDirectory();
        var outputDirectory = Path.Combine(directory, "out");
        try
        {
            File.WriteAllText(Path.Combine(directory, "one.rdoc"), "---\nRendered");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"), "---\n{{ missing }}");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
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
            StringAssert.Contains(console.Error.ToString(), "two.rdoc");
            Assert.IsFalse(Directory.Exists(outputDirectory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies existing outputs are preserved and prevent publication of other files.
    /// </summary>
    [TestMethod]
    public void Run_BuildExistingDestination_PreservesFilesAndPublishesNothingElse()
    {
        var directory = CreateTemporaryDirectory();
        var outputDirectory = Path.Combine(directory, "out");
        Directory.CreateDirectory(outputDirectory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "one.rdoc"), "---\nOne");
            File.WriteAllText(Path.Combine(directory, "two.rdoc"), "---\nTwo");
            File.WriteAllText(Path.Combine(outputDirectory, "one.md"), "existing");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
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
            StringAssert.Contains(console.Error.ToString(), "already exists");
            Assert.AreEqual("existing", File.ReadAllText(Path.Combine(outputDirectory, "one.md")));
            Assert.IsFalse(File.Exists(Path.Combine(outputDirectory, "two.md")));
            Assert.AreEqual(1, Directory.GetFiles(outputDirectory).Length);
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
            File.WriteAllText(Path.Combine(directory, "input.rdoc"), "---\nRendered");
            File.WriteAllText(Path.Combine(directory, "out"), "not a directory");
            File.WriteAllText(Path.Combine(directory, "project.yaml"),
                """
                outputDirectory: out
                documents:
                  - input: input.rdoc
                    output: result.md
                """);
            var console = new MemoryConsole();

            var exitCode = CreateApplication(console).Run(
                ["build", Path.Combine(directory, "project.yaml")]);

            Assert.AreEqual((int)ExitCode.ProcessingFailure, exitCode);
            StringAssert.Contains(console.Error.ToString(), "Unable to publish build outputs");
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
    private static string[] CreateArguments(
        string invocation,
        string input,
        string output) =>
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
        Directory.CreateDirectory(directory);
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
