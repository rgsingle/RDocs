using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RDocs.Core.Parsing;

/// <summary>
/// Provides the common location and type contract for parsed template sections.
/// </summary>
public abstract class TemplateSection
{
    /// <summary>
    /// Gets the section's location in the original RDocs source.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes a located template section.
    /// </summary>
    protected TemplateSection(SourceLocation location)
    {
        Location = location;
    }
}

/// <summary>
/// Represents literal text emitted without template processing.
/// </summary>
public sealed class RawTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the literal section content.
    /// </summary>
    public string Content { get; }

    /// <summary>
    /// Initializes a raw template section.
    /// </summary>
    public RawTemplateSection(string content, SourceLocation location)
        : base(location)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }
}

/// <summary>
/// Represents an expression whose value is emitted at render time.
/// </summary>
public sealed class ExpressionTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the expression text.
    /// </summary>
    public string Expression { get; }

    /// <summary>
    /// Initializes an expression template section.
    /// </summary>
    public ExpressionTemplateSection(string expression, SourceLocation location)
        : base(location)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
    }
}

/// <summary>
/// Identifies a parsed template statement.
/// </summary>
public enum TemplateStatementKind
{
    If,
    For,
    ForEach,
    Include,
    Define,
    Call
}

/// <summary>
/// Represents a parsed control-flow, include, or component statement.
/// </summary>
public sealed class StatementTemplateSection : TemplateSection
{
    /// <summary>
    /// Gets the statement kind.
    /// </summary>
    public TemplateStatementKind Kind { get; }

    /// <summary>
    /// Gets the expression evaluated by a conditional, loop, or include.
    /// </summary>
    public string? Expression { get; }

    /// <summary>
    /// Gets the variables introduced by a loop.
    /// </summary>
    public IReadOnlyList<string> Variables { get; }

    /// <summary>
    /// Gets the optional loop index variable.
    /// </summary>
    public string? IndexVariable { get; }

    /// <summary>
    /// Gets the referenced include path or definition name.
    /// </summary>
    public string? Reference { get; }

    /// <summary>
    /// Gets optional context mappings for an include or component call.
    /// </summary>
    public IReadOnlyList<TemplateMapping> Mappings { get; }

    /// <summary>
    /// Gets the statement's primary nested program.
    /// </summary>
    public IReadOnlyList<TemplateSection> Body { get; }

    /// <summary>
    /// Gets the ordered alternative branches for a conditional statement.
    /// </summary>
    public IReadOnlyList<TemplateBranch> AlternativeBranches { get; }

    /// <summary>
    /// Initializes a parsed statement template section.
    /// </summary>
    public StatementTemplateSection(
        TemplateStatementKind kind,
        SourceLocation location,
        string? expression = null,
        IReadOnlyList<string>? variables = null,
        string? indexVariable = null,
        string? reference = null,
        IReadOnlyList<TemplateMapping>? mappings = null,
        IReadOnlyList<TemplateSection>? body = null,
        IReadOnlyList<TemplateBranch>? alternativeBranches = null)
        : base(location)
    {
        Kind = kind;
        Expression = expression;
        Variables = new ReadOnlyCollection<string>(variables is null ? [] : new List<string>(variables));
        IndexVariable = indexVariable;
        Reference = reference;
        Mappings = new ReadOnlyCollection<TemplateMapping>(mappings is null ? [] : new List<TemplateMapping>(mappings));
        Body = new ReadOnlyCollection<TemplateSection>(body is null ? [] : new List<TemplateSection>(body));
        AlternativeBranches = new ReadOnlyCollection<TemplateBranch>(
            alternativeBranches is null ? [] : new List<TemplateBranch>(alternativeBranches));
    }
}

/// <summary>
/// Represents one conditional alternative and its nested body.
/// </summary>
public sealed class TemplateBranch
{
    /// <summary>
    /// Gets the branch expression, or <see langword="null"/> for an else branch.
    /// </summary>
    public string? Expression { get; }

    /// <summary>
    /// Gets the branch body.
    /// </summary>
    public IReadOnlyList<TemplateSection> Body { get; }

    /// <summary>
    /// Gets the branch statement location.
    /// </summary>
    public SourceLocation Location { get; }

    /// <summary>
    /// Initializes a conditional branch.
    /// </summary>
    public TemplateBranch(
        string? expression,
        IReadOnlyList<TemplateSection> body,
        SourceLocation location)
    {
        Expression = expression;
        Body = new ReadOnlyCollection<TemplateSection>(new List<TemplateSection>(body));
        Location = location;
    }
}

/// <summary>
/// Represents a source-to-target mapping used by include and call statements.
/// </summary>
public sealed class TemplateMapping
{
    /// <summary>
    /// Gets the source expression.
    /// </summary>
    public string SourceExpression { get; }

    /// <summary>
    /// Gets the target variable name.
    /// </summary>
    public string TargetName { get; }

    /// <summary>
    /// Initializes a template context mapping.
    /// </summary>
    public TemplateMapping(string sourceExpression, string targetName)
    {
        SourceExpression = sourceExpression;
        TargetName = targetName;
    }
}

/// <summary>
/// Represents an ordered parsed template and its locally declared components.
/// </summary>
public sealed class TemplateProgram
{
    /// <summary>
    /// Gets template sections in source order.
    /// </summary>
    public IReadOnlyList<TemplateSection> Sections { get; }

    /// <summary>
    /// Gets definitions declared by this or an imported document.
    /// </summary>
    public IReadOnlyDictionary<string, StatementTemplateSection> Definitions { get; }

    /// <summary>
    /// Initializes a parsed template program.
    /// </summary>
    public TemplateProgram(
        IReadOnlyList<TemplateSection> sections,
        IReadOnlyDictionary<string, StatementTemplateSection>? definitions = null)
    {
        ArgumentNullException.ThrowIfNull(sections);

        Sections = new ReadOnlyCollection<TemplateSection>(new List<TemplateSection>(sections));
        Definitions = new ReadOnlyDictionary<string, StatementTemplateSection>(
            new Dictionary<string, StatementTemplateSection>(
                definitions ?? new Dictionary<string, StatementTemplateSection>(),
                StringComparer.Ordinal));
    }
}
