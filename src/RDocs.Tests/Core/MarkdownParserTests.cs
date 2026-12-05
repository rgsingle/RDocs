using RDocs.Core.Parsing.Markdown;

namespace RDocs.Tests.Core
{
    /// <summary>
    /// Exercises the owned Markdown syntax tree and documented recovery behavior.
    /// </summary>
    [TestClass]
    public sealed class MarkdownParserTests
    {
        /// <summary>
        /// Finds nodes recursively in document order.
        /// </summary>
        private static IEnumerable<MarkdownNode> All(IEnumerable<MarkdownNode> nodes)
        {
            foreach (var node in nodes)
            {
                yield return node;
                foreach (var child in All(node.Children)) yield return child;
            }
        }

        /// <summary>
        /// Finds nodes of a particular kind.
        /// </summary>
        private static MarkdownNode[] Find(MarkdownDocument document, MarkdownKind kind) =>
            All(document.Blocks).Where(node => node.Kind == kind).ToArray();

        /// <summary>
        /// Checks headings, quotes, lists, nesting, and thematic breaks.
        /// </summary>
        [TestMethod]
        public void Parse_BasicBlocks_PreservesStructure()
        {
            var document = new MarkdownParser().Parse("# Heading\n\n> quoted\n\n1. first\n2. second\n   - nested\n\n---\n");
            Assert.AreEqual(1, Find(document, MarkdownKind.Heading).Single().Level);
            Assert.AreEqual("quoted", Find(document, MarkdownKind.BlockQuote).Single().Children[0].Children[0].Value);
            Assert.AreEqual(1, Find(document, MarkdownKind.OrderedList).Single().Level);
            Assert.AreEqual(1, Find(document, MarkdownKind.UnorderedList).Length);
            Assert.AreEqual(3, Find(document, MarkdownKind.ListItem).Length);
            Assert.AreEqual(1, Find(document, MarkdownKind.ThematicBreak).Length);
        }

        /// <summary>
        /// Checks nested emphasis, code, links, images and escaped punctuation.
        /// </summary>
        [TestMethod]
        public void Parse_BasicInlines_PreservesStructureAndTargets()
        {
            var document = new MarkdownParser().Parse("**bold and *italic*** `code` [link](https://example.com) ![alt](image.jpg) \\*");
            var bold = Find(document, MarkdownKind.Bold).Single();
            Assert.AreEqual("italic", bold.Children.Single(node => node.Kind == MarkdownKind.Italic).Children.Single().Value);
            Assert.AreEqual("code", Find(document, MarkdownKind.InlineCode).Single().Value);
            Assert.AreEqual("https://example.com", Find(document, MarkdownKind.Link).Single().Value);
            Assert.AreEqual("image.jpg", Find(document, MarkdownKind.Image).Single().Value);
            Assert.AreEqual("*", Find(document, MarkdownKind.Text).Last().Value);
        }

        /// <summary>
        /// Checks pipe table alignment, escaped pipes and fenced content.
        /// </summary>
        [TestMethod]
        public void Parse_TableAndFence_PreservesContent()
        {
            var document = new MarkdownParser().Parse("| Name | Value |\n| :--- | ---: |\n| A\\|B | **bold** |\n\n```csharp\nvar x = 1;\n```\n");
            var rows = Find(document, MarkdownKind.TableRow);
            Assert.AreEqual(2, rows.Length);
            Assert.AreEqual("left", rows[0].Children[0].Info);
            Assert.AreEqual("right", rows[1].Children[1].Info);
            Assert.AreEqual("A|B", string.Concat(rows[1].Children[0].Children.Select(node => node.Value)));
            Assert.AreEqual(1, Find(document, MarkdownKind.Bold).Length);
            var code = Find(document, MarkdownKind.FencedCode).Single();
            Assert.AreEqual("csharp", code.Info);
            Assert.AreEqual("var x = 1;\n", code.Value);
        }

        /// <summary>
        /// Checks footnote references and definitions and explicit heading IDs.
        /// </summary>
        [TestMethod]
        public void Parse_FootnotesAndHeadingId_PreservesLabels()
        {
            var document = new MarkdownParser().Parse("### Heading {#custom-id}\n\nText[^note].\n\n[^note]: Footnote text.\n");
            Assert.AreEqual("custom-id", Find(document, MarkdownKind.Heading).Single().Info);
            Assert.AreEqual("note", Find(document, MarkdownKind.FootnoteReference).Single().Value);
            var definition = Find(document, MarkdownKind.FootnoteDefinition).Single();
            Assert.AreEqual("note", definition.Value);
            Assert.AreEqual("Footnote text.", definition.Children.Single().Value);
        }

