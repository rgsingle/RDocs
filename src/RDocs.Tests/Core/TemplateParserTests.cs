using RDocs.Core;
using RDocs.Core.Parsing.Templates;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies structural template parsing, balancing, and source locations.
/// </summary>
[TestClass]
public sealed class TemplateParserTests
{
    /// <summary>
    /// Verifies one parser instance discards prior source and cursor state.
    /// </summary>
    [TestMethod]
    public void Parse_ReusedAfterSuccess_UsesOnlyCurrentInput()
    {
        var parser = new TemplateParser();

        var first = parser.Parse(
            "before {{ first }}",
            "first.rdoc",
            10,
            4);
        var second = parser.Parse(
            "\n{% CALL \"part\" %}",
            "second.rdoc",
            30,
            8);

        Assert.AreEqual("first.rdoc", first[1].Location.SourceName);
        var statement = (StatementTemplateSection)second[1];
        Assert.AreEqual("second.rdoc", statement.KeywordLocation.SourceName);
        Assert.AreEqual(34, statement.KeywordLocation.Offset);
        Assert.AreEqual(9, statement.KeywordLocation.Line);
        Assert.AreEqual(4, statement.KeywordLocation.Column);
    }

    /// <summary>
    /// Verifies a failed recursive parse cannot contaminate the next call.
    /// </summary>
    [TestMethod]
    public void Parse_ReusedAfterFailure_ResetsRecursiveState()
    {
        var parser = new TemplateParser();
        Assert.ThrowsExactly<TemplateParseException>(
            () => parser.Parse(
                "{% IF outer %}{% FOR item IN items %}body",
                "failed.rdoc",
                100,
                20));

        var expression = parser
            .Parse("{{ value }}", "recovered.rdoc", 40, 6)
            .OfType<ExpressionTemplateSection>()
            .Single();

        Assert.AreEqual("value", expression.Expression);
        Assert.AreEqual("recovered.rdoc", expression.Location.SourceName);
        Assert.AreEqual(43, expression.Location.Offset);
        Assert.AreEqual(6, expression.Location.Line);
        Assert.AreEqual(4, expression.Location.Column);
    }

    /// <summary>
    /// Verifies concurrent callers on one instance cannot share mutable parser state.
    /// </summary>
    [TestMethod]
    public async Task Parse_ConcurrentCalls_DoNotCrossContaminateState()
    {
        var parser = new TemplateParser();
        var tasks = Enumerable.Range(0, 12)
            .Select(index => Task.Run(() =>
            {
                var sourceName = $"parallel-{index}.rdoc";
                var value = $"value{index}";
                var expression = parser
                    .Parse($"{{{{ {value} }}}}", sourceName, index * 10, index + 1)
                    .OfType<ExpressionTemplateSection>()
                    .Single();
                return (
                    SourceName: expression.Location.SourceName,
                    ExpectedSourceName: sourceName,
                    Expression: expression.Expression,
                    ExpectedExpression: value);
            }));

        var results = await Task.WhenAll(tasks);
        foreach (var result in results)
        {
            Assert.AreEqual(result.ExpectedSourceName, result.SourceName);
            Assert.AreEqual(result.ExpectedExpression, result.Expression);
        }
    }

