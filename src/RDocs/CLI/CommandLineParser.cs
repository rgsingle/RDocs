using System;
using System.Collections.Generic;
using System.IO;

namespace RDocs.CLI
{
    /// <summary>
    /// Dispatches root commands and composes reusable option and argument parsers.
    /// </summary>
    public sealed class CommandLineParser
    {
        private readonly CommandLineGrammar _grammar;
        private readonly CommandOptionParser _optionParser;
        private readonly CommandArgumentParser _argumentParser;

        /// <summary>
        /// Initializes a parser with the standard RDocs command hierarchy.
        /// </summary>
        public CommandLineParser()
            : this(
                new CommandLineGrammar(),
                new CommandOptionParser(),
                new CommandArgumentParser())
        {
        }

        /// <summary>
        /// Initializes a parser with replaceable command grammar components.
        /// </summary>
        public CommandLineParser(
            CommandLineGrammar grammar,
            CommandOptionParser optionParser,
            CommandArgumentParser argumentParser
        )
        {
            _grammar = grammar ?? throw new ArgumentNullException(nameof(grammar));
            _optionParser = optionParser ?? throw new ArgumentNullException(nameof(optionParser));
            _argumentParser = argumentParser ?? throw new ArgumentNullException(nameof(argumentParser));
        }

        /// <summary>
        /// Parses a root help command, named subcommand, or compatible positional invocation.
        /// </summary>
        public CommandLineParseResult Parse(IReadOnlyList<string> args)
        {
            ArgumentNullException.ThrowIfNull(args);

            if (args.Count == 0)
            {
                return CommandLineParseResult.Failure("A command is required.");
            }

            if (args[0].StartsWith("-", StringComparison.Ordinal))
            {
                return ParseRootOption(args);
            }

            var command = _grammar.Root.FindSubcommand(args[0]);
            if (command is not null)
            {
                return ParseSubcommand(command, args);
            }

            if (string.Equals(args[0], "generate", StringComparison.OrdinalIgnoreCase))
                return CommandLineParseResult.Failure($"Unknown command '{args[0]}'.");

            if (args.Count >= 2 ||
                string.Equals(
                    Path.GetExtension(args[0]),
                    ".rdoc",
                    StringComparison.OrdinalIgnoreCase))
            {
                return ParseRender(args, 0);
            }

            return CommandLineParseResult.Failure(
                $"Unknown command '{args[0]}'.");
        }

        /// <summary>
        /// Parses an option supplied directly to the root command.
        /// </summary>
        private CommandLineParseResult ParseRootOption(IReadOnlyList<string> args)
        {
            var options = _optionParser.Parse(_grammar.Root, args);
            if (!options.IsSuccess)
            {
                return CommandLineParseResult.Failure(options.Error!);
            }

            if (!options.HelpRequested)
            {
                return CommandLineParseResult.Failure("A command is required.");
            }

            if (options.PositionalArguments.Count > 0 ||
                options.Values.Count > 1)
            {
                return CommandLineParseResult.Failure(
                    "Help options cannot be combined with other arguments or options.");
            }

            return CommandLineParseResult.Success(CliCommand.Help());
        }

        /// <summary>
        /// Dispatches a recognized direct child command.
        /// </summary>
        private CommandLineParseResult ParseSubcommand(CommandDefinition command, IReadOnlyList<string> args) =>
            command.Name switch
            {
                "render" => ParseRender(args, 1),
                "build" => ParseBuild(args, _grammar.Build, false),
                "build-live" => ParseBuild(args, _grammar.BuildLive, true),
                "init" => ParseInit(args),
                "help" => ParseHelp(args),
                _ => CommandLineParseResult.Failure(
                    $"Unknown command '{command.Name}'.")
            };

        /// <summary>Parses the target directory for project initialization.</summary>
        private CommandLineParseResult ParseInit(IReadOnlyList<string> args)
        {
            var options = _optionParser.Parse(_grammar.Init, args, 1);
            if (!options.IsSuccess)
                return CommandLineParseResult.Failure(options.Error!, _grammar.Init.Name);
            if (options.HelpRequested)
            {
                if (options.PositionalArguments.Count > 0 || options.Values.Count > 1)
                    return CommandLineParseResult.Failure(
                        "Help options cannot be combined with other arguments or options.", _grammar.Init.Name);
                return CommandLineParseResult.Success(CliCommand.Help(_grammar.Init.Name));
            }
            var arguments = _argumentParser.Parse(_grammar.Init, options.PositionalArguments);
            if (!arguments.IsSuccess)
                return CommandLineParseResult.Failure(arguments.Error!, _grammar.Init.Name);
            return CommandLineParseResult.Success(CliCommand.Init(arguments.Values["directory"]));
        }

        /// <summary>
        /// Parses the project-file argument for a batch build.
        /// </summary>
        private CommandLineParseResult ParseBuild(IReadOnlyList<string> args, CommandDefinition definition, bool live)
        {
            var options = _optionParser.Parse(definition, args, 1);
            if (!options.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    options.Error!,
                    definition.Name);
            }