        /// <summary>
        /// Checks references and shortcodes are captured without registry resolution.
        /// </summary>
        [TestMethod]
        public void Parse_UnresolvedReferencesAndUnknownShortcodes_PreservesIdentifiers()
        {
            var document = new MarkdownParser().Parse("[^missing] :not_a_known_emoji:");
            Assert.AreEqual("missing", Find(document, MarkdownKind.FootnoteReference).Single().Value);
            Assert.AreEqual(":not_a_known_emoji:", Find(document, MarkdownKind.Emoji).Single().Value);
            Assert.AreEqual(0, Find(document, MarkdownKind.FootnoteDefinition).Length);
        }

        /// <summary>
        /// Checks definition lists and task states.
        /// </summary>
        [TestMethod]
        public void Parse_DefinitionsAndTasks_PreservesValues()
        {
            var document = new MarkdownParser().Parse("term\n: first definition\n: second definition\n\n- [x] Done\n- [ ] Later\n- Ordinary\n");
            Assert.AreEqual("term", Find(document, MarkdownKind.DefinitionTerm).Single().Children.Single().Value);
            Assert.AreEqual(2, Find(document, MarkdownKind.DefinitionDescription).Length);
            var items = Find(document, MarkdownKind.ListItem);
            Assert.AreEqual(true, items[0].IsChecked);
            Assert.AreEqual(false, items[1].IsChecked);
            Assert.IsNull(items[2].IsChecked);
        }

        /// <summary>
        /// Checks each supported extended inline delimiter and shortcode.
        /// </summary>
        [TestMethod]
        public void Parse_ExtendedInlines_ProducesDistinctKinds()
        {
            var document = new MarkdownParser().Parse("~~deleted~~ ==marked== H~2~O X^2^ :joy:");
            Assert.AreEqual("deleted", Find(document, MarkdownKind.Strikethrough).Single().Children.Single().Value);
            Assert.AreEqual("marked", Find(document, MarkdownKind.Highlight).Single().Children.Single().Value);
            Assert.AreEqual("2", Find(document, MarkdownKind.Subscript).Single().Children.Single().Value);
            Assert.AreEqual("2", Find(document, MarkdownKind.Superscript).Single().Children.Single().Value);
            Assert.AreEqual(":joy:", Find(document, MarkdownKind.Emoji).Single().Value);
        }

        /// <summary>
        /// Checks offsets and one-based coordinates against original CRLF source.
        /// </summary>
        [TestMethod]
        public void Parse_SourceLocations_ReferToOriginalSource()
        {
            const string input = "First\r\n\r\n## Heading\r\n\r\n**bold**";
            var document = new MarkdownParser().Parse(input);
            var heading = Find(document, MarkdownKind.Heading).Single();
            var bold = Find(document, MarkdownKind.Bold).Single();
            Assert.AreEqual(new MarkdownSpan(9, 10, 3, 1), heading.Span);
            Assert.AreEqual(new MarkdownSpan(23, 8, 5, 1), bold.Span);
            Assert.AreEqual("**bold**", input.Substring(bold.Span.Start, bold.Span.Length));
        }

        /// <summary>
        /// Checks unmatched delimiters remain literal and unclosed fences consume to end.
        /// </summary>
        [TestMethod]
        public void Parse_IncompleteConstructs_RecoversWithoutDiscardingSource()
        {
            var parser = new MarkdownParser();
            var document = parser.Parse("**unfinished [link](\n");
            Assert.AreEqual(0, Find(document, MarkdownKind.Bold).Length);
            Assert.AreEqual(0, Find(document, MarkdownKind.Link).Length);
            Assert.AreEqual("**unfinished [link](", Find(document, MarkdownKind.Text).Single().Value);
            var code = Find(parser.Parse("```text\nstill code\n"), MarkdownKind.FencedCode).Single();
            Assert.AreEqual("still code\n", code.Value);
        }

        /// <summary>
        /// Checks Markdown-looking characters inside code are not interpreted.
        /// </summary>
        [TestMethod]
        public void Parse_CodeContent_DoesNotParseExtensions()
        {
            var document = new MarkdownParser().Parse("`~~no~~ :joy:`\n\n```\n# no :joy:\n```\n");
            Assert.AreEqual(1, Find(document, MarkdownKind.InlineCode).Length);
            Assert.AreEqual(1, Find(document, MarkdownKind.FencedCode).Length);
            Assert.AreEqual(0, Find(document, MarkdownKind.Heading).Length);
            Assert.AreEqual(0, Find(document, MarkdownKind.Emoji).Length);
            Assert.AreEqual(0, Find(document, MarkdownKind.Strikethrough).Length);
        }