    /// <summary>
    /// Verifies every documented keyword is accepted in a valid statement context.
    /// </summary>
    [TestMethod]
    public void Parse_KnownStatementKeywords_AcceptsValidStructures()
    {
        var conditional = new TemplateParser()
            .Parse(
                "{% IF first %}a{% ELSEIF second %}b{% ELSE %}c{% ENDIF %}",
                "keywords-if.rdoc")
            .OfType<IfStatementTemplateSection>()
            .Single();

        Assert.AreEqual("IF", conditional.Keyword);
        Assert.HasCount(1, conditional.ElseIfBranches);
        Assert.AreEqual("ELSEIF", conditional.ElseIfBranches[0].Keyword);
        Assert.IsNotNull(conditional.ElseBranch);
        Assert.AreEqual("ELSE", conditional.ElseBranch.Keyword);
        Assert.AreEqual("ENDIF", conditional.ClosingKeyword);
        Assert.IsNotNull(conditional.ClosingKeywordLocation);

        var loops = new TemplateParser()
            .Parse(
                "{% FOR item IN count %}{% ENDFOR %}" +
                "{% FOREACH item IN items %}{% ENDFOR %}",
                "keywords-loops.rdoc");
        Assert.IsInstanceOfType<ForStatementTemplateSection>(loops[0]);
        Assert.AreEqual(
            "ENDFOR",
            ((ForStatementTemplateSection)loops[0]).ClosingKeyword);
        Assert.IsInstanceOfType<ForeachStatementTemplateSection>(loops[1]);
        Assert.AreEqual(
            "ENDFOR",
            ((ForeachStatementTemplateSection)loops[1]).ClosingKeyword);

        var definition = new TemplateParser()
            .Parse("{% DEFINE \"part\" %}body{% ENDDEFINE %}", "keywords-define.rdoc")
            .OfType<DefineStatementTemplateSection>()
            .Single();
        Assert.AreEqual("DEFINE", definition.Keyword);
        Assert.AreEqual("ENDDEFINE", definition.ClosingKeyword);

        var references = new TemplateParser()
            .Parse(
                "{% INCLUDE \"part.rdoc\" %}{% CALL \"part\" %}",
                "keywords-references.rdoc")
            .OfType<SimpleStatementTemplateSection>()
            .ToArray();
        Assert.HasCount(2, references);
        Assert.AreEqual("INCLUDE", references[0].Keyword);
        Assert.AreEqual("CALL", references[1].Keyword);
    }

    /// <summary>
    /// Verifies unknown and case-mismatched keywords fail at their source location.
    /// </summary>
    [TestMethod]
    public void Parse_UnsupportedStatementKeywords_ThrowsAtKeyword()
    {
        var cases = new[]
        {
            new { Keyword = "WHILE", Column = 6 },
            new { Keyword = "if", Column = 6 }
        };

        foreach (var test in cases)
        {
            var exception = Assert.ThrowsExactly<TemplateParseException>(
                () => new TemplateParser().Parse(
                    $"first\n{{%   {test.Keyword} value %}}",
                    "unsupported-statement.rdoc",
                    40,
                    8));

            Assert.IsNotNull(exception.Location);
            Assert.AreEqual(9, exception.Location.Value.Line, test.Keyword);
            Assert.AreEqual(test.Column, exception.Location.Value.Column, test.Keyword);
            Assert.AreEqual(51, exception.Location.Value.Offset, test.Keyword);
            StringAssert.Contains(exception.Message, test.Keyword);
        }
    }

