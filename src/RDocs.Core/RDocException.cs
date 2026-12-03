using System;

namespace RDocs.Core;

/// <summary>
/// Base exception for RDocs document, template, and rendering failures.
/// </summary>
public abstract class RDocException : Exception
{
    protected RDocException(string message, SourceLocation? location = null)
        : base(FormatMessage(message, location))
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Location = location;
    }

    protected RDocException(string message, SourceLocation? location, Exception innerException)
        : base(FormatMessage(message, location), innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(innerException);
        Location = location;
    }

    public SourceLocation? Location { get; }

    private static string FormatMessage(string message, SourceLocation? location) =>
        location.HasValue ? $"{location.Value}: {message}" : message;
}

/// <summary>
/// Indicates invalid YAML or invalid document structure.
/// </summary>
public sealed class DocumentParseException : RDocException
{
    public DocumentParseException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    public DocumentParseException(string message, SourceLocation? location, Exception innerException)
        : base(message, location, innerException)
    {
    }
}

/// <summary>
/// Indicates invalid template syntax.
/// </summary>
public sealed class TemplateParseException : RDocException
{
    public TemplateParseException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    public TemplateParseException(string message, SourceLocation? location, Exception innerException)
        : base(message, location, innerException)
    {
    }
}

/// <summary>
/// Indicates a failure while evaluating or rendering a template.
/// </summary>
public sealed class TemplateRenderException : RDocException
{
    public TemplateRenderException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    public TemplateRenderException(string message, SourceLocation? location, Exception innerException)
        : base(message, location, innerException)
    {
    }
}

/// <summary>
/// Indicates a failure to resolve an imported or included document/component.
/// </summary>
public sealed class TemplateReferenceException : RDocException
{
    public TemplateReferenceException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    public TemplateReferenceException(string message, SourceLocation? location, Exception innerException)
        : base(message, location, innerException)
    {
    }
}
