using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace RDocs.Core.Parsing.Templates;

/// <summary>
/// Represents a FOREACH statement with optional index and destructuring.
/// </summary>
public sealed class ForeachStatementTemplateSection : StatementTemplateSection
{
    /// <summary>
    /// Initializes a FOREACH statement without validating its operands.
    /// </summary>
    internal ForeachStatementTemplateSection(
        RDocTemplate template,
        string content,
        int significantStart,
        string keyword
    )
        : base(template, content, significantStart, keyword) { }

    /// <summary>
    /// Gets ordered element or destructuring binding names.
    /// </summary>
    public IReadOnlyList<string> Bindings
    {
        get
        {
            var parts = TemplateStatementSyntax.ParseLoopBindings(Content, Keyword);
            if (parts is null)
                throw new TemplateParseException("FOREACH requires '<bindings> IN <source>'.", KeywordLocation);
            var names = parts.Value.Bindings.Select(value => value.Name).ToList();
            if (names.Count == 0 || names.Any(name => !TemplateStatementSyntax.IsIdentifier(name)))
                throw new TemplateParseException("FOREACH requires valid comma-separated binding names.", KeywordLocation);
            return new ReadOnlyCollection<string>(names);
        }
    }

    /// <summary>
    /// Gets the enumerable source expression.
    /// </summary>
    public TemplateExpressionReference Source =>
        ExpressionReferences.Count == 1
            ? ExpressionReferences[0]
            : throw new TemplateParseException("FOREACH requires exactly one enumerable expression.", KeywordLocation);

    /// <summary>
    /// Gets the optional zero-based index binding.
    /// </summary>
    public string? IndexBinding
    {
        get
        {
            var parts = TemplateStatementSyntax.ParseLoopBindings(Content, Keyword);
            if (parts is null)
                throw new TemplateParseException("FOREACH requires '<bindings> IN <source>'.", KeywordLocation);
            if (parts.Value.Index is not { } index)
                return null;
            if (!TemplateStatementSyntax.IsIdentifier(index.Name))
                throw new TemplateParseException("FOREACH INDEX requires one valid binding name.", KeywordLocation);
            return index.Name;
        }
    }

    /// <summary>
    /// Validates the statement's operand shape.
    /// </summary>
    internal void Validate()
    {
        _ = Bindings;
        _ = IndexBinding;
        _ = Source;
    }
}
