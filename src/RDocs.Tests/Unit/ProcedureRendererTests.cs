using RDocs.Core.Parsing.Markdown;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Tests.Unit
{
    /// <summary>Exercises procedure extension behavior in isolation.</summary>
    [TestClass]
    [TestCategory("Unit")]
    public sealed class ProcedureRendererTests
    {
        private static readonly string _templates = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "RDocs.Core", "Rendering", "HTML", "Templates");

        /// <summary>Renders every step and links each nonfinal step to the next.</summary>
        [TestMethod]
        public void Render_Procedure_RendersVisibleStepsAndNextTarget()
        {
            string html = Render(":::procedure Setup\n:::step First\n**One**\n:::endstep\n:::step Second\nTwo\n:::endstep\n:::endprocedure");
            StringAssert.Contains(html, "<ol class=\"rdoc-procedure-steps\">");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "<strong>One</strong>");
            StringAssert.Contains(html, "data-rdocs-procedure");
            StringAssert.Contains(html, "data-rdocs-step");
            StringAssert.Contains(html, "data-rdocs-next=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Next</button>");
            Assert.AreEqual(1, html.Split("data-rdoc-next=").Length - 1);
        }

        /// <summary>Renders input labels safely with unique control IDs and validation metadata.</summary>
        [TestMethod]
        public void Render_ProcedureInputs_EncodesLabelsAndEmitsRequiredControls()
        {
            string source = ":::procedure Setup\n:::step First\n" +
                ":::input type=\"checkbox\" label=\"Guard <fitted>\"\n" +
                ":::input type=\"number\" label=\"Voltage\" validate=\"value >= 10\"\n" +
                ":::input type=\"string\" label=\"Serial\" pass=\"^SN-[0-9]+$\"\n" +
                ":::input type=\"file\" label=\"Log\" required=\"false\" fail=\"FAIL\"\n" +
                ":::endstep\n:::step Next\nfinished\n:::endstep\n:::endprocedure";
            string html = Render(source);
            StringAssert.Contains(html, "Guard &lt;fitted&gt;");
            StringAssert.Contains(html, "data-rdocs-input");
            StringAssert.Contains(html, "data-rdocs-config=");
            StringAssert.Contains(html, "required aria-required=\"true\"");
            StringAssert.Contains(html, "aria-required=\"false\"");
            StringAssert.Contains(html, "Validation requires JavaScript.");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" disabled hidden>Next</button>");
            StringAssert.Contains(html, "accept=\".txt,.log,text/plain\"");
            Assert.AreEqual(4, html.Split("data-rdocs-input ", StringSplitOptions.None).Length - 1);
            Assert.AreEqual(4, html.Split("id=\"rdoc-procedure-input-", StringSplitOptions.None).Length - 1);
        }

        /// <summary>Reports invalid input syntax at its evaluated directive line during HTML rendering.</summary>
        [TestMethod]
        public void Render_InvalidProcedureInput_ReportsEvaluatedLocation()
        {
            string source = ":::procedure P\n:::step S\n:::input type=\"number\" label=\"N\" validate=\"value + true\"\n:::endstep\n:::endprocedure";
            var error = Assert.ThrowsExactly<FormatException>(() =>
                new MarkdownRenderer(new MarkdownParser().Parse(source), _templates).Render());
            StringAssert.Contains(error.Message, "evaluated line 3");
            StringAssert.Contains(error.Message, "Operator '+'");
        }

        /// <summary>Keeps ordinary Markdown fragments free of extension markup.</summary>
        [TestMethod]
        public void Render_OrdinaryMarkdown_ProducesUnchangedFragment()
        {
            string html = Render("# Heading\n\nPlain **text**.");
            Assert.AreEqual("<h1>Heading</h1><p>Plain <strong>text</strong>.</p>", html);
            Assert.IsFalse(html.Contains("data-rdocs-", StringComparison.Ordinal));
        }

        /// <summary>Uses distinct IDs for procedures and existing heading IDs in a page.</summary>
        [TestMethod]
        public void Render_Procedures_AvoidHeadingAndStepIdCollisions()
        {
            var document = new MarkdownParser().Parse("# Heading {#rdoc-procedure-step-1}\n\n" +
                ":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure\n\n" +
                ":::procedure\n:::step Third\nthree\n:::endstep\n:::endprocedure");
            string html = new MarkdownRenderer(document, _templates).Render();
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-2\"");
            StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-3\"");
            StringAssert.Contains(html, "id=\"rdoc-procedure-step-4\"");
            Assert.AreEqual(1, html.Split("<script src=\"rdocs.js\" defer>").Length - 1);
            Assert.IsFalse(html.Contains("function targetFor", StringComparison.Ordinal));
        }

        /// <summary>Rejects malformed procedures rather than silently dropping diagnostics.</summary>
        [TestMethod]
        public void Render_MalformedProcedure_ReportsEvaluatedLocation()
        {
            var document = new MarkdownParser().Parse("text\n\n:::procedure Bad\n:::step One\nbody");
            var exception = Assert.ThrowsExactly<FormatException>(() => new MarkdownRenderer(document, _templates).Render());
            StringAssert.Contains(exception.Message, "evaluated line 3");
        }

        /// <summary>Preserves older page overrides without enabling nonfunctional controls.</summary>
        [TestMethod]
        public void Render_ProcedureWithOldPage_KeepsNextHidden()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title>{{body}}");
                var document = new MarkdownParser().Parse(":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                string html = new MarkdownRenderer(document, directory).Render();
                StringAssert.Contains(html, "hidden>Next</button>");
                Assert.IsFalse(html.Contains("<script", StringComparison.Ordinal));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Supports procedure component overrides and the optional page script placeholder.</summary>
        [TestMethod]
        public void Render_Procedure_CustomComponentsAndPageAreUsed()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "page.html"), "<title>{{title}}</title>{{body}}<script src=\"{{assetBasePath}}rdocs.js\" defer></script>");
                File.WriteAllText(Path.Combine(directory, "procedure.html"), "<section data-rdoc-procedure>{{title}}<ol>{{children}}</ol></section>");
                File.WriteAllText(Path.Combine(directory, "procedure-step.html"), "<li data-rdoc-step{{idAttribute}} tabindex=\"-1\">{{title}}{{children}}{{next}}</li>");
                File.WriteAllText(Path.Combine(directory, "procedure-title.html"), "<header>{{children}}</header>");
                File.WriteAllText(Path.Combine(directory, "procedure-step-title.html"), "<h3>{{children}}</h3>");
                File.WriteAllText(Path.Combine(directory, "procedure-next.html"), "<button type=\"button\" data-rdoc-next=\"{{targetId}}\" hidden>Continue</button>");
                var document = new MarkdownParser().Parse(":::procedure <Setup>\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                string html = new MarkdownRenderer(document, directory, assetBasePath: "../assets/").Render();
                StringAssert.Contains(html, "<section data-rdoc-procedure>");
                StringAssert.Contains(html, "<header>&lt;Setup&gt;</header>");
                StringAssert.Contains(html, "<h3>First</h3>");
                StringAssert.Contains(html, "data-rdoc-next=\"rdoc-procedure-step-2\" hidden>Continue</button>");
                StringAssert.Contains(html, "<script src=\"../assets/rdocs.js\" defer></script>");
                Assert.IsFalse(html.Contains("function targetFor", StringComparison.Ordinal));
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Renders an isolated step as a non-navigating extension fragment.</summary>
        [TestMethod]
        public void Render_StandaloneStep_HasIdAndNoNextControl()
        {
            var document = new MarkdownParser().Parse(":::procedure\n:::step First\nbody\n:::endstep\n:::endprocedure");
            MarkdownNode step = document.Blocks[0].Children.Single(node => node.Kind == MarkdownKind.ProcedureStep);
            string html = new MarkdownNodeRenderer(_templates).Render(step);
            StringAssert.Contains(html, "data-rdoc-step id=\"rdoc-procedure-step-1\"");
            StringAssert.Contains(html, "body");
            Assert.IsFalse(html.Contains("data-rdoc-next", StringComparison.Ordinal));
        }

        /// <summary>Rejects an extension with no registered HTML component.</summary>
        [TestMethod]
        public void Render_UnregisteredExtension_FailsExplicitly()
        {
            var span = new MarkdownSpan(0, 0, 1, 1);
            var node = new MarkdownExtensionContainerNode(MarkdownKind.ExtensionContainer, "unknown",
                span, span, span, Array.Empty<MarkdownNode>());
            var error = Assert.ThrowsExactly<InvalidOperationException>(() => new MarkdownNodeRenderer(_templates).Render(node));
            StringAssert.Contains(error.Message, "unknown");
        }

        /// <summary>Validates placeholders on the independently overridable navigation component.</summary>
        [TestMethod]
        public void Render_ProcedureNextWithInvalidPlaceholder_Fails()
        {
            string directory = Path.Combine(Path.GetTempPath(), "rdocs-render-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "procedure-next.html"), "<button>{{children}}</button>");
                var document = new MarkdownParser().Parse(":::procedure\n:::step First\none\n:::endstep\n:::step Second\ntwo\n:::endstep\n:::endprocedure");
                var error = Assert.ThrowsExactly<FormatException>(() => new MarkdownNodeRenderer(directory).Render(document.Blocks[0]));
                StringAssert.Contains(error.Message, "procedure-next.html");
            }
            finally { Directory.Delete(directory, true); }
        }

        /// <summary>Renders the parsed procedure as a fragment.</summary>
        private static string Render(string source)
        {
            var renderer = new MarkdownNodeRenderer(_templates);
            return string.Concat(new MarkdownParser().Parse(source).Blocks.Select(renderer.Render));
        }
    }
}
