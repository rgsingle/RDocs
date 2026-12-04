using System;
using System.Collections.Generic;

namespace RDocs.CLI;

/// <summary>
/// Maps positional tokens to reusable command argument definitions.
/// </summary>
public sealed class CommandArgumentParser
{
    /// <summary>
    /// Parses positional arguments in the order declared by a command.
    /// </summary>
    public CommandArgumentParseResult Parse(
        CommandDefinition command,
        IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(arguments);

        if (arguments.Count > command.Arguments.Count)
        {
            return CommandArgumentParseResult.Failure(
                $"Unexpected argument '{arguments[command.Arguments.Count]}'.");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < command.Arguments.Count; index++)
        {
            var definition = command.Arguments[index];
            if (index < arguments.Count)
            {
                values.Add(definition.Name, arguments[index]);
                continue;
            }

            if (definition.Required)
            {
                return CommandArgumentParseResult.Failure(
                    $"Missing required argument '<{definition.Name}>'.");
            }
        }

        return CommandArgumentParseResult.Success(values);
    }
}
