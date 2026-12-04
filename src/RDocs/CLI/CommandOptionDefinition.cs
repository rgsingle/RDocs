using System;

namespace RDocs.CLI;

/// <summary>
/// Describes one reusable long or short command-line option.
/// </summary>
public sealed class CommandOptionDefinition
{
    /// <summary>
    /// Initializes a validated option definition.
    /// </summary>
    public CommandOptionDefinition(
        string name,
        string description,
        bool acceptsValue,
        string? shortName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (name.Length < 3 || !name.StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Option names must use a long '--name' form.",
                nameof(name));
        }

        if (shortName is not null &&
            (shortName.Length != 2 || !shortName.StartsWith("-", StringComparison.Ordinal)))
        {
            throw new ArgumentException(
                "Short option names must use a '-x' form.",
                nameof(shortName));
        }

        Name = name;
        Description = description;
        AcceptsValue = acceptsValue;
        ShortName = shortName;
    }

    /// <summary>
    /// Gets the canonical long option name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the optional short option name.
    /// </summary>
    public string? ShortName { get; }

    /// <summary>
    /// Gets the option help text.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets whether the option requires a following or inline value.
    /// </summary>
    public bool AcceptsValue { get; }

    /// <summary>
    /// Determines whether a token names this option.
    /// </summary>
    public bool Matches(string token) =>
        string.Equals(token, Name, StringComparison.Ordinal) ||
        string.Equals(token, ShortName, StringComparison.Ordinal);
}
