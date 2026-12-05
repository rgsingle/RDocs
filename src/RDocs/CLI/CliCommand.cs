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
        /// Gets the source document path for render or source directory for generate.
        /// </summary>
        public string? InputPath { get; }

        /// <summary>
        /// Gets the destination path for render or output directory for generate.
        /// </summary>
        public string? OutputPath { get; }

        /// <summary>
        /// Gets the command whose help should be displayed.
        /// </summary>
        public string? HelpTarget { get; }

        /// <summary>
        /// Gets the build project file or site manifest path.
        /// </summary>
        public string? ProjectFilePath { get; }

        /// <summary>
        /// Gets the template directory for a generate command.
        /// </summary>
        public string? TemplateDirectory { get; }

        /// <summary>
        /// Initializes a command whose valid state is provided by a factory method.
        /// </summary>
        private CliCommand(CommandKind kind, string? inputPath, string? outputPath, string? helpTarget, string? projectFilePath, string? templateDirectory = null)
        {
            Kind = kind;
            InputPath = inputPath;
            OutputPath = outputPath;
            HelpTarget = helpTarget;
            ProjectFilePath = projectFilePath;
            TemplateDirectory = templateDirectory;
        }

        /// <summary>
        /// Creates a command that displays help.
        /// </summary>
        public static CliCommand Help(string? target = null) =>
            new(CommandKind.Help, null, null, target, null);

        /// <summary>
        /// Creates a command that renders an input document to an output path.
        /// </summary>
        public static CliCommand Render(string inputPath, string outputPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            return new(CommandKind.Render, inputPath, outputPath, null, null);
        }

        /// <summary>
        /// Creates a command that builds the documents in a project file.
        /// </summary>
        public static CliCommand Build(string projectFilePath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(projectFilePath);

            return new(CommandKind.Build, null, null, null, projectFilePath);
        }

        /// <summary>
        /// Creates a command that generates a site from four explicit paths.
        /// </summary>
        public static CliCommand Generate(string manifest, string sourceDirectory, string templateDirectory, string outputDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(manifest);
            ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(templateDirectory);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
            return new(CommandKind.Generate, sourceDirectory, outputDirectory, null, manifest, templateDirectory);
        }
    }
}
