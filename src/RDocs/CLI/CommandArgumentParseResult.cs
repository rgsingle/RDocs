using System;
using System.Collections.Generic;

namespace RDocs.CLI;

/// <summary>
/// Contains named positional command arguments or an arity error.
/// </summary>
public sealed record CommandArgumentParseResult
{
    /// <summary>
    /// Initializes an argument parse result.
    /// </summary>
    private CommandArgumentParseResult(
        IReadOnlyDictionary<string, string> values,
        string? error)
    {
        Values = values;
        Error = error;
    }

    /// <summary>
    /// Gets parsed values by positional argument name.
    /// </summary>
    public IReadOnlyDictionary<string, string> Values { get; }

    /// <summary>
    /// Gets the positional argument error.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// Gets whether positional parsing succeeded.
    /// </summary>
    public bool IsSuccess => Error is null;

    /// <summary>
    /// Creates a successful argument parse result.
    /// </summary>
    public static CommandArgumentParseResult Success(
        IReadOnlyDictionary<string, string> values) => new(values, null);

    /// <summary>
    /// Creates a failed argument parse result.
    /// </summary>
    public static CommandArgumentParseResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        return new(new Dictionary<string, string>(), error);
    }
}
