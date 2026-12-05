using RDocs.Core.Projects;
using RDocs.Core.Rendering;

namespace RDocs.Tests.CLI
{
    /// <summary>Exercises project-authored sidebar rendering and its compatibility boundaries.</summary>
    [TestClass]
    public sealed class SidebarNavigationBuildTests
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rdocs-sidebar-build-" + Guid.NewGuid().ToString("N"));

        /// <summary>Copies the sidebar fixture and canonical templates into an isolated directory.</summary>
        [TestInitialize]
        public void SetUp()
        {
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SidebarNavigation"), _root);
            CopyDirectory(Path.Combine(AppContext.BaseDirectory, "templates"), Path.Combine(_root, "templates"));
        }

        /// <summary>Removes the isolated sidebar fixture.</summary>
        [TestCleanup]
        public void TearDown()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        /// <summary>Gets the copied project file path.</summary>
        private string ProjectPath => Path.Combine(_root, "project.yaml");

        /// <summary>Gets the copied output directory.</summary>
        private string Output => Path.Combine(_root, "output");

        /// <summary>Uses authored order and URLs consistently on root and nested pages.</summary>
        [TestMethod]
        public void Build_SidebarUsesAuthoredOrderUrlsAndEscaping()
        {
            Build();

            string root = File.ReadAllText(Path.Combine(Output, "index.html"));
            string nested = File.ReadAllText(Path.Combine(Output, "nested", "start.html"));
            string navigation = GetSidebar(root);
            Assert.AreEqual(navigation, GetSidebar(nested));
            StringAssert.Contains(navigation, "<li><a href=\"/reference/api.html?filter=all&amp;view=&quot;full&quot;\">API &amp; &lt;Reference&gt;</a><ul class=\"rdocs-sidebar-children\">");
            StringAssert.Contains(navigation, "<ul class=\"rdocs-sidebar-children\"><li><a href=\"/reference/index.html\">API overview</a></li>");
            StringAssert.Contains(navigation, "<li><a href=\"/reference/details.html\">API details</a></li>");
            StringAssert.Contains(navigation, "<li><a href=\"/index.html?from=sidebar\">Home</a></li>");
            StringAssert.Contains(navigation, "<li><a>Unsafe scheme</a></li>");
            StringAssert.Contains(navigation, "<li><a>Whitespace URL</a></li>");
            StringAssert.Contains(navigation, "<li><a>Backslash URL</a></li>");
            Assert.IsTrue(navigation.IndexOf("API &amp;", StringComparison.Ordinal) < navigation.IndexOf(">Home</a>", StringComparison.Ordinal));
            Assert.IsFalse(navigation.Contains("javascript:", StringComparison.Ordinal));
            Assert.IsFalse(navigation.Contains("bad path.html", StringComparison.Ordinal));
            Assert.IsFalse(navigation.Contains("bad\\path.html", StringComparison.Ordinal));
            Assert.IsFalse(navigation.Contains("aria-current", StringComparison.Ordinal));
        }

        /// <summary>Preserves project data scope, custom shells, raw output, and copied asset bytes.</summary>
        [TestMethod]
        public void Build_ProjectDataIncludesAndOutputsRemainCompatible()
        {
            RDocProject project = RDocProject.Load(ProjectPath);
            Assert.IsTrue(project.Data.ContainsKey("sidebarNavigation"));
            Assert.AreEqual(5, project.SidebarNavigation.Count);
            Assert.AreEqual("API & <Reference>", project.SidebarNavigation[0].Label);
            Assert.AreEqual(2, project.SidebarNavigation[0].Children.Count);
            Assert.AreEqual("API overview", project.SidebarNavigation[0].Children[0].Label);
            Assert.ThrowsExactly<NotSupportedException>(() => ((IList<SidebarNavigationItem>)project.SidebarNavigation).Clear());

            Build();

            string nested = File.ReadAllText(Path.Combine(Output, "nested", "start.html"));
            StringAssert.Contains(nested, "<p>project|child:project</p>");
            string legacy = File.ReadAllText(Path.Combine(Output, "legacy.html"));
            Assert.IsFalse(legacy.Contains("rdocs-sidebar-navigation", StringComparison.Ordinal));
            StringAssert.Contains(legacy, "<html><title>Legacy shell</title><body>");
            string custom = File.ReadAllText(Path.Combine(Output, "custom.html"));
            StringAssert.Contains(custom, "<aside><nav class=\"rdocs-sidebar-navigation\"");
            Assert.AreEqual("Raw output", File.ReadAllText(Path.Combine(Output, "notes.md")).Trim());
            CollectionAssert.AreEqual(
                File.ReadAllBytes(Path.Combine(_root, "content", "static", "nested", "notice.txt")),
                File.ReadAllBytes(Path.Combine(Output, "assets", "nested", "notice.txt")));
        }

