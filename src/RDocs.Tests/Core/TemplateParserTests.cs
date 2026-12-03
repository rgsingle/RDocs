using RDocs.Core;
using RDocs.Core.Parsing;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies polymorphic template section parsing and nested control-flow construction.
/// </summary>
[TestClass]
public sealed class TemplateParserTests
{
    /// <summary>
    /// Verifies sections remain ordered and comments are omitted.
    /// </summary>
    [TestMethod]
    public void Parse_MixedTemplate_ReturnsOrderedPolymorphicSections()
    {
        var parser = new TemplateParser();

        var program = parser.Parse(
            "before {{ value }} {% IF show %}yes{% ELSE %}no{% ENDIF %} {# hidden #}after",
            "sections.rdoc",
            10,
            4);

        Assert.HasCount(5, program.Sections);
        Assert.IsInstanceOfType<RawTemplateSection>(program.Sections[0]);
        Assert.IsInstanceOfType<ExpressionTemplateSection>(program.Sections[1]);
        Assert.IsInstanceOfType<RawTemplateSection>(program.Sections[2]);
        Assert.IsInstanceOfType<StatementTemplateSection>(program.Sections[3]);
        Assert.IsInstanceOfType<RawTemplateSection>(program.Sections[4]);
        Assert.AreEqual("before ", ((RawTemplateSection)program.Sections[0]).Content);
        Assert.AreEqual("value", ((ExpressionTemplateSection)program.Sections[1]).Expression);
        Assert.DoesNotContain("hidden", ((RawTemplateSection)program.Sections[^1]).Content);
    }

    /// <summary>
    /// Verifies conditional and loop bodies are constructed as nested programs.
    /// </summary>
    [TestMethod]
    public void Parse_NestedControlFlow_ConstructsStatementBodies()
    {
        var program = new TemplateParser().Parse(
            "{% IF enabled %}{% FOREACH item IN items INDEX position %}{{ item }}{% ENDFOR %}{% ELSE %}none{% ENDIF %}",
            "nested.rdoc");

        var conditional = (StatementTemplateSection)program.Sections.Single();
        var loop = (StatementTemplateSection)conditional.Body.Single();
        var expression = (ExpressionTemplateSection)loop.Body.Single();

        Assert.AreEqual(TemplateStatementKind.If, conditional.Kind);
        Assert.AreEqual(TemplateStatementKind.ForEach, loop.Kind);
        Assert.AreEqual("enabled", conditional.Expression);
        CollectionAssert.AreEqual(new[] { "item" }, loop.Variables.ToArray());
        Assert.AreEqual("position", loop.IndexVariable);
        Assert.AreEqual("item", expression.Expression);
        Assert.HasCount(1, conditional.AlternativeBranches);
    }

    /// <summary>
    /// Verifies standalone statement lines trim their adjacent newline while inline expressions preserve it.
    /// </summary>
    [TestMethod]
    public void Parse_StandaloneStatements_TrimsOnlyStatementLine()
    {
        var document = new RDocDocument(
            "trim.rdoc",
            "---\n{% IF show %}\nvalue {{ value }}\n{% ENDIF %}\nafter\n");

        var conditional = (StatementTemplateSection)document.Sections.OfType<StatementTemplateSection>().Single();
        var raw = (RawTemplateSection)conditional.Body[0];

        Assert.AreEqual("value ", raw.Content);
        Assert.AreEqual("after\n", ((RawTemplateSection)document.Sections[^1]).Content);
        Assert.AreEqual(3, ((ExpressionTemplateSection)conditional.Body[1]).Location.Line);
    }

    /// <summary>
    /// Verifies unterminated delimiters report original template locations.
    /// </summary>
    [TestMethod]
    public void Parse_UnterminatedDelimiter_ThrowsLocatedException()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse("first\n{{ value", "broken.rdoc", 20, 6));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(7, exception.Location.Value.Line);
        Assert.AreEqual(1, exception.Location.Value.Column);
        Assert.AreEqual(26, exception.Location.Value.Offset);
    }
}
