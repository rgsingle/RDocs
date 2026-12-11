using RDocs.Core.Parsing.Markdown;

namespace RDocs.Tests.Core
{
    /// <summary>
    /// Exercises the owned Markdown syntax tree and documented recovery behavior.
    /// </summary>
    [TestClass]
    public sealed class MarkdownParserTests
    {
        /// <summary>Parses ordered steps and keeps code-fenced markers literal.</summary>
        [TestMethod]
        public void Parse_Procedure_PreservesStepsAndFencedMarkers()
        {
            const string source = ":::procedure Setup\r\n:::step First\r\nRun **this**.\r\n\r\n```\r\n:::endstep\r\n```\r\n:::endstep\r\n:::step Second\r\nDone.\r\n:::endstep\r\n:::endprocedure";
            var document = new MarkdownParser().Parse(source);
            Assert.AreEqual(0, document.Diagnostics.Count);
            var procedure = Find(document, MarkdownKind.Procedure).Single();
            Assert.AreEqual(2, procedure.Children.Count(node => node.Kind == MarkdownKind.ProcedureStep));
            Assert.AreEqual("Setup", procedure.Children[0].Children[0].Value);
            Assert.AreEqual(":::endstep\r\n", Find(document, MarkdownKind.FencedCode).Single().Value);
            Assert.AreEqual(source.Length, procedure.Span.Length);
        }

        /// <summary>Exposes generic container boundaries for a procedure and its steps in nested Markdown.</summary>
        [TestMethod]
        public void Parse_ProcedureContainers_ExposeOriginalDirectiveSpans()
        {
            const string source = "Before\r\n\r\n> :::procedure Setup\r\n> :::step First\r\n> Content\r\n> :::endstep\r\n> :::endprocedure\r\n";
            var document = new MarkdownParser().Parse(source);
            Assert.AreEqual(0, document.Diagnostics.Count);
            var procedure = (MarkdownProcedureNode)Find(document, MarkdownKind.Procedure).Single();
            var step = (MarkdownExtensionContainerNode)Find(document, MarkdownKind.ProcedureStep).Single();
            Assert.AreEqual("procedure", procedure.Name);
            Assert.AreEqual("step", step.Name);
            Assert.AreEqual(":::procedure Setup", source.Substring(procedure.OpeningSpan.Start, procedure.OpeningSpan.Length));
            Assert.AreEqual(":::endprocedure", source.Substring(procedure.ClosingSpan.Start, procedure.ClosingSpan.Length));
            Assert.AreEqual(":::step First", source.Substring(step.OpeningSpan.Start, step.OpeningSpan.Length));
            Assert.AreEqual(":::endstep", source.Substring(step.ClosingSpan.Start, step.ClosingSpan.Length));
            Assert.AreEqual(3, procedure.OpeningSpan.Line);
            Assert.AreEqual(3, procedure.OpeningSpan.Column);
            Assert.AreEqual(6, step.ClosingSpan.Line);
            Assert.AreEqual(procedure.ClosingSpan.Start + procedure.ClosingSpan.Length,
                procedure.Span.Start + procedure.Span.Length);
        }

        /// <summary>Recovers from mismatched nested closers without consuming a later valid container.</summary>
        [TestMethod]
        public void Parse_MismatchedExtensionCloser_RecoversAtNextProcedure()
        {
            const string source = ":::procedure Broken\n:::step First\ntext\n:::endprocedure\n\n" +
                ":::procedure Good\n:::step Done\nok\n:::endstep\n:::endprocedure";
            var document = new MarkdownParser().Parse(source);
            Assert.AreEqual(1, document.Diagnostics.Count);
            StringAssert.Contains(document.Diagnostics[0].Message, "endprocedure");
            Assert.AreEqual(1, document.Diagnostics[0].Span.Line);
            Assert.AreEqual("Good", Find(document, MarkdownKind.Procedure).Single().Children[0].Children[0].Value);
        }

        /// <summary>Leaves unregistered directives literal even inside a registered container.</summary>
        [TestMethod]
        public void Parse_UnregisteredExtension_IsOrdinaryMarkdown()
        {
            const string source = ":::future Outer\n\n:::procedure\n:::step First\n:::future Inner\n:::endfuture\n:::endstep\n:::endprocedure";
            var document = new MarkdownParser().Parse(source);
            Assert.AreEqual(0, document.Diagnostics.Count);
            var procedure = Find(document, MarkdownKind.Procedure).Single();
            string text = string.Concat(All(document.Blocks).Where(node => node.Kind == MarkdownKind.Text).Select(node => node.Value));
            StringAssert.Contains(text, ":::future Outer");
            StringAssert.Contains(text, ":::future Inner");
            Assert.AreEqual(1, procedure.Children.Count(node => node.Kind == MarkdownKind.ProcedureStep));
        }

        /// <summary>Rejects whitespace-only steps without losing a following valid procedure.</summary>
        [TestMethod]
        public void Parse_WhitespaceOnlyStep_ReportsDiagnosticAndRecovers()
        {
            var document = new MarkdownParser().Parse(":::procedure\n:::step   \n   \n:::endstep\n:::endprocedure\n\n" +
                ":::procedure Valid\n:::step One\nok\n:::endstep\n:::endprocedure");
            Assert.AreEqual(1, document.Diagnostics.Count);
            StringAssert.Contains(document.Diagnostics[0].Message, "title or body");
            Assert.AreEqual("Valid", Find(document, MarkdownKind.Procedure).Single().Children[0].Children[0].Value);
        }

