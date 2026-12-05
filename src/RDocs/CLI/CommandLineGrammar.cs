using System;
using System.Linq;

namespace RDocs.CLI
{
    /// <summary>
    /// Defines the supported RDocs command and subcommand hierarchy.
    /// </summary>
    public sealed class CommandLineGrammar
    {
        private static readonly CommandOptionDefinition _helpOption =
            new("--help", "Show command help.", false, "-h");

        /// <summary>
        /// Gets the root command.
        /// </summary>
        public CommandDefinition Root { get; }

        /// <summary>
        /// Gets the document rendering command.
        /// </summary>
        public CommandDefinition Render { get; }

        /// <summary>
        /// Gets the batch build command.
        /// </summary>
        public CommandDefinition Build { get; }

        /// <summary>
        /// Gets the static site generation command.
        /// </summary>
        public CommandDefinition Generate { get; }

        /// <summary>
        /// Gets the help command.
        /// </summary>
        public CommandDefinition Help { get; }

        /// <summary>
        /// Initializes the root command hierarchy.
        /// </summary>
        public CommandLineGrammar()
        {
            Render = new CommandDefinition(
                "render",
                "Render an RDoc document to an output path.",
                "render",
                [
                    new("input", "Input .rdoc document path.", true),
                    new("output", "Output path.", false)
                ],
                [
                    _helpOption,
                    new(
                        "--output",
                        "Write generated output to this path instead of the positional output argument.",
                        true,
                        "-o")
                ]);

            Build = new CommandDefinition(
                "build",
                "Render the documents declared in a project file.",
                "build",
                [new("project-file", "YAML project file path.", true)],
                [_helpOption]);

            Generate = new CommandDefinition(
                "generate",
                "Generate a static HTML site from a manifest.",
                "generate",
                [
                    new("manifest", "Site manifest YAML path.", true),
                    new("source-directory", "Document source directory.", true),
                    new("template-directory", "HTML template directory.", true),
                    new("output-directory", "Site output directory.", true)
                ],
                [_helpOption]);

            Help = new CommandDefinition(
                "help",
                "Show help for the CLI or one command.",
                "help",
                [new("command", "Command to describe.", false)],
                [_helpOption]);

            Root = new CommandDefinition(
                "rdocs",
                "RDocs command-line application.",
                "RDocs",
                options: [_helpOption],
                subcommands: [Render, Build, Generate, Help]);
        }

        /// <summary>
        /// Finds a command directly beneath the root.
        /// </summary>
        public CommandDefinition? FindRootCommand(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return Root;
            }

            return Root.Subcommands.FirstOrDefault(command =>
                string.Equals(command.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