            if (options.HelpRequested)
            {
                if (options.PositionalArguments.Count > 0 ||
                    options.Values.Count > 1)
                {
                    return CommandLineParseResult.Failure(
                        "Help options cannot be combined with other arguments or options.",
                        definition.Name);
                }

                return CommandLineParseResult.Success(
                    CliCommand.Help(definition.Name));
            }

            var arguments = _argumentParser.Parse(
                definition,
                options.PositionalArguments);
            if (!arguments.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    arguments.Error!,
                    definition.Name);
            }

            if (!TryParseLineEndings(options.Values.GetValueOrDefault("--line-endings"), out var lineEndings))
                return CommandLineParseResult.Failure("Option '--line-endings' must be 'lf' or 'crlf'.", definition.Name);
            bool clean = options.Values.ContainsKey("--clean");
            return CommandLineParseResult.Success(
                live ? CliCommand.BuildLive(arguments.Values["project-file"], lineEndings, clean)
                     : CliCommand.Build(arguments.Values["project-file"], lineEndings, clean));
        }

        /// <summary>
        /// Parses render command arguments and output options.
        /// </summary>
        private CommandLineParseResult ParseRender(IReadOnlyList<string> args, int startIndex)
        {
            var options = _optionParser.Parse(_grammar.Render, args, startIndex);
            if (!options.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    options.Error!,
                    _grammar.Render.Name);
            }

            if (options.HelpRequested)
            {
                if (options.PositionalArguments.Count > 0 ||
                    options.Values.Count > 1)
                {
                    return CommandLineParseResult.Failure(
                        "Help options cannot be combined with other arguments or options.",
                        _grammar.Render.Name);
                }

                return CommandLineParseResult.Success(
                    CliCommand.Help(_grammar.Render.Name));
            }

            var arguments = _argumentParser.Parse(
                _grammar.Render,
                options.PositionalArguments);
            if (!arguments.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    arguments.Error!,
                    _grammar.Render.Name);
            }

            var inputPath = arguments.Values["input"];
            var positionalOutput = arguments.Values.GetValueOrDefault("output");
            var optionOutput = options.Values.GetValueOrDefault("--output");
            if (positionalOutput is not null && optionOutput is not null)
            {
                return CommandLineParseResult.Failure(
                    "The output path cannot be supplied both positionally and with '--output'.",
                    _grammar.Render.Name);
            }

            var outputPath = positionalOutput ?? optionOutput;
            if (outputPath is null)
            {
                return CommandLineParseResult.Failure(
                    "Missing required argument '<output>' or option '--output'.",
                    _grammar.Render.Name);
            }

            if (!string.Equals(
                    Path.GetExtension(inputPath),
                    ".rdoc",
                    StringComparison.OrdinalIgnoreCase))
            {
                return CommandLineParseResult.Failure(
                    $"Input path '{inputPath}' must use the .rdoc extension.",
                    _grammar.Render.Name);
            }

            var templateDirectory = options.Values.GetValueOrDefault("--templates");
            if (!TryParseLineEndings(options.Values.GetValueOrDefault("--line-endings"), out var lineEndings))
                return CommandLineParseResult.Failure("Option '--line-endings' must be 'lf' or 'crlf'.", _grammar.Render.Name);
            return CommandLineParseResult.Success(
                CliCommand.Render(inputPath, outputPath, templateDirectory, lineEndings));
        }

        /// <summary>Parses an optional output line-ending selection.</summary>
        private static bool TryParseLineEndings(string? value, out LineEndingMode? mode)
        {
            mode = null;
            if (value is null)
                return true;
            if (string.Equals(value, "lf", StringComparison.OrdinalIgnoreCase))
                mode = LineEndingMode.Lf;
            else if (string.Equals(value, "crlf", StringComparison.OrdinalIgnoreCase))
                mode = LineEndingMode.CrLf;
            else
                return false;
            return true;
        }

        /// <summary>
        /// Parses the help command and optional target subcommand.
        /// </summary>
        private CommandLineParseResult ParseHelp(IReadOnlyList<string> args)
        {
            var options = _optionParser.Parse(_grammar.Help, args, 1);
            if (!options.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    options.Error!,
                    _grammar.Help.Name);
            }

            var arguments = _argumentParser.Parse(
                _grammar.Help,
                options.PositionalArguments);
            if (!arguments.IsSuccess)
            {
                return CommandLineParseResult.Failure(
                    arguments.Error!,
                    _grammar.Help.Name);
            }

            if (options.HelpRequested &&
                (arguments.Values.Count > 0 || options.Values.Count > 1))
            {
                return CommandLineParseResult.Failure(
                    "Help options cannot be combined with other arguments or options.",
                    _grammar.Help.Name);
            }

            var target = arguments.Values.GetValueOrDefault("command");
            if (target is not null && _grammar.FindRootCommand(target) is null)
            {
                return CommandLineParseResult.Failure(
                    $"Unknown command '{target}'.",
                    _grammar.Help.Name);
            }

            return CommandLineParseResult.Success(CliCommand.Help(target));
        }
    }
}
