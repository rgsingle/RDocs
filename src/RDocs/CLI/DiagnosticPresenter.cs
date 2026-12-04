using System;
using System.Linq;

namespace RDocs.CLI;

/// <summary>
/// Presents command-aware help, usage, and processing diagnostics.
/// </summary>
public sealed class DiagnosticPresenter
{
    private readonly CommandLineGrammar _grammar;

    /// <summary>
    /// Initializes a presenter for the standard command hierarchy.
    /// </summary>
    public DiagnosticPresenter()
        : this(new CommandLineGrammar())
    {
    }

    /// <summary>
    /// Initializes a presenter with a replaceable command grammar.
    /// </summary>
    public DiagnosticPresenter(CommandLineGrammar grammar)
    {
        _grammar = grammar ?? throw new ArgumentNullException(nameof(grammar));
    }

    /// <summary>
    /// Writes usage for a selected command to standard output.
    /// </summary>
    public void WriteUsage(IConsole console, string? commandName = null)
    {
        ArgumentNullException.ThrowIfNull(console);
        console.Out.WriteLine(GetUsageLine(commandName));
    }

    /// <summary>
    /// Writes command-aware help to standard output.
    /// </summary>
    public void WriteHelp(IConsole console, string? commandName = null)
    {
        ArgumentNullException.ThrowIfNull(console);

        var command = GetCommand(commandName);
        console.Out.WriteLine(GetUsageLine(commandName));
        console.Out.WriteLine();
        console.Out.WriteLine(command.Description);

        if (command.Subcommands.Count > 0)
        {
            console.Out.WriteLine();
            console.Out.WriteLine("Commands:");
            foreach (var subcommand in command.Subcommands)
            {
                console.Out.WriteLine(
                    $"  {subcommand.Name,-10}{subcommand.Description}");
            }
        }

        if (command.Arguments.Count > 0)
        {
            console.Out.WriteLine();
            console.Out.WriteLine("Arguments:");
            foreach (var argument in command.Arguments)
            {
                var displayName = argument.Required
                    ? $"<{argument.Name}>"
                    : $"[{argument.Name}]";
                console.Out.WriteLine(
                    $"  {displayName,-22}{argument.Description}");
            }
        }

        if (command.Options.Count > 0)
        {
            console.Out.WriteLine();
            console.Out.WriteLine("Options:");
            foreach (var option in command.Options)
            {
                var names = option.ShortName is null
                    ? option.Name
                    : $"{option.ShortName}, {option.Name}";
                if (option.AcceptsValue)
                {
                    names += " <value>";
                }

                console.Out.WriteLine($"  {names,-22}{option.Description}");
            }
        }

        if (command == _grammar.Root)
        {
            console.Out.WriteLine();
            console.Out.WriteLine("Compatibility usage:");
            console.Out.WriteLine("  RDocs <input.rdoc> <output>");
        }
    }

    /// <summary>
    /// Writes a command-line error followed by command-specific usage.
    /// </summary>
    public void WriteUsageError(
        IConsole console,
        string message,
        string? commandName = null)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        console.Error.WriteLine($"Error: {message}");
        console.Error.WriteLine(GetUsageLine(commandName));
    }

    /// <summary>
    /// Writes a loading or rendering failure to standard error.
    /// </summary>
    public void WriteProcessingError(IConsole console, string message)
    {
        ArgumentNullException.ThrowIfNull(console);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        console.Error.WriteLine($"Error: {message}");
    }

    /// <summary>
    /// Resolves a command name to a defined command.
    /// </summary>
    private CommandDefinition GetCommand(string? commandName) =>
        _grammar.FindRootCommand(commandName) ??
        throw new ArgumentOutOfRangeException(
            nameof(commandName),
            commandName,
            "Unknown command.");

    /// <summary>
    /// Builds one deterministic usage line for a command.
    /// </summary>
    private string GetUsageLine(string? commandName)
    {
        var command = GetCommand(commandName);
        if (command == _grammar.Root)
        {
            return "Usage: RDocs <command> [arguments] [options]";
        }

        var argumentText = string.Concat(
            command.Arguments.Select(argument =>
                argument.Required
                    ? $" <{argument.Name}>"
                    : $" [{argument.Name}]"));
        return $"Usage: RDocs {command.Name}{argumentText} [options]";
    }
}
