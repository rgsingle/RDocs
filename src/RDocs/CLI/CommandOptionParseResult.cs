using System;
using System.Collections.Generic;

namespace RDocs.CLI;

/// <summary>
/// Contains reusable option values and residual positional arguments.
/// </summary>
public sealed record CommandOptionParseResult
{
    /// <summary>
    /// Initializes an option parse result.
    /// </summary>
    private CommandOptionParseResult(
        bool helpRequested,
        IReadOnlyDictionary<string, string?> values,
        IReadOnlyList<string> positionalArguments,
        string? error)
    {
        HelpRequested = helpRequested;
        Values = values;
        PositionalArguments = positionalArguments;
        Error = error;
    }

    /// <summary>
    /// Gets whether a help option was supplied.
    /// </summary>
    public bool HelpRequested { get; }

    /// <summary>
    /// Gets parsed values by canonical long option name.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Values { get; }

    /// <summary>
    /// Gets non-option argument tokens for the argument parser.
    /// </summary>
    public IReadOnlyList<string> PositionalArguments { get; }

    /// <summary>
    /// Gets an option parsing error.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// Gets whether option parsing succeeded.
    /// </summary>
    public bool IsSuccess => Error is null;

    /// <summary>
    /// Creates a successful option parse result.
    /// </summary>
    public static CommandOptionParseResult Success(
        bool helpRequested,
        IReadOnlyDictionary<string, string?> values,
        IReadOnlyList<string> positionalArguments) =>
        new(helpRequested, values, positionalArguments, null);

    /// <summary>
    /// Creates a failed option parse result.
    /// </summary>
    public static CommandOptionParseResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new(false, new Dictionary<string, string?>(), [], error);
    }
}
