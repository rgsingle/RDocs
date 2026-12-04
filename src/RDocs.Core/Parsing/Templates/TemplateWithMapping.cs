using System;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Stores one immutable located WITH source and target.
/// </summary>
public sealed class TemplateWithMapping
{
    /// <summary>
    /// Initializes a mapping from an expression to a target name.
    /// </summary>
    public TemplateWithMapping(
        TemplateExpressionReference source,
        string target)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        Target = target;
    }

    /// <summary>
    /// Gets the located source expression.
    /// </summary>
    public TemplateExpressionReference Source { get; }

    /// <summary>
    /// Gets the case-sensitive target identifier.
    /// </summary>
    public string Target { get; }
}
