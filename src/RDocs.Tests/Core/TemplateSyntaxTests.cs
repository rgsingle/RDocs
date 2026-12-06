using RDocs.Core;
using RDocs.Core.Parsing.Templates;
using RDocs.Core.Parsing.Yaml;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies structural template scanning, validation, and source locations.
/// </summary>
[TestClass]
public sealed class TemplateSyntaxTests
{
    private string _directory = null!;

    /// <summary>
    /// Creates INCLUDE targets for source-located syntax tests.
    /// </summary>
    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "part"), "---\n");
        File.WriteAllText(Path.Combine(_directory, "part.rdoc"), "---\n");
    }

    /// <summary>
    /// Removes INCLUDE fixtures after each test.
    /// </summary>
    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    /// <summary>
    /// Scans and validates a template using the requested source origin.
    /// </summary>
    private IReadOnlyList<TemplateSection> ParseTemplate(
        string text, string sourceName, int baseOffset = 0, int baseLine = 1)
    {
        var template = new RDocTemplate(text);
        template.SetOrigin(baseOffset, baseLine);
        template.Parse(SourcePath(sourceName));
        template.Validate();
        return template.Sections;
    }

    /// <summary>
    /// Resolves a test source path relative to the fixture directory.
    /// </summary>
    private string SourcePath(string name) => Path.Combine(_directory, name);

    /// <summary>
    /// Verifies each parser instance retains its own input and source location.
    /// </summary>
    [TestMethod]
    public void Parse_IndependentInstances_UseOwnInput()
    {
        var first = ParseTemplate(
            "before {{ first }}",
            "first.rdoc",
            10,
            4);
        var second = ParseTemplate(
            "\n{% INCLUDE \"part\" %}",
            "second.rdoc",
            30,
            8);

        Assert.AreEqual(SourcePath("first.rdoc"), first[1].Location.SourceName);
        var statement = (StatementTemplateSection)second[1];
        Assert.AreEqual(SourcePath("second.rdoc"), statement.KeywordLocation.SourceName);
        Assert.AreEqual(34, statement.KeywordLocation.Offset);
        Assert.AreEqual(9, statement.KeywordLocation.Line);
        Assert.AreEqual(4, statement.KeywordLocation.Column);
    }

    /// <summary>
    /// Verifies a failed parser cannot be reused or contaminate a new instance.
    /// </summary>
    [TestMethod]
    public void Parse_AfterFailure_RejectsReuseAndNewInstanceWorks()
    {
        var template = new RDocTemplate("{{ unclosed");
        template.SetOrigin(100, 20);
        Assert.ThrowsExactly<TemplateParseException>(
            () => template.Parse(SourcePath("failed.rdoc")));
        Assert.ThrowsExactly<InvalidOperationException>(() => template.Parse(SourcePath("failed.rdoc")));

        var expression = ParseTemplate("{{ value }}", "recovered.rdoc", 40, 6)
            .OfType<ExpressionTemplateSection>()
            .Single();

        Assert.AreEqual("value", expression.Expression);
        Assert.AreEqual(SourcePath("recovered.rdoc"), expression.Location.SourceName);
        Assert.AreEqual(43, expression.Location.Offset);
        Assert.AreEqual(6, expression.Location.Line);
        Assert.AreEqual(4, expression.Location.Column);
    }

    /// <summary>
    /// Verifies a successful parser cannot be reused, even for an empty template.
    /// </summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("{{ item }}")]
    public void Parse_AfterSuccess_RejectsReuse(string template)
    {
        var instance = new RDocTemplate(template);
        instance.Parse(SourcePath("once.rdoc"));
        Assert.ThrowsExactly<InvalidOperationException>(() => instance.Parse(SourcePath("once.rdoc")));
    }

    /// <summary>
    /// Verifies concurrent independent instances cannot share mutable parser state.
    /// </summary>
    [TestMethod]
    public async Task Parse_ConcurrentInstances_DoNotCrossContaminateState()
    {
        var tasks = Enumerable.Range(0, 12)
            .Select(index => Task.Run(() =>
            {
                var sourceName = $"parallel-{index}.rdoc";
                var value = $"value{index}";
                var expression = ParseTemplate(
                        $"{{{{ {value} }}}}", sourceName, index * 10, index + 1)
                    .OfType<ExpressionTemplateSection>()
                    .Single();
                return (
                    SourceName: expression.Location.SourceName,
                    ExpectedSourceName: SourcePath(sourceName),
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
    /// Verifies exactly one concurrent call may use an instance.
    /// </summary>
    [TestMethod]
    public async Task Parse_ConcurrentCalls_OnlyOneSucceeds()
    {
        var template = new RDocTemplate("{{ item }}");
        using var start = new ManualResetEventSlim();
        using var ready = new CountdownEvent(8);
        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(() =>
        {
            ready.Signal();
            start.Wait();
            try
            {
                template.Parse(SourcePath("concurrent.rdoc"));
                return true;
            }
            catch (InvalidOperationException exception)
            {
                StringAssert.Contains(exception.Message, "only be parsed once");
                return false;
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        var allReady = ready.Wait(TimeSpan.FromSeconds(30));
        start.Set();
        var results = await Task.WhenAll(tasks);
        Assert.IsTrue(allReady, "Concurrent callers did not start.");
        Assert.AreEqual(1, results.Count(result => result));
        Assert.AreEqual(7, results.Count(result => !result));
    }

    /// <summary>
    /// Verifies template input and source path arguments are validated.
    /// </summary>
    [TestMethod]
    public void Constructor_InvalidInput_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new RDocTemplate(null!));
        Assert.ThrowsExactly<ArgumentException>(() => new RDocTemplate("").Parse(""));
        Assert.ThrowsExactly<ArgumentException>(() => new RDocTemplate("").Parse("relative.rdoc"));
    }

    /// <summary>
    /// Verifies every documented keyword is accepted in a valid statement context.
    /// </summary>
    [TestMethod]
    public void Parse_KnownStatementKeywords_AcceptsValidStructures()
    {
        var conditionals = ParseTemplate(
                "{% IF first %}a{% ELSEIF second %}b{% ELSE %}c{% ENDIF %}",
                "keywords-if.rdoc")
            .OfType<IfStatementTemplateSection>()
            .ToArray();

        Assert.HasCount(2, conditionals);
        var conditional = conditionals[0];
        Assert.AreEqual("IF", conditional.Keyword);
        Assert.AreEqual("ELSEIF", conditionals[1].Keyword);
        Assert.AreEqual("first", conditional.Condition.Expression);

        var loops = ParseTemplate(
                "{% FOR item IN count %}{% ENDFOR %}" +
                "{% FOREACH item IN items %}{% ENDFOR %}",
                "keywords-loops.rdoc");
        Assert.IsInstanceOfType<ForStatementTemplateSection>(loops[0]);
        Assert.IsInstanceOfType<LoopEndStatementTemplateSection>(loops[1]);
        Assert.IsInstanceOfType<ForeachStatementTemplateSection>(loops[2]);
        Assert.IsInstanceOfType<LoopEndStatementTemplateSection>(loops[3]);

        var references = ParseTemplate(
                "{% INCLUDE \"part.rdoc\" %}",
                "keywords-references.rdoc")
            .OfType<IncludeStatementTemplateSection>()
            .ToArray();
        Assert.HasCount(1, references);
        Assert.AreEqual("INCLUDE", references[0].Keyword);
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
            new { Keyword = "if", Column = 6 },
            new { Keyword = "DEFINE", Column = 6 },
            new { Keyword = "ENDDEFINE", Column = 6 },
            new { Keyword = "CALL", Column = 6 }
        };

        foreach (var test in cases)
        {
            var exception = Assert.ThrowsExactly<TemplateParseException>(
                () => ParseTemplate(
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
            () => ParseTemplate(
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
    /// Verifies source order and polymorphic sections in a flat list.
    /// </summary>
    [TestMethod]
    public void Parse_MixedTemplate_ReturnsFlatPolymorphicSections()
    {
        var sections = ParseTemplate(
            "before {{ value }}{% IF show %}yes{% ELSE %}no{% ENDIF %} {# hidden #}after",
            "sections.rdoc",
            10,
            4);

        Assert.HasCount(10, sections);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[0]);
        Assert.IsInstanceOfType<ExpressionTemplateSection>(sections[1]);
        Assert.IsInstanceOfType<IfStatementTemplateSection>(sections[2]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[3]);
        Assert.IsInstanceOfType<EndIfStatementTemplateSection>(sections[6]);
        Assert.IsInstanceOfType<CommentTemplateSection>(sections[8]);
        Assert.IsInstanceOfType<RawTemplateSection>(sections[9]);

        var conditional = (IfStatementTemplateSection)sections[2];
        Assert.AreEqual("before ", ((RawTemplateSection)sections[0]).Content);
        Assert.AreEqual("value", ((ExpressionTemplateSection)sections[1]).Expression);
        Assert.AreEqual(" IF show ", conditional.Content);
        Assert.AreEqual("yes", ((RawTemplateSection)sections[3]).Content);
        Assert.AreEqual("no", ((RawTemplateSection)sections[5]).Content);
        Assert.AreEqual(" hidden ", ((CommentTemplateSection)sections[8]).Content);
        Assert.AreEqual("after", ((RawTemplateSection)sections[9]).Content);
    }

    /// <summary>
    /// Verifies nested blocks retain ordered source sections.
    /// </summary>
    [TestMethod]
    public void Parse_NestedBlocks_ReturnsOneFlatList()
    {
        var sections = ParseTemplate(
                "{% IF outer %}a{% FOR item IN items %}b{{ item }}c{% ENDFOR %}d" +
                "{% ELSE %}e{% ENDIF %}",
                "nested.rdoc");

        Assert.HasCount(11, sections);
        Assert.IsInstanceOfType<IfStatementTemplateSection>(sections[0]);
        Assert.AreEqual("a", ((RawTemplateSection)sections[1]).Content);
        Assert.IsInstanceOfType<ForStatementTemplateSection>(sections[2]);
        Assert.AreEqual("b", ((RawTemplateSection)sections[3]).Content);
        Assert.AreEqual(
            "item",
            ((ExpressionTemplateSection)sections[4]).Expression);
        Assert.AreEqual("c", ((RawTemplateSection)sections[5]).Content);
        Assert.AreEqual("d", ((RawTemplateSection)sections[7]).Content);
        Assert.AreEqual(
            "e",
            ((RawTemplateSection)sections[9]).Content);
        Assert.IsInstanceOfType<EndIfStatementTemplateSection>(sections[10]);
    }

    /// <summary>
    /// Verifies expressions and opening statements preserve precise locations.
    /// </summary>
    [TestMethod]
    public void Parse_Sections_RetainsPreciseSourceLocations()
    {
        var sections = ParseTemplate(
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
        Assert.AreEqual(8, ((EndIfStatementTemplateSection)sections[3]).KeywordLocation.Line);
    }

    /// <summary>
    /// Verifies embedded statement expressions point to their payloads.
    /// </summary>
    [TestMethod]
    public void Parse_StatementExpressionLocations_PointAtActualExpression()
    {
        var conditionals = ParseTemplate(
                "{% IF broken + %}{% ELSEIF draft && %}{% ENDIF %}",
                "if-expression.rdoc")
            .OfType<IfStatementTemplateSection>()
            .ToArray();
        var conditional = conditionals[0];
        Assert.AreEqual("broken +", conditional.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, conditional.Location.Line);
        Assert.AreEqual(7, conditional.Location.Column);
        Assert.AreEqual(
            "draft &&",
            conditionals[1].ExpressionReferences[0].Expression);
        Assert.AreEqual(1, conditionals[1].Location.Line);
        Assert.AreEqual(28, conditionals[1].Location.Column);

        var loop = ParseTemplate(
                "first\n{% FOR item IN values + %}{% ENDFOR %}",
                "for-expression.rdoc")
            .OfType<ForStatementTemplateSection>()
            .Single();
        Assert.AreEqual("values +", loop.ExpressionReferences[0].Expression);
        Assert.AreEqual(2, loop.Location.Line);
        Assert.AreEqual(16, loop.Location.Column);

        var forEach = ParseTemplate(
                "{% FOREACH item IN items INDEX index %}{% ENDFOR %}",
                "foreach-expression.rdoc")
            .OfType<ForeachStatementTemplateSection>()
            .Single();
        Assert.AreEqual("items", forEach.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, forEach.Location.Line);
        Assert.AreEqual(20, forEach.Location.Column);

        var include = ParseTemplate(
                "{% INCLUDE \"part\" WITH value AS local %}",
                "include-expression.rdoc")
            .OfType<IncludeStatementTemplateSection>()
            .Single();
        Assert.AreEqual("value", include.ExpressionReferences[0].Expression);
        Assert.AreEqual(1, include.Location.Line);
        Assert.AreEqual(24, include.Location.Column);
    }

    /// <summary>
    /// Verifies every WITH source expression retains its own precise source location.
    /// </summary>
    [TestMethod]
    public void Parse_WithMappings_LocatesEachSourceExpression()
    {
        var statement = ParseTemplate(
                "{% INCLUDE \"part\" WITH first AS one, second %}",
                "with-locations.rdoc")
            .OfType<StatementTemplateSection>()
            .Single();

        Assert.HasCount(2, statement.ExpressionReferences);
        Assert.AreEqual("first", statement.ExpressionReferences[0].Expression);
        Assert.AreEqual(24, statement.ExpressionReferences[0].Location.Column);
        Assert.AreEqual("second", statement.ExpressionReferences[1].Expression);
        Assert.AreEqual(38, statement.ExpressionReferences[1].Location.Column);
    }

    /// <summary>
    /// Verifies INCLUDE targets use the same C# hexadecimal escape decoding as expressions.
    /// </summary>
    [TestMethod]
    public void Parse_IncludeTarget_UsesVariableWidthHexEscape()
    {
        var include = ParseTemplate("{% INCLUDE \"part\\x2Erdoc\" %}", "include-escape.rdoc")
            .OfType<IncludeStatementTemplateSection>()
            .Single();

        Assert.AreEqual("part.rdoc", include.Target);
    }

    /// <summary>
    /// Verifies orphaned closing and branch statements fail at their keywords.
    /// </summary>
    [TestMethod]
    public void Parse_OrphanedBlockBoundary_ThrowsAtKeyword()
    {
        var keywords = new[] { "ELSEIF", "ELSE", "ENDIF", "ENDFOR" };
        foreach (var keyword in keywords)
        {
            var exception = Assert.ThrowsExactly<TemplateParseException>(
                () => ParseTemplate(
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
            () => ParseTemplate(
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
            () => ParseTemplate(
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
            () => ParseTemplate(
                "{% IF x %}{% ELSE %}{% ELSE %}{% ENDIF %}",
                "duplicate-else.rdoc",
                40,
                8));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(8, exception.Location.Value.Line);
        Assert.AreEqual(24, exception.Location.Value.Column);
        Assert.AreEqual(63, exception.Location.Value.Offset);
        StringAssert.Contains(exception.Message, "ELSE");
        StringAssert.Contains(exception.Message, "more than one");
    }

    /// <summary>
    /// Verifies duplicate destructured loop bindings are rejected at the repeated name.
    /// </summary>
    [TestMethod]
    public void Parse_DuplicateForEachBindings_ThrowsAtRepeatedBinding()
    {
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => ParseTemplate(
                "{% FOREACH key, entry, key IN pairs %}",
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
            () => ParseTemplate(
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
            () => ParseTemplate(
                "{% FOR item, item IN count %}",
                "duplicate-for.rdoc"));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(1, exception.Location.Value.Line);
        Assert.AreEqual(14, exception.Location.Value.Column);
        Assert.AreEqual(13, exception.Location.Value.Offset);
    }

    /// <summary>
    /// Verifies every loop binding form rejects reserved names at their source location.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR Math IN count %}", "Math")]
    [DataRow("{% FOR int IN count %}", "int")]
    [DataRow("{% FOREACH and IN items %}", "and")]
    [DataRow("{% FOREACH item, or IN pairs %}", "or")]
    [DataRow("{% FOREACH item, DateTime, value IN pairs %}", "DateTime")]
    [DataRow("{% FOREACH item IN items INDEX not %}", "not")]
    [DataRow("{% FOREACH item IN items INDEX Convert %}", "Convert")]
    [DataRow("{% FOR true IN count %}", "true")]
    [DataRow("{% FOREACH false IN items %}", "false")]
    [DataRow("{% FOREACH item, null IN pairs %}", "null")]
    [DataRow("{% FOREACH item IN items INDEX record %}", "record")]
    [DataRow("{% FOREACH item, extension IN pairs %}", "extension")]
    [DataRow("{% FOREACH TimeSpan IN items %}", "TimeSpan")]
    [DataRow("{% FOREACH item, Guid IN pairs %}", "Guid")]
    [DataRow("{% FOREACH item IN items INDEX Uri %}", "Uri")]
    public void Parse_ReservedLoopBinding_ThrowsAtBinding(string statement, string name)
    {
        var text = "prefix\n  " + statement;
        var offset = text.IndexOf(name, StringComparison.Ordinal);
        var exception = Assert.ThrowsExactly<TemplateParseException>(
            () => ParseTemplate(text, "reserved.rdoc", 40, 8));

        StringAssert.Contains(exception.Message, "Reserved");
        StringAssert.Contains(exception.Message, $"'{name}'");
        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(SourcePath("reserved.rdoc"), exception.Location.Value.SourceName);
        Assert.AreEqual(40 + offset, exception.Location.Value.Offset);
        Assert.AreEqual(9, exception.Location.Value.Line);
        Assert.AreEqual(offset - text.LastIndexOf('\n', offset), exception.Location.Value.Column);
    }

    /// <summary>
    /// Verifies names differing in case and ordinary identifiers remain valid bindings.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR math IN 1 %}{{ math }}{% ENDFOR %}")]
    [DataRow("{% FOREACH And, OR, NOT IN items INDEX INT %}{% ENDFOR %}")]
    [DataRow("{% FOREACH True, False, Null IN items INDEX MathValue %}{% ENDFOR %}")]
    public void Parse_OrdinaryLoopBindings_AreAccepted(string text)
    {
        var sections = ParseTemplate(text, "ordinary.rdoc");
        Assert.IsTrue(sections.Count > 0);
    }

    /// <summary>
    /// Verifies every C# keyword is rejected in each loop binding position.
    /// </summary>
    [TestMethod]
    public void Parse_AllCSharpKeywords_AreReservedInAllLoopBindingForms()
    {
        const string keywords =
            "abstract as base bool break byte case catch char checked class const continue " +
            "decimal default delegate do double else enum event explicit extern false finally " +
            "fixed float for foreach goto if implicit in int interface internal is lock long " +
            "namespace new null object operator out override params private protected public " +
            "readonly ref return sbyte sealed short sizeof stackalloc static string struct " +
            "switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual " +
            "void volatile while add allows alias and ascending args async await by closed " +
            "descending dynamic equals extension field file from get global group init into " +
            "join let managed nameof nint not notnull nuint on or orderby partial record remove " +
            "required safe scoped select set unmanaged union value var when where with yield";
        foreach (var name in keywords.Split(' '))
        {
            var yamlError = Assert.ThrowsExactly<DocumentParseException>(
                () => new SimpleYamlDeserializer($"ordinary: 1\n'{name}': 2\n", "keywords.rdoc").Deserialize(),
                name);
            StringAssert.Contains(yamlError.Message, $"'{name}'");
            Assert.AreEqual(2, yamlError.Location?.Line, name);
            Assert.AreEqual(1, yamlError.Location?.Column, name);
            var nested = new SimpleYamlDeserializer(
                $"container:\n  '{name}': 2\n", "keywords.rdoc").Deserialize();
            Assert.AreEqual(2, ((Dictionary<string, object?>)nested.Data["container"]!)[name], name);

            var include = $"{{% INCLUDE \"part\" WITH source AS {name} %}}";
            var includeError = Assert.ThrowsExactly<TemplateParseException>(
                () => ParseTemplate(include, "keywords.rdoc"), name);
            Assert.AreEqual(include.LastIndexOf(name, StringComparison.Ordinal), includeError.Location?.Offset, name);
            StringAssert.Contains(includeError.Message, $"'{name}'");

            foreach (var (prefix, suffix) in new[]
            {
                ("{% FOR ", " IN items %}"),
                ("{% FOREACH ", " IN items %}"),
                ("{% FOREACH first, ", ", last IN items %}"),
                ("{% FOREACH first IN items INDEX ", " %}")
            })
            {
                var statement = prefix + name + suffix;
                var location = prefix.Length;
                var exception = Assert.ThrowsExactly<TemplateParseException>(
                    () => ParseTemplate(statement, "keywords.rdoc"),
                    $"{name}: {statement}");
                StringAssert.Contains(exception.Message, $"'{name}'");
                Assert.AreEqual(SourcePath("keywords.rdoc"), exception.Location?.SourceName);
                Assert.AreEqual(location, exception.Location?.Offset, name);
                Assert.AreEqual(1, exception.Location?.Line, name);
                Assert.AreEqual(location + 1, exception.Location?.Column, name);
            }
        }
    }

    /// <summary>
    /// Verifies enclosing-binding collisions are deferred to rendering.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR clash IN 0 %}{% FOR clash IN 1 %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOR clash IN 0 %}{% FOREACH clash IN items %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOREACH clash IN items %}{% FOREACH left, clash IN items %}{% ENDFOR %}{% ENDFOR %}")]
    [DataRow("{% FOREACH item IN items INDEX clash %}{% FOREACH item2 IN items INDEX clash %}{% ENDFOR %}{% ENDFOR %}")]
    public void Parse_EnclosingLoopCollision_DefersToRendering(string text)
    {
        Assert.IsTrue(ParseTemplate(text, "nested.rdoc").Count > 0);
    }

    /// <summary>
    /// Verifies loop names leave scope at the end of their loop.
    /// </summary>
    [TestMethod]
    public void Parse_SequentialLoops_CanReuseBinding()
    {
        var sections = ParseTemplate(
            "{% FOR item IN 1 %}{% ENDFOR %}{% FOREACH item IN items %}{% ENDFOR %}", "sequential.rdoc");
        Assert.IsTrue(sections.Count > 0);
    }

    /// <summary>
    /// Verifies INCLUDE aliases use the binding policy without restricting source expressions.
    /// </summary>
    [TestMethod]
    public void Parse_IncludeBindings_RejectReservedNamesButAllowEnclosingNames()
    {
        const string nested = "{% FOR item IN 1 %}{% INCLUDE \"part\" WITH other AS item %}{% ENDFOR %}";
        Assert.IsTrue(ParseTemplate(nested, "include.rdoc").Count > 0);
        const string reserved = "{% INCLUDE \"part\" WITH source AS Math %}";
        var invalid = Assert.ThrowsExactly<TemplateParseException>(
            () => ParseTemplate(reserved, "include.rdoc"));
        Assert.AreEqual(reserved.IndexOf("Math", StringComparison.Ordinal), invalid.Location?.Offset);
        var valid = ParseTemplate("{% INCLUDE \"part\" WITH Math.Max(1, 2) AS result %}", "include.rdoc");
        Assert.IsTrue(valid.Count > 0);
    }

    /// <summary>
    /// Verifies bare mappings and all additional registered types are reserved.
    /// </summary>
    [TestMethod]
    [DataRow("Math")]
    [DataRow("DateTime")]
    [DataRow("TimeSpan")]
    [DataRow("Guid")]
    [DataRow("Convert")]
    [DataRow("Uri")]
    [DataRow("true")]
    [DataRow("record")]
    public void Parse_IncludeBinding_RejectsReservedName(string name)
    {
        foreach (var prefix in new[] { "{% INCLUDE \"part\" WITH ", "{% INCLUDE \"part\" WITH source AS " })
        {
            var text = prefix + name + " %}";
            var error = Assert.ThrowsExactly<TemplateParseException>(
                () => ParseTemplate(text, "include.rdoc"));
            Assert.AreEqual(prefix.Length, error.Location?.Offset);
            StringAssert.Contains(error.Message, $"'{name}'");
        }
    }

    /// <summary>
    /// Verifies delimiter text inside a quoted expression does not terminate the section.
    /// </summary>
    [TestMethod]
    public void Parse_QuotedClosingDelimiter_PreservesExpression()
    {
        var expression = ParseTemplate("{{ \"}}\" }}", "quoted.rdoc")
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
            () => ParseTemplate("first\n{{ value", "broken.rdoc", 20, 6));

        Assert.IsNotNull(exception.Location);
        Assert.AreEqual(7, exception.Location.Value.Line);
        Assert.AreEqual(1, exception.Location.Value.Column);
        Assert.AreEqual(26, exception.Location.Value.Offset);
    }

    /// <summary>
    /// Verifies conditional and loop boundaries remain source-ordered syntax nodes.
    /// </summary>
    [TestMethod]
    public void Parse_ControlFlow_PreservesBoundarySections()
    {
        var sections = ParseTemplate(
            "{% IF a %}a{% ELSEIF b %}b{% ELSE %}c{% ENDIF %}" +
            "{% FOR i IN count %}x{% ENDFOR %}" +
            "{% FOREACH item IN items %}y{% ENDFOR %}",
            "targets.rdoc");
        Assert.IsInstanceOfType<IfStatementTemplateSection>(sections[0]);
        Assert.IsInstanceOfType<IfStatementTemplateSection>(sections[2]);
        Assert.AreEqual("ELSE", ((StatementTemplateSection)sections[4]).Keyword);
        Assert.IsInstanceOfType<EndIfStatementTemplateSection>(sections[6]);
        Assert.IsInstanceOfType<ForStatementTemplateSection>(sections[7]);
        Assert.IsInstanceOfType<LoopEndStatementTemplateSection>(sections[9]);
        Assert.IsInstanceOfType<ForeachStatementTemplateSection>(sections[10]);
        Assert.IsInstanceOfType<LoopEndStatementTemplateSection>(sections[12]);
    }

    /// <summary>
    /// Verifies deep block nesting is parsed without recursion.
    /// </summary>
    [TestMethod]
    public void Parse_DeepBlocks_UsesIterativeParsing()
    {
        const int depth = 2000;
        var text = string.Concat(Enumerable.Repeat("{% IF true %}", depth)) +
            "body" + string.Concat(Enumerable.Repeat("{% ENDIF %}", depth));
        var sections = ParseTemplate(text, "deep.rdoc");
        Assert.HasCount(depth * 2 + 1, sections);
        Assert.IsInstanceOfType<EndIfStatementTemplateSection>(sections[^1]);
        Assert.AreEqual("body", ((RawTemplateSection)sections[depth]).Content);
    }

    /// <summary>
    /// Verifies standalone trimming preserves CRLF and inline literal text.
    /// </summary>
    [TestMethod]
    public void Parse_StandaloneAndInline_PreservesExpectedRawText()
    {
        var sections = ParseTemplate(
            "before\r\n  {% IF show %}  \r\ninside\r\n  {% ENDIF %}\r\n" +
            "{# block\r\ncomment #}\r\na {% IF flag %}x{% ENDIF %} b",
            "whitespace.rdoc");
        var raw = sections.OfType<RawTemplateSection>().Select(section => section.Content);
        CollectionAssert.AreEqual(new[] { "before\r\n", "inside\r\n", "a ", "x", " b" }, raw.ToArray());
    }

    /// <summary>
    /// Verifies typed loop and INCLUDE WITH operands are retained.
    /// </summary>
    [TestMethod]
    public void Parse_StatementOperands_RetainsBindingsAndMappings()
    {
        var sections = ParseTemplate(
            "{% FOREACH key, entry IN pairs INDEX idx %}{% ENDFOR %}" +
            "{% INCLUDE \"part\" WITH value AS local, other %}",
            "operands.rdoc");
        var loop = (ForeachStatementTemplateSection)sections[0];
        CollectionAssert.AreEqual(new[] { "key", "entry" }, loop.Bindings.ToArray());
        Assert.AreEqual("pairs", loop.Source.Expression);
        Assert.AreEqual("idx", loop.IndexBinding);
        var include = (IncludeStatementTemplateSection)sections[2];
        Assert.AreEqual("part", include.Target);
        Assert.AreEqual("value", include.Mappings[0].Source.Expression);
        Assert.AreEqual("local", include.Mappings[0].Target);
        Assert.AreEqual("other", include.Mappings[1].Target);
    }

    /// <summary>
    /// Verifies multiline loop operands retain their binding names and index.
    /// </summary>
    [TestMethod]
    public void Parse_LoopBindings_HandlesWhitespaceAndQuotedIndex()
    {
        var sections = ParseTemplate(
            "{% FOR\n  counter IN 2 %}{% ENDFOR %}" +
            "{% FOREACH\n  key ,\n  entry IN pairs[\" INDEX \"] INDEX\n  pos %}{% ENDFOR %}",
            "loop-bindings.rdoc");
        var count = (ForStatementTemplateSection)sections[0];
        var each = (ForeachStatementTemplateSection)sections[2];
        Assert.AreEqual("counter", count.Binding);
        CollectionAssert.AreEqual(new[] { "key", "entry" }, each.Bindings.ToArray());
        Assert.AreEqual("pos", each.IndexBinding);
        Assert.AreEqual("pairs[\" INDEX \"]", each.Source.Expression);
    }

    /// <summary>
    /// Verifies malformed binding shapes are rejected by template validation.
    /// </summary>
    [TestMethod]
    [DataRow("{% FOR first, second IN 1 %}{% ENDFOR %}", "FOR requires one valid binding name")]
    [DataRow("{% FOREACH first, IN pairs %}{% ENDFOR %}", "FOREACH requires valid comma-separated binding names")]
    [DataRow("{% FOREACH first IN pairs INDEX %}{% ENDFOR %}", "FOREACH INDEX requires one valid binding name")]
    public void Parse_InvalidLoopBindingShape_Throws(string text, string message)
    {
        var error = Assert.ThrowsExactly<TemplateParseException>(() => ParseTemplate(text, "invalid-bindings.rdoc"));
        StringAssert.Contains(error.Message, message);
    }

    /// <summary>
    /// Verifies duplicate WITH targets are parse errors.
    /// </summary>
    [TestMethod]
    public void Parse_DuplicateMappings_ThrowsLocatedError()
    {
        var mapping = Assert.ThrowsExactly<TemplateParseException>(() => ParseTemplate(
            "{% INCLUDE \"part\" WITH one AS entry, two AS entry %}", "mapping.rdoc"));
        StringAssert.Contains(mapping.Message, "duplicated");
        StringAssert.Contains(mapping.Message, "entry");
        Assert.AreEqual(SourcePath("mapping.rdoc"), mapping.Location?.SourceName);
    }
}
