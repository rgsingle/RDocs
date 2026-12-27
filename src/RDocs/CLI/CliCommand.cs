using System;

namespace RDocs.CLI
{
    /// <summary>
    /// Describes a successfully parsed command-line operation.
    /// </summary>
    public sealed record CliCommand
    {
        /// <summary>
        /// Gets the operation represented by the command.
        /// </summary>
        public CommandKind Kind { get; }

        /// <summary>
        /// Gets the source document path for render.
        /// </summary>
        public string? InputPath { get; }

        /// <summary>
        /// Gets the destination path for render.
        /// </summary>
        public string? OutputPath { get; }

        /// <summary>
        /// Gets the command whose help should be displayed.
        /// </summary>
        public string? HelpTarget { get; }

        /// <summary>
        /// Gets the build project file path.
        /// </summary>
        public string? ProjectFilePath { get; }

        /// <summary>
        /// Gets the template directory for an HTML render.
        /// </summary>
        public string? TemplateDirectory { get; }

        /// <summary>Gets the target directory for project initialization.</summary>
        public string? ProjectDirectory { get; }

        /// <summary>Gets the optional line-ending format for generated documents.</summary>
        public LineEndingMode? LineEndings { get; }

        /// <summary>Gets whether the output directory should be cleaned before building.</summary>
        public bool Clean { get; }

        /// <summary>
        /// Initializes a command whose valid state is provided by a factory method.
        /// </summary>
        private CliCommand(CommandKind kind, string? inputPath, string? outputPath, string? helpTarget, 
            string? projectFilePath, string? templateDirectory = null, string? projectDirectory = null,
            LineEndingMode? lineEndings = null, bool clean = false)
        {
            Kind = kind;
            InputPath = inputPath;
            OutputPath = outputPath;
            HelpTarget = helpTarget;
            ProjectFilePath = projectFilePath;
            TemplateDirectory = templateDirectory;
            ProjectDirectory = projectDirectory;
            LineEndings = lineEndings;
            Clean = clean;
        }

        /// <summary>
        /// Creates a command that displays help.
        /// </summary>
        public static CliCommand Help(string? target = null) =>
            new(CommandKind.Help, null, null, target, null);

        /// <summary>
        /// Creates a command that renders an input document to an output path.
        /// </summary>
        public static CliCommand Render(string inputPath, string outputPath, string? templateDirectory = null)
            => Render(inputPath, outputPath, templateDirectory, null);

        /// <summary>Creates a render command with an optional line-ending format.</summary>
        public static CliCommand Render(string inputPath, string outputPath, string? templateDirectory, LineEndingMode? lineEndings)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            if (lineEndings is not null and not LineEndingMode.Lf and not LineEndingMode.CrLf)
                throw new ArgumentOutOfRangeException(nameof(lineEndings));
            return new(CommandKind.Render, inputPath, outputPath, null, null, templateDirectory, lineEndings: lineEndings);
        }

        /// <summary>
        /// Creates a command that builds the documents in a project file.
        /// </summary>
        public static CliCommand Build(string projectFilePath)
            => Build(projectFilePath, null, false);

        /// <summary>Creates a build command with an optional line-ending format.</summary>
        public static CliCommand Build(string projectFilePath, LineEndingMode? lineEndings, bool clean = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);
            if (lineEndings is not null and not LineEndingMode.Lf and not LineEndingMode.CrLf)
                throw new ArgumentOutOfRangeException(nameof(lineEndings));

            return new(CommandKind.Build, null, null, null, projectFilePath, lineEndings: lineEndings, clean: clean);
        }

        /// <summary>Creates a continuous project build command.</summary>
        public static CliCommand BuildLive(string projectFilePath, LineEndingMode? lineEndings = null, bool clean = false)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);
            if (lineEndings is not null and not LineEndingMode.Lf and not LineEndingMode.CrLf)
                throw new ArgumentOutOfRangeException(nameof(lineEndings));
            return new(CommandKind.BuildLive, null, null, null, projectFilePath, lineEndings: lineEndings, clean: clean);
        }

        /// <summary>Creates a command that initializes a project directory.</summary>
        public static CliCommand Init(string projectDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
            return new(CommandKind.Init, null, null, null, null, projectDirectory: projectDirectory);
        }

    }
}