        /// <summary>Rejects malformed sidebar data with the exact project-data location.</summary>
        [TestMethod]
        [DataRow("sidebarNavigation: false\n", "project.data.sidebarNavigation must be a YAML sequence.")]
        [DataRow("sidebarNavigation:\n  - label: Home\n", "project.data.sidebarNavigation[0].url must be a non-empty string.")]
        [DataRow("sidebarNavigation:\n  - url: /index.html\n", "project.data.sidebarNavigation[0].label must be a non-empty string.")]
        [DataRow("sidebarNavigation:\n  - label: Home\n    url: /index.html\n    active: true\n", "project.data.sidebarNavigation[0] contains unsupported property 'active'.")]
        [DataRow("sidebarNavigation:\n  - Home\n", "project.data.sidebarNavigation[0] must be a YAML mapping.")]
        [DataRow("sidebarNavigation:\n  - label: \"\"\n    url: /index.html\n", "project.data.sidebarNavigation[0].label must be a non-empty string.")]
        [DataRow("sidebarNavigation:\n  - label: Home\n    url: /index.html\n    children: false\n", "project.data.sidebarNavigation[0].children must be a YAML sequence.")]
        [DataRow("sidebarNavigation:\n  - label: Home\n    url: /index.html\n    children:\n      - label: Child\n        url: /child.html\n        children:\n          - label: Deep\n            url: /deep.html\n", "project.data.sidebarNavigation[0].children[0] contains unsupported property 'children'.")]
        public void Load_InvalidSidebarData_ReportsItsLocation(string sidebarData, string expectedMessage)
        {
            WriteProject("data:\n" + Indent(sidebarData, 2));

            var error = Assert.ThrowsExactly<InvalidDataException>(() => RDocProject.Load(ProjectPath));

            StringAssert.Contains(error.Message, expectedMessage);
        }

        /// <summary>Loads absent and empty lists without requiring sidebar components or changing shell output.</summary>
        [TestMethod]
        public void Build_AbsentOrEmptySidebar_DoesNotReadSidebarComponents()
        {
            string wrapper = Path.Combine(_root, "templates", "sidebar-navigation.html");
            string item = Path.Combine(_root, "templates", "sidebar-navigation-item.html");
            File.WriteAllText(wrapper, "{{invalid}}");
            File.WriteAllText(item, "{{invalid}}");

            WriteMinimalProject(string.Empty);
            Build();
            string absent = File.ReadAllText(Path.Combine(Output, "index.html"));
            Assert.IsFalse(absent.Contains("rdocs-sidebar-navigation", StringComparison.Ordinal));

            WriteMinimalProject("data:\n  sidebarNavigation:\n");
            Build();
            string empty = File.ReadAllText(Path.Combine(Output, "index.html"));
            Assert.AreEqual(absent, empty);
        }

        /// <summary>Keeps custom shells without the optional slot independent of sidebar templates.</summary>
        [TestMethod]
        public void Build_CustomShellWithoutSidebarSlot_DoesNotReadSidebarComponents()
        {
            WriteProject(
                """
                data:
                  sidebarNavigation:
                    - label: Home
                      url: /index.html
                """,
                """
                documents:
                  - input: legacy.rdoc
                    output: legacy.html
                    template: legacy-shell.html
                """);
            File.Delete(Path.Combine(_root, "templates", "sidebar-navigation.html"));
            File.Delete(Path.Combine(_root, "templates", "sidebar-navigation-item.html"));

            Build();

            string html = File.ReadAllText(Path.Combine(Output, "legacy.html"));
            Assert.IsFalse(html.Contains("rdocs-sidebar-navigation", StringComparison.Ordinal));
            StringAssert.Contains(html, "<html><title>Legacy shell</title>");
        }

