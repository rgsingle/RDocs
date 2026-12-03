using System;

namespace RDocs.Core;

/// <summary>
/// Base exception for RDocs document, template, and rendering failures. Diagnostics use one-based line and column locations and preserve the original exception as an inner exception when available.
/// </summary>
public abstract class RDocException : Exception
{
    /// <summary>
    /// Gets the location value.
    /// </summary>
    public SourceLocation? Location { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RDocException"/> class or structure.
    /// </summary>
    protected RDocException(string message, SourceLocation? location = null)
        : base(FormatMessage(message, location))
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Location = location;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RDocException"/> class or structure.
    /// </summary>
    protected RDocException(string message, SourceLocation? location, Exception innerException)
        : base(FormatMessage(message, location), innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(innerException);
        Location = location;
    }

    /// <summary>
    /// Performs the format message operation.
    /// </summary>
    private static string FormatMessage(string message, SourceLocation? location) =>
        location.HasValue ? $"{location.Value}: {message}" : message;
}

/// <summary>
/// Indicates invalid YAML or invalid document structure.
/// </summary>
public sealed class DocumentParseException : RDocException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentParseException"/> class or structure.
    /// </summary>
    public DocumentParseException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentParseException"/> class or structure.
    /// </summary>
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
    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateParseException"/> class or structure.
    /// </summary>
    public TemplateParseException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateParseException"/> class or structure.
    /// </summary>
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
    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateRenderException"/> class or structure.
    /// </summary>
    public TemplateRenderException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateRenderException"/> class or structure.
    /// </summary>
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
    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateReferenceException"/> class or structure.
    /// </summary>
    public TemplateReferenceException(string message, SourceLocation? location = null)
        : base(message, location)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateReferenceException"/> class or structure.
    /// </summary>
    public TemplateReferenceException(string message, SourceLocation? location, Exception innerException)
        : base(message, location, innerException)
    {
    }
}
