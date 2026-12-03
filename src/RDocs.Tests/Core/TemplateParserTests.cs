using RDocs.Core;
using RDocs.Core.Parsing.Templates;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies lexical template section parsing and source locations.
/// </summary>
[TestClass]
public sealed class TemplateParserTests
{
    /// <summary>
    /// Verifies raw, expression, statement, and comment sections remain in source order.
    /// </summary>
    [TestMethod]
    public void Parse_MixedTemplate_ReturnsOrderedPolymorphicSections()
    {
        var sections = new TemplateParser().Parse(
            "before {{ value }}{% IF show %}yes{% ELSE %}no{% ENDIF %} {# hidden #}after",
            "sections.rdoc",
            10,
            4);

        Assert.HasCount(10, sections);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[0]);
        Assert.IsInstanceOfType<ExpressionTemplateSection>(sections[1]);
        Assert.IsInstanceOfType<StatementTemplateSection>(sections[2]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[3]);
        Assert.IsInstanceOfType<StatementTemplateSection>(sections[4]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[5]);
        Assert.IsInstanceOfType<StatementTemplateSection>(sections[6]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[7]);
        Assert.IsInstanceOfType<CommentTemplateSection>(sections[8]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[9]);

        Assert.AreEqual("before ", ((RawTemplateSection)sections[0]).Content);
        Assert.AreEqual("value", ((ExpressionTemplateSection)sections[1]).Expression);
        Assert.AreEqual(" hidden ", ((CommentTemplateSection)sections[8]).Content);
        Assert.AreEqual(" IF show ", ((StatementTemplateSection)sections[2]).Content);
        Assert.AreEqual("after", ((RawTemplateSection)sections[^1]).Content);
    }

    /// <summary>
    /// Verifies expression and statement sections preserve exact source offsets and payload locations.
    /// </summary>
    [TestMethod]
    public void Parse_Sections_RetainPreciseSourceLocations()
    {
        var sections = new TemplateParser().Parse(
            "{{  value }}\n{% IF value %}",
            "locations.rdoc",
            20,
            7);

        var expression = (ExpressionTemplateSection)sections[0];
        var statement = (StatementTemplateSection)sections[2];
        Assert.AreEqual(20 + 4, expression.Location.Offset);
        Assert.AreEqual(7, expression.Location.Line);
        Assert.AreEqual(5, expression.Location.Column);
        Assert.AreEqual(7, expression.Location.Line);
        Assert.AreEqual(4, statement.KeywordLocation.Column);
        Assert.AreEqual(7, statement.Location.Column);
        Assert.AreEqual(8, statement.Location.Line);
        Assert.AreEqual(20 + 19, statement.Location.Offset);
    }

    /// <summary>
    /// Verifies embedded statement expressions point to their payload instead of the opening delimiter.
    /// </summary>
    [TestMethod]
    public void Parse_StatementExpressionLocations_PointAtActualExpression()
    {
        var cases = new[]
        {
            new { Text = "{% IF broken + %}", Line = 1, Column = 7, Expression = "broken +" },
            new { Text = "first\n{% FOR item IN values + %}", Line = 2, Column = 16, Expression = "values +" },
            new { Text = "{% FOREACH item IN items INDEX index %}", Line = 1, Column = 20, Expression = "items" },
            new { Text = "{% ELSEIF draft && %}", Line = 1, Column = 11, Expression = "draft &&" },
            new { Text = "{% CALL \"part\" WITH value AS local %}", Line = 1, Column = 21, Expression = "value" }
        };

        foreach (var test in cases)
        {
            var statement = new TemplateParser()
                .Parse(test.Text, "invalid-expression.rdoc")
                .OfType<StatementTemplateSection>()
                .Single();

            Assert.AreEqual(test.Expression, statement.ExpressionReferences[0].Expression);
            Assert.AreEqual(test.Line, statement.Location.Line, test.Text);
            Assert.AreEqual(test.Column, statement.Location.Column, test.Text);
        }
    }

    /// <summary>
    /// Verifies every WITH source expression retains its own precise source location.
    /// </summary>
    [TestMethod]
    public void Parse_WithMappings_LocatesEachSourceExpression()
    {
        var statement = new TemplateParser()
            .Parse(
                "{% CALL \"part\" WITH first AS one, second %}",
                "with-locations.rdoc")
            .OfType<StatementTemplateSection>()
            .Single();

        Assert.HasCount(2, statement.ExpressionReferences);
        Assert.AreEqual("first", statement.ExpressionReferences[0].Expression);
        Assert.AreEqual(21, statement.ExpressionReferences[0].Location.Column);
        Assert.AreEqual("second", statement.ExpressionReferences[1].Expression);
        Assert.AreEqual(35, statement.ExpressionReferences[1].Location.Column);
    }

    /// <summary>
    /// Verifies duplicate destructured loop bindings are rejected at the repeated name.
    /// </summary>
    [TestMethod]
    public void Parse_DuplicateForEachBindings_ThrowsAtRepeatedBinding()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "{% FOREACH key, value, key IN pairs %}",
                "duplicate-loop.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(1, exception.Location.Value.Line);
        Assert.AreEqual(24, exception.Location.Value.Column);
        Assert.AreEqual(23, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "key");
    }

    /// <summary>
    /// Verifies FOREACH INDEX cannot collide with a destructured binding.
    /// </summary>
    [TestMethod]
    public void Parse_IndexBindingCollision_ThrowsAtIndexName()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "{% FOREACH key IN pairs INDEX key %}",
                "duplicate-index.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(1, exception.Location.Value.Line);
        Assert.AreEqual(31, exception.Location.Value.Column);
        Assert.AreEqual(30, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "key");
    }

    /// <summary>
    /// Verifies FOR duplicate bindings are rejected even though FOR normally takes one variable.
    /// </summary>
    [TestMethod]
    public void Parse_DuplicateForBinding_ThrowsAtRepeatedBinding()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "{% FOR item, item IN count %}",
                "duplicate-for.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(1, exception.Location.Value.Line);
        Assert.AreEqual(14, exception.Location.Value.Column);
        Assert.AreEqual(13, exception.Location.Value.Offset);
    }

    /// <summary>
    /// Verifies delimiter text inside a quoted expression does not terminate the section.
    /// </summary>
    [TestMethod]
    public void Parse_QuotedClosingDelimiter_PreservesExpression()
    {
        var expression = new TemplateParser()
            .Parse("{{ \"}}\" }}", "quoted.rdoc")
            .OfType<ExpressionTemplateSection>()
            .Single();

        Assert.AreEqual("\"}}\"", expression.Expression);
    }

    /// <summary>
    /// Verifies unterminated delimiters report the opening source location.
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
