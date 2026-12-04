using System;

namespace RDocs.CLI;

/// <summary>
/// Describes one reusable positional command argument.
/// </summary>
public sealed class CommandArgumentDefinition
{
    /// <summary>
    /// Initializes a validated positional argument definition.
    /// </summary>
    public CommandArgumentDefinition(
        string name,
        string description,
        bool required)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Name = name;
        Description = description;
        Required = required;
    }

    /// <summary>
    /// Gets the argument name shown in usage text.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the argument help text.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets whether the argument must be supplied.
    /// </summary>
    public bool Required { get; }
}