    /// <summary>
    /// Verifies an empty statement fails at the position following its whitespace.
    /// </summary>
    [TestMethod]
    public void Parse_EmptyStatement_ThrowsAtClosingDelimiter()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "first\n{%   %}",
                "empty-statement.rdoc",
                40,
                8));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(9, exception.Location.Value.Line);
        Assert.AreEqual(6, exception.Location.Value.Column);
        Assert.AreEqual(51, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "empty");
    }

    /// <summary>
    /// Verifies outer sections retain order while block content is nested.
    /// </summary>
    [TestMethod]
    public void Parse_MixedTemplate_ReturnsNestedPolymorphicSections()
    {
        var sections = new TemplateParser().Parse(
            "before {{ value }}{% IF show %}yes{% ELSE %}no{% ENDIF %} {# hidden #}after",
            "sections.rdoc",
            10,
            4);

        Assert.HasCount(6, sections);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[0]);
        Assert.IsInstanceOfType<ExpressionTemplateSection>(sections[1]);
        Assert.IsInstanceOfType<IfStatementTemplateSection>(sections[2]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[3]);
        Assert.IsInstanceOfType<CommentTemplateSection>(sections[4]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[5]);

        var conditional = (IfStatementTemplateSection)sections[2];
        Assert.AreEqual("before ", ((RawTemplateSection)sections[0]).Content);
        Assert.AreEqual("value", ((ExpressionTemplateSection)sections[1]).Expression);
        Assert.AreEqual(" IF show ", conditional.Content);
        Assert.AreEqual("yes", ((RawTemplateSection)conditional.Body.Single()).Content);
        Assert.IsNotNull(conditional.ElseBranch);
        Assert.AreEqual(
            "no",
            ((RawTemplateSection)conditional.ElseBranch.Body.Single()).Content);
        Assert.AreEqual(" hidden ", ((CommentTemplateSection)sections[4]).Content);
        Assert.AreEqual("after", ((RawTemplateSection)sections[5]).Content);
    }

    /// <summary>
    /// Verifies nested block sections retain their own ordered bodies and branches.
    /// </summary>
    [TestMethod]
    public void Parse_NestedBlocks_RetainsRecursiveBodies()
    {
        var conditional = new TemplateParser()
            .Parse(
                "{% IF outer %}a{% FOR item IN items %}b{{ item }}c{% ENDFOR %}d" +
                "{% ELSE %}e{% ENDIF %}",
                "nested.rdoc")
            .OfType<IfStatementTemplateSection>()
            .Single();

        Assert.HasCount(3, conditional.Body);
        Assert.AreEqual("a", ((RawTemplateSection)conditional.Body[0]).Content);
        Assert.IsInstanceOfType<ForStatementTemplateSection>(conditional.Body[1]);
        Assert.AreEqual("d", ((RawTemplateSection)conditional.Body[2]).Content);

        var loop = (ForStatementTemplateSection)conditional.Body[1];
        Assert.HasCount(3, loop.Body);
        Assert.AreEqual("b", ((RawTemplateSection)loop.Body[0]).Content);
        Assert.AreEqual(
            "item",
            ((ExpressionTemplateSection)loop.Body[1]).Expression);
        Assert.AreEqual("c", ((RawTemplateSection)loop.Body[2]).Content);
        Assert.IsNotNull(conditional.ElseBranch);
        Assert.AreEqual(
            "e",
            ((RawTemplateSection)conditional.ElseBranch.Body.Single()).Content);
    }

    /// <summary>
    /// Verifies expressions and opening statements preserve precise locations.
    /// </summary>
    [TestMethod]
    public void Parse_Sections_RetainsPreciseSourceLocations()
    {
        var sections = new TemplateParser().Parse(
            "{{  value }}\n{% IF value %}{% ENDIF %}",
            "locations.rdoc",
            20,
            7);

        var expression = (ExpressionTemplateSection)sections[0];
        var statement = (StatementTemplateSection)sections[2];
        Assert.AreEqual(20 + 4, expression.Location.Offset);
        Assert.AreEqual(7, expression.Location.Line);
        Assert.AreEqual(5, expression.Location.Column);
        Assert.AreEqual(4, statement.KeywordLocation.Column);
        Assert.AreEqual(7, statement.Location.Column);
        Assert.AreEqual(8, statement.Location.Line);
        Assert.AreEqual(20 + 19, statement.Location.Offset);
        Assert.IsNotNull(
            ((BlockStatementTemplateSection)statement).ClosingKeywordLocation);
    }

    /// <summary>
    /// Verifies embedded statement expressions point to their payloads.
    /// </summary>
    [TestMethod]
    public void Parse_StatementExpressionLocations_PointAtActualExpression()
    {
        var conditional = new TemplateParser()
            .Parse(
                "{% IF broken + %}{% ELSEIF draft && %}{% ENDIF %}",
                "if-expression.rdoc")
            .OfType<IfStatementTemplateSection>()
            .Single();
        Assert.AreEqual("broken +", conditional.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, conditional.Location.Line);
        Assert.AreEqual(7, conditional.Location.Column);
        Assert.AreEqual(
            "draft &&",
            conditional.ElseIfBranches[0].ExpressionReferences[0].Expression);
        Assert.AreEqual(1, conditional.ElseIfBranches[0].Location.Line);
        Assert.AreEqual(28, conditional.ElseIfBranches[0].Location.Column);

        var loop = new TemplateParser()
            .Parse(
                "first\n{% FOR item IN values + %}{% ENDFOR %}",
                "for-expression.rdoc")
            .OfType<ForStatementTemplateSection>()
            .Single();
        Assert.AreEqual("values +", loop.ExpressionReferences[0].Expression);
        Assert.AreEqual(2, loop.Location.Line);
        Assert.AreEqual(16, loop.Location.Column);

        var forEach = new TemplateParser()
            .Parse(
                "{% FOREACH item IN items INDEX index %}{% ENDFOR %}",
                "foreach-expression.rdoc")
            .OfType<ForeachStatementTemplateSection>()
            .Single();
        Assert.AreEqual("items", forEach.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, forEach.Location.Line);
        Assert.AreEqual(20, forEach.Location.Column);

        var call = new TemplateParser()
            .Parse(
                "{% CALL \"part\" WITH value AS local %}",
                "call-expression.rdoc")
            .OfType<SimpleStatementTemplateSection>()
            .Single();
        Assert.AreEqual("value", call.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, call.Location.Line);
        Assert.AreEqual(21, call.Location.Column);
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
    /// Verifies orphaned closing and branch statements fail at their keywords.
    /// </summary>
    [TestMethod]
    public void Parse_OrphanedBlockBoundary_ThrowsAtKeyword()
    {
        var keywords = new[] { "ELSEIF", "ELSE", "ENDIF", "ENDFOR", "ENDDEFINE" };
        foreach (var keyword in keywords)
        {
            var exception = Assert.ThrowsExactly<TemplateParseException>(
                () => new TemplateParser().Parse(
                    $"{{% {keyword} %}}",
                    "orphan-boundary.rdoc",
                    40,
                    8));

            Assert.IsNotNull(exception.Location);
            Assert.AreEqual(8, exception.Location.Value.Line, keyword);
            Assert.AreEqual(4, exception.Location.Value.Column, keyword);
            Assert.AreEqual(43, exception.Location.Value.Offset, keyword);
            StringAssert.Contains(exception.Message, keyword);
        }
    }

    /// <summary>
    /// Verifies a mismatched block closer is rejected at the encountered closer.
    /// </summary>
    [TestMethod]
    public void Parse_MismatchedBlockCloser_ThrowsAtCloser()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "{% IF ok %}\n{% ENDFOR %}",
                "mismatched-block.rdoc",
                40,
                8));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(9, exception.Location.Value.Line);
        Assert.AreEqual(4, exception.Location.Value.Column);
        Assert.AreEqual(55, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "ENDFOR");
        StringAssert.Contains(exception.Message, "ENDIF");
    }

    /// <summary>
    /// Verifies a missing closer is reported at the opening keyword.
    /// </summary>
    [TestMethod]
    public void Parse_MissingBlockCloser_ThrowsAtOpener()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "first\n{% IF ok %}",
                "missing-block.rdoc",
                40,
                8));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(9, exception.Location.Value.Line);
        Assert.AreEqual(4, exception.Location.Value.Column);
        Assert.AreEqual(49, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "IF");
        StringAssert.Contains(exception.Message, "ENDIF");
    }

    /// <summary>
    /// Verifies conditional branch ordering is validated during parsing.
    /// </summary>
    [TestMethod]
    public void Parse_ElseBeforeAnotherBranch_ThrowsAtOffendingBranch()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => new TemplateParser().Parse(
                "{% IF x %}{% ELSE %}{% ELSE %}{% ENDIF %}",
                "duplicate-else.rdoc",
                40,
                8));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(8, exception.Location.Value.Line);
        Assert.AreEqual(24, exception.Location.Value.Column);
        Assert.AreEqual(63, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "ELSE");
        StringAssert.Contains(exception.Message, "ENDIF");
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