        /// <summary>Leaves earlier outputs published when a later HTML page needs a missing sidebar template.</summary>
        [TestMethod]
        public void Build_MissingSidebarComponent_PreservesEarlierOutput()
        {
            WriteProject(
                """
                data:
                  sidebarNavigation:
                    - label: Home
                      url: /index.html
                """,
                """
                documents:
                  - input: raw.rdoc
                    output: first.md
                  - input: root.rdoc
                    output: index.html
                """);
            string itemPath = Path.Combine(_root, "templates", "sidebar-navigation-item.html");
            File.Delete(itemPath);

            var error = Assert.ThrowsExactly<FileNotFoundException>(() => Build());

            StringAssert.Contains(error.Message, itemPath);
            Assert.AreEqual("Raw output", File.ReadAllText(Path.Combine(Output, "first.md")).Trim());
            Assert.IsFalse(File.Exists(Path.Combine(Output, "index.html")));

            File.WriteAllText(itemPath, "<li><a>{{label}}</a></li>");
            var malformed = Assert.ThrowsExactly<FormatException>(() => Build());
            StringAssert.Contains(malformed.Message, itemPath);
        }

        /// <summary>Rejects malformed selected sidebar templates with pathful render-time errors.</summary>
        [TestMethod]
        public void Build_MalformedSidebarComponent_ReportsItsPath()
        {
            string path = Path.Combine(_root, "templates", "sidebar-navigation.html");
            File.WriteAllText(path, "<nav>{{items}}</nav>{{unknown}}");

            var error = Assert.ThrowsExactly<FormatException>(() => Build());

            StringAssert.Contains(error.Message, path);
        }

        /// <summary>Uses the unchanged standalone renderer without project sidebar context.</summary>
        [TestMethod]
        public void Render_StandaloneHtml_DoesNotReceiveProjectSidebar()
        {
            string result = RDocOutputRenderer.Render(
                Path.Combine(_root, "content", "root.rdoc"),
                Path.Combine(Output, "standalone.html"),
                new Dictionary<string, object?>(),
                Path.Combine(_root, "templates"));

            Assert.IsFalse(result.Contains("rdocs-sidebar-navigation", StringComparison.Ordinal));
            StringAssert.Contains(result, "<body><main class=\"rdoc-content\"><h1>Root page</h1></main></body>");
        }

        /// <summary>Loads and builds the isolated sidebar project.</summary>
        private void Build() => new RDocProjectBuilder(RDocProject.Load(ProjectPath)).Build();

        /// <summary>Writes a minimal project while retaining the checked-in source and template roots.</summary>
        private void WriteMinimalProject(string data)
        {
            WriteProject(data,
                """
                documents:
                  - input: root.rdoc
                    output: index.html
                """);
        }

        /// <summary>Writes project configuration sections into the isolated fixture.</summary>
        private void WriteProject(string sections, string? documents = null)
        {
            string yaml = "sourceDirectory: content\ntemplateDirectory: templates\noutputDirectory: output\n" +
                sections.TrimEnd() + "\n" +
                (documents ?? """
                documents:
                  - input: root.rdoc
                    output: index.html
                """).TrimStart() + "\n";
            File.WriteAllText(ProjectPath, yaml);
        }

        /// <summary>Indents nested YAML while preserving each line.</summary>
        private static string Indent(string value, int spaces)
        {
            string prefix = new(' ', spaces);
            return string.Join(Environment.NewLine, value.TrimEnd().Split('\n').Select(line => prefix + line.TrimEnd('\r'))) + Environment.NewLine;
        }

        /// <summary>Extracts the rendered sidebar fragment for comparison.</summary>
        private static string GetSidebar(string html)
        {
            const string opening = "<nav class=\"rdocs-sidebar-navigation\"";
            int start = html.IndexOf(opening, StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "Expected a sidebar navigation element.");
            int end = html.IndexOf("</nav>", start, StringComparison.Ordinal);
            Assert.IsTrue(end >= 0, "Expected the sidebar navigation element to close.");
            return html.Substring(start, end + "</nav>".Length - start);
        }

        /// <summary>Copies a directory tree into the isolated fixture.</summary>
        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            foreach (string child in Directory.GetDirectories(source))
                CopyDirectory(child, Path.Combine(destination, Path.GetFileName(child)));
        }
    }
}
