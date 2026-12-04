using System;
using System.Collections.Generic;

namespace RDocs.CLI;

/// <summary>
/// Parses reusable long, short, inline-value, and value-taking options.
/// </summary>
public sealed class CommandOptionParser
{
    /// <summary>
    /// Parses options while preserving non-option tokens as positional arguments.
    /// </summary>
    public CommandOptionParseResult Parse(
        CommandDefinition command,
        IReadOnlyList<string> arguments,
        int startIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentOutOfRangeException.ThrowIfNegative(startIndex);

        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        var positional = new List<string>();
        var helpRequested = false;
        var optionsEnded = false;

        for (var index = startIndex; index < arguments.Count; index++)
        {
            var token = arguments[index];
            if (string.IsNullOrWhiteSpace(token))
            {
                return CommandOptionParseResult.Failure(
                    $"Argument {index + 1} must have a value.");
            }

            if (!optionsEnded && token == "--")
            {
                optionsEnded = true;
                continue;
            }

            if (optionsEnded || !token.StartsWith("-", StringComparison.Ordinal))
            {
                positional.Add(token);
                continue;
            }

            var equalsIndex = token.IndexOf('=', StringComparison.Ordinal);
            var optionName = equalsIndex >= 0 ? token[..equalsIndex] : token;
            var inlineValue = equalsIndex >= 0 ? token[(equalsIndex + 1)..] : null;
            var option = command.FindOption(optionName);
            if (option is null)
            {
                return CommandOptionParseResult.Failure(
                    $"Unknown option '{token}'.");
            }

            if (values.ContainsKey(option.Name))
            {
                return CommandOptionParseResult.Failure(
                    $"Option '{option.Name}' may only be specified once.");
            }

            if (!option.AcceptsValue)
            {
                if (inlineValue is not null)
                {
                    return CommandOptionParseResult.Failure(
                        $"Option '{option.Name}' does not accept a value.");
                }

                values.Add(option.Name, null);
                helpRequested |= option.Name == "--help";
                continue;
            }

            var value = inlineValue;
            if (value is null)
            {
                if (index + 1 >= arguments.Count ||
                    arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    return CommandOptionParseResult.Failure(
                        $"Option '{option.Name}' requires a value.");
                }

                value = arguments[++index];
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                return CommandOptionParseResult.Failure(
                    $"Option '{option.Name}' requires a value.");
            }

            values.Add(option.Name, value);
        }

        return CommandOptionParseResult.Success(
            helpRequested,
            values,
            positional);
    }
}