        /// <summary>Keeps the unclosed-container diagnostic after a valid child has closed.</summary>
        [TestMethod]
        public void Parse_UnclosedProcedureAfterStep_ReportsMeaningfulDiagnostic()
        {
            var document = new MarkdownParser().Parse(":::procedure\n:::step First\nbody\n:::endstep");
            Assert.AreEqual(1, document.Diagnostics.Count);
            StringAssert.Contains(document.Diagnostics[0].Message, "Unclosed procedure");
        }

        /// <summary>Reports incomplete procedures and recovers at a later complete procedure.</summary>
        [TestMethod]
        public void Parse_MalformedProcedure_ReportsAndRecovers()
        {
            var document = new MarkdownParser().Parse(":::procedure Broken\n:::step First\ntext\n:::procedure Good\n:::step Done\nok\n:::endstep\n:::endprocedure");
            Assert.AreEqual(1, document.Diagnostics.Count);
            Assert.AreEqual(1, document.Diagnostics[0].Span.Line);
            Assert.AreEqual("Good", Find(document, MarkdownKind.Procedure).Single().Children[0].Children[0].Value);
            StringAssert.Contains(string.Concat(Find(document, MarkdownKind.Text).Select(node => node.Value)), "Broken");
        }

        /// <summary>Leaves escaped and fenced procedure syntax as ordinary Markdown.</summary>
        [TestMethod]
        public void Parse_ProcedureMarkersInCodeOrEscaped_AreLiteral()
        {
            var document = new MarkdownParser().Parse("\\:::procedure Example\n\n```\n:::procedure hidden\n```\n");
            Assert.AreEqual(0, Find(document, MarkdownKind.Procedure).Length);
            Assert.AreEqual(0, document.Diagnostics.Count);
        }

        /// <summary>Parses quoted procedures and ignores marker-shaped content in a list item.</summary>
        [TestMethod]
        public void Parse_ProcedureInQuote_PreservesNestedListContent()
        {
            const string input = "> :::procedure Setup\n> :::step Run\n> - instruction\n>   :::endstep\n> :::endstep\n> :::endprocedure";
            var document = new MarkdownParser().Parse(input);
            Assert.AreEqual(0, document.Diagnostics.Count);
            Assert.AreEqual(1, Find(document, MarkdownKind.ProcedureStep).Length);
            var item = Find(document, MarkdownKind.ListItem).Single();
            StringAssert.Contains(string.Concat(All(item.Children).Select(node => node.Value)), ":::endstep");
            Assert.AreEqual(1, Find(document, MarkdownKind.Procedure).Single().Span.Line);
        }

        /// <summary>Rejects empty and nested procedures with source-located diagnostics.</summary>
        [TestMethod]
        public void Parse_InvalidProcedures_ReportsDiagnostics()
        {
            var parser = new MarkdownParser();
            Assert.AreEqual(1, parser.Parse(":::procedure\n:::endprocedure").Diagnostics.Count);
            Assert.AreEqual(1, parser.Parse(":::procedure\n:::step\n:::endstep\n:::endprocedure").Diagnostics.Count);
            var nested = parser.Parse(":::procedure\n:::step Outer\n> :::procedure Inner\n> :::step S\n> text\n> :::endstep\n> :::endprocedure\n:::endstep\n:::endprocedure");
            Assert.AreEqual(1, nested.Diagnostics.Count);
            Assert.AreEqual(0, Find(nested, MarkdownKind.Procedure).Length);
        }

        /// <summary>Starts a procedure after prose and resumes normal blocks after its closer.</summary>
        [TestMethod]
        public void Parse_ProcedureBetweenParagraphs_PreservesNeighbors()
        {
            var document = new MarkdownParser().Parse("Before\n:::procedure\n:::step Only\nText\n:::endstep\n:::endprocedure\nAfter");
            Assert.AreEqual(0, document.Diagnostics.Count);
            CollectionAssert.AreEqual(
                new[] { MarkdownKind.Paragraph, MarkdownKind.Procedure, MarkdownKind.Paragraph },
                document.Blocks.Select(node => node.Kind).ToArray());
            Assert.AreEqual("After", document.Blocks[2].Children[0].Value);
        }

        /// <summary>Parses independent procedures concurrently without sharing state.</summary>
        [TestMethod]
        public async Task Parse_ProceduresConcurrently_KeepTheirTitles()
        {
            var parser = new MarkdownParser();
            var documents = await Task.WhenAll(Enumerable.Range(0, 12).Select(index => Task.Run(() =>
                parser.Parse($":::procedure P{index}\n:::step S\nbody\n:::endstep\n:::endprocedure"))));
            for (int i = 0; i < documents.Length; i++)
            {
                Assert.AreEqual(0, documents[i].Diagnostics.Count);
                Assert.AreEqual($"P{i}", Find(documents[i], MarkdownKind.Procedure).Single().Children[0].Children[0].Value);
            }
        }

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
