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
        private static readonly CommandOptionDefinition _lineEndingsOption =
            new("--line-endings", "Normalize generated documents to lf or crlf.", true);
        private static readonly CommandOptionDefinition _cleanOption =
            new("--clean", "Delete the output directory before building.", false);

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

        /// <summary>Gets the continuous project build command.</summary>
        public CommandDefinition BuildLive { get; }

        /// <summary>Gets the project initialization command.</summary>
        public CommandDefinition Init { get; }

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
                        "-o"),
                    new("--templates", "HTML template override directory; missing files use the built-in kit.", true),
                    _lineEndingsOption
                ]);

            Build = new CommandDefinition(
                "build",
                "Render the documents declared in a project file.",
                "build",
                [new("project-file", "YAML project file path.", true)],
                [_helpOption, _lineEndingsOption, _cleanOption]);

            BuildLive = new CommandDefinition(
                "build-live",
                "Build a project and rebuild its outputs when inputs change.",
                "build-live",
                [new("project-file", "YAML project file path.", true)],
                [_helpOption, _lineEndingsOption, _cleanOption]);

            Init = new CommandDefinition(
                "init",
                "Create a runnable example project.",
                "init",
                [new("directory", "New or empty project directory.", true)],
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
                subcommands: [Render, Build, BuildLive, Init, Help]);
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