        /// <summary>
        /// Checks that nested container syntax keeps source coordinates and strips quote prefixes.
        /// </summary>
        [TestMethod]
        public void Parse_QuotedFenceAndParagraph_PreservesContent()
        {
            var document = new MarkdownParser().Parse("> one\n> two\n>\n> ```\n> **literal**\n> ```");
            var quote = Find(document, MarkdownKind.BlockQuote).Single();
            Assert.AreEqual("one\ntwo", string.Concat(quote.Children[0].Children.Select(node => node.Value)));
            var code = Find(document, MarkdownKind.FencedCode).Single();
            Assert.AreEqual("**literal**\n", code.Value);
            Assert.AreEqual(4, code.Span.Line);
            Assert.AreEqual(3, code.Span.Column);
        }

        /// <summary>
        /// Checks a malformed table separator and unclosed markup stay ordinary text.
        /// </summary>
        [TestMethod]
        public void Parse_MalformedSyntax_RemainsText()
        {
            var document = new MarkdownParser().Parse("| A | B |\n| -- | --- |\n\n[bad](unfinished\n");
            Assert.AreEqual(0, Find(document, MarkdownKind.Table).Length);
            Assert.AreEqual(0, Find(document, MarkdownKind.Link).Length);
            StringAssert.Contains(string.Concat(Find(document, MarkdownKind.Text).Select(node => node.Value)), "[bad](unfinished");
        }

        /// <summary>
        /// Checks delimiter runs and quoted code use literal source content.
        /// </summary>
        [TestMethod]
        public void Parse_CodeRunsAndTildeFence_MatchDelimiters()
        {
            var document = new MarkdownParser().Parse("``a ` b``\n\n~~~ text\nx\n```\ny\n~~~~\n");
            Assert.AreEqual("a ` b", Find(document, MarkdownKind.InlineCode).Single().Value);
            Assert.AreEqual("x\n```\ny\n", Find(document, MarkdownKind.FencedCode).Single().Value);
        }

        /// <summary>
        /// Checks excessively deep containers recover as literal content.
        /// </summary>
        [TestMethod]
        public void Parse_DeepQuotes_StopsRecursingAndKeepsRemainingText()
        {
            var document = new MarkdownParser().Parse(string.Concat(Enumerable.Repeat("> ", 80)) + "text");
            Assert.AreEqual(64, Find(document, MarkdownKind.BlockQuote).Length);
            StringAssert.Contains(Find(document, MarkdownKind.Text).Single().Value!, "text");
        }

        /// <summary>
        /// Checks independent reusable state and argument validation.
        /// </summary>
        [TestMethod]
        public void Parse_ReusedParser_ProducesIndependentDocuments()
        {
            var parser = new MarkdownParser();
            var first = parser.Parse("# First");
            var second = parser.Parse("plain");
            Assert.AreEqual(1, Find(first, MarkdownKind.Heading).Length);
            Assert.AreEqual(0, Find(second, MarkdownKind.Heading).Length);
            Assert.ThrowsExactly<ArgumentNullException>(() => parser.Parse(null!));
        }

        /// <summary>
        /// Checks simultaneous calls have independent parse state.
        /// </summary>
        [TestMethod]
        public async Task Parse_ConcurrentCalls_ProduceIndependentTrees()
        {
            var parser = new MarkdownParser();
            var results = await Task.WhenAll(Enumerable.Range(0, 16).Select(index => Task.Run(() =>
                parser.Parse($"# Heading {index}\n\n**item {index}** :joy:"))));
            for (int i = 0; i < results.Length; i++)
            {
                Assert.AreEqual($"Heading {i}", Find(results[i], MarkdownKind.Heading).Single().Children.Single().Value);
                Assert.AreEqual($"item {i}", Find(results[i], MarkdownKind.Bold).Single().Children.Single().Value);
                Assert.AreEqual(":joy:", Find(results[i], MarkdownKind.Emoji).Single().Value);
            }
        }

        /// <summary>
        /// Checks concurrent parses retain independent source offsets and line endings.
        /// </summary>
        [TestMethod]
        public async Task Parse_ConcurrentDifferentSources_PreservesSourceLocations()
        {
            var parser = new MarkdownParser();
            var inputs = Enumerable.Range(1, 24)
                .Select(index => new string('x', index) + (index % 2 == 0 ? "\r\n\r\n" : "\n\n") + "# Heading " + index)
                .ToArray();
            var documents = await Task.WhenAll(inputs.Select(input => Task.Run(() => parser.Parse(input))));

            for (int i = 0; i < inputs.Length; i++)
            {
                var heading = Find(documents[i], MarkdownKind.Heading).Single();
                Assert.AreEqual(inputs[i], documents[i].Source);
                Assert.AreEqual(inputs[i].IndexOf('#'), heading.Span.Start);
                Assert.AreEqual(3, heading.Span.Line);
                Assert.AreEqual(1, heading.Span.Column);
                Assert.AreEqual("Heading " + (i + 1), heading.Children.Single().Value);
            }
        }
    }
}
