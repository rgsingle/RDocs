using RDocs.Core.Parsing.Markdown;

namespace RDocs.Tests.Unit
{
    /// <summary>Exercises procedure extension behavior in isolation.</summary>
    [TestClass]
    [TestCategory("Unit")]
    public sealed class ProcedureParserTests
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
            Assert.IsNull(procedure.Value);
            Assert.IsNull(procedure.Info);
            Assert.IsNull(step.Value);
            Assert.IsNull(step.Info);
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

        /// <summary>Enumerates nodes recursively in document order.</summary>
        private static IEnumerable<MarkdownNode> All(IEnumerable<MarkdownNode> nodes)
        {
            foreach (MarkdownNode node in nodes)
            {
                yield return node;
                foreach (MarkdownNode child in All(node.Children)) yield return child;
            }
        }

        /// <summary>Finds all nodes of one syntax kind.</summary>
        private static MarkdownNode[] Find(MarkdownDocument document, MarkdownKind kind) =>
            All(document.Blocks).Where(node => node.Kind == kind).ToArray();
    }
}
