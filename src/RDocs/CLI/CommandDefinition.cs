using System;
using System.Collections.Generic;
using System.Linq;

namespace RDocs.CLI;

/// <summary>
/// Describes a command and its arguments, options, and nested subcommands.
/// </summary>
public sealed class CommandDefinition
{
    /// <summary>
    /// Initializes an immutable command definition.
    /// </summary>
    public CommandDefinition(
        string name,
        string description,
        string? usageName = null,
        IReadOnlyList<CommandArgumentDefinition>? arguments = null,
        IReadOnlyList<CommandOptionDefinition>? options = null,
        IReadOnlyList<CommandDefinition>? subcommands = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Name = name;
        UsageName = usageName ?? name;
        Description = description;
        Arguments = arguments ?? [];
        Options = options ?? [];
        Subcommands = subcommands ?? [];
    }

    /// <summary>
    /// Gets the command token.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the command name shown in usage output.
    /// </summary>
    public string UsageName { get; }

    /// <summary>
    /// Gets the command description.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the ordered positional arguments.
    /// </summary>
    public IReadOnlyList<CommandArgumentDefinition> Arguments { get; }

    /// <summary>
    /// Gets the supported options.
    /// </summary>
    public IReadOnlyList<CommandOptionDefinition> Options { get; }

    /// <summary>
    /// Gets the direct child commands.
    /// </summary>
    public IReadOnlyList<CommandDefinition> Subcommands { get; }

    /// <summary>
    /// Finds a direct subcommand by its token.
    /// </summary>
    public CommandDefinition? FindSubcommand(string name) =>
        Subcommands.FirstOrDefault(command =>
            string.Equals(command.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Finds a supported option by long or short name.
    /// </summary>
    public CommandOptionDefinition? FindOption(string name) =>
        Options.FirstOrDefault(option => option.Matches(name));
}
