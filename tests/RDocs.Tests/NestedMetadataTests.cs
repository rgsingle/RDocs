using System.Text;
using RDocs;

namespace RDocs.Tests;

/// <summary>Exercises nested sequences and bounded recursive template imports.</summary>
[TestClass]
public sealed class NestedMetadataTests
{
    /// <summary>Renders arbitrary-depth descendants through explicit recursive arguments.</summary>
    [TestMethod]
    public void RendersRecursiveHierarchyAndScopes()
    {
        string source = """
            pages:
              - title: Top & root
                children:
                  - title: Child
                    children:
                      - title: Grandchild
                        children:
                          - title: Deep
              - title: Other
            node: outer
            ---
            {% IMPORT nodes WITH pages %}{{ node }}
            """;
        const string body = "{% FOREACH node IN pages %}[{{ node.title }}{% IF node.children %}" +
            "{% IMPORT nodes WITH node.children AS pages %}{% ENDIF %}]{% ENDFOREACH %}";
        Document document = new YamlParser().ParseDocument(source, "hierarchy.rdoc");
        var templates = new Dictionary<string, Template> { ["nodes"] = new("nodes", "nodes.rdoc", body) };
        Assert.AreEqual("[Top &amp; root[Child[Grandchild[Deep]]]][Other]outer",
            new TemplateRenderer().Render(document, templates).TrimEnd());
    }

    /// <summary>Supports nested loops, scalar lists, false missing fields and defined checks.</summary>
    [TestMethod]
    public void RendersNestedLoopsAndConditions()
    {
        string source = """
            pages:
              - title: A
                children:
                  - title: B
                    tags:
                      - one
                      - two
            ---
            {% FOREACH page IN pages %}{% IF page.children %}{% FOREACH child IN page.children %}{{ child.title }}:{% FOREACH tag IN child.tags %}{{ tag }}{% ENDFOREACH %}{% IFDEFINED child.missing %}bad{% ELSE %}!{% ENDIF %}{% ENDFOREACH %}{% ENDIF %}{% ENDFOREACH %}
            """;
        Document document = new YamlParser().ParseDocument(source);
        Assert.AreEqual("B:onetwo!", new TemplateRenderer().Render(document, new Dictionary<string, Template>()).TrimEnd());
    }

    /// <summary>Rejects missing, scalar and interpolated sequence references with locations.</summary>
    [TestMethod]
    [DataRow("{% FOREACH child IN page.missing %}{% ENDFOREACH %}", "Missing variable")]
    [DataRow("{% FOREACH child IN page.title %}{% ENDFOREACH %}", "not a sequence")]
    [DataRow("{{ page.children }}", "not a string")]
    [DataRow("{% IMPORT part WITH page.missing AS pages %}", "Missing variable")]
    public void ReportsNestedReferenceErrors(string statement, string message)
    {
        string source = "pages:\n  - title: A\n    children:\n      - title: B\n---\n{% FOREACH page IN pages %}" +
            statement + "{% ENDFOREACH %}";
        Document document = new YamlParser().ParseDocument(source, "nested.rdoc");
        var templates = new Dictionary<string, Template> { ["part"] = new("part", "part.rdoc", "") };
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(document, templates));
        StringAssert.Contains(error.Message, message);
        Assert.AreEqual("nested.rdoc", error.SourcePath);
        Assert.AreEqual(6, error.Line);
    }

    /// <summary>Rejects unchanged explicit recursion and implicit mutual cycles.</summary>
    [TestMethod]
    [DataRow("{% IMPORT nodes WITH pages %}")]
    [DataRow("{% IMPORT nodes %}")]
    public void RejectsUnproductiveRecursion(string body)
    {
        Document document = new YamlParser().ParseDocument("pages:\n  - title: A\n---\n{% IMPORT nodes WITH pages %}", "input");
        var templates = new Dictionary<string, Template> { ["nodes"] = new("nodes", "nodes.rdoc", body) };
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(document, templates));
        StringAssert.Contains(error.Message, "Import cycle");
        Assert.AreEqual("nodes.rdoc", error.SourcePath);
    }

    /// <summary>Reports malformed nested metadata and enforces the sequence depth limit.</summary>
    [TestMethod]
    public void RejectsInvalidAndOverdeepSequences()
    {
        string[] invalid =
        {
            "pages:\n  - title: A\n    children:\n      - title: B\n      - scalar\n---\n",
            "pages:\n  - title: A\n    children:\n      - title: B\n    children:\n      - title: C\n---\n",
            "pages:\n  - title: A\n    children:\n---\n"
        };
        foreach (string source in invalid)
        {
            var error = Assert.ThrowsExactly<RDocsFormatException>(() => new YamlParser().ParseDocument(source, "input"));
            Assert.AreEqual("input", error.SourcePath);
            Assert.IsTrue(error.Line > 0);
        }
        var text = new StringBuilder("pages:\n");
        for (int i = 0; i < 65; i++)
        {
            text.Append(' ', 2 + i * 4).Append("- title: x\n");
            if (i < 64) text.Append(' ', 4 + i * 4).Append("children:\n");
        }
        text.Append("---\n");
        var depth = Assert.ThrowsExactly<RDocsFormatException>(() => new YamlParser().ParseDocument(text.ToString(), "deep"));
        StringAssert.Contains(depth.Message, "nesting limit");
    }

    /// <summary>Limits even non-cyclic chains of imports to a bounded call depth.</summary>
    [TestMethod]
    public void RejectsExcessiveImportDepth()
    {
        var templates = new Dictionary<string, Template>();
        for (int i = 0; i < 65; i++)
            templates.Add("t" + i, new Template("t" + i, "templates", i == 64 ? "end" : "{% IMPORT t" + (i + 1) + " %}"));
        Document document = new YamlParser().ParseDocument("---\n{% IMPORT t0 %}");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(document, templates));
        StringAssert.Contains(error.Message, "Import depth limit");
    }

    /// <summary>Renders the maximum supported nested sequence and import depth.</summary>
    [TestMethod]
    public void RendersAtDepthLimit()
    {
        var source = new StringBuilder("pages:\n");
        for (int i = 0; i < 64; i++)
        {
            source.Append(' ', 2 + i * 4).Append("- title: x\n");
            if (i < 63) source.Append(' ', 4 + i * 4).Append("children:\n");
        }
        source.Append("---\n{% IMPORT nodes WITH pages %}");
        const string body = "{% FOREACH node IN pages %}x{% IF node.children %}" +
            "{% IMPORT nodes WITH node.children AS pages %}{% ENDIF %}{% ENDFOREACH %}";
        var templates = new Dictionary<string, Template> { ["nodes"] = new("nodes", "nodes.rdoc", body) };
        Document document = new YamlParser().ParseDocument(source.ToString());
        Assert.AreEqual(new string('x', 64), new TemplateRenderer().Render(document, templates));
    }

    /// <summary>Requires an alias when passing an object field to an import.</summary>
    [TestMethod]
    public void DottedImportRequiresAlias()
    {
        Assert.ThrowsExactly<RDocsFormatException>(() =>
            new TemplateParser().Parse("{% IMPORT nodes WITH node.children %}", "source"));
    }

    /// <summary>Traverses descendants through mutual imports while rejecting unchanged mutual cycles.</summary>
    [TestMethod]
    public void HandlesMutualRecursion()
    {
        Document document = new YamlParser().ParseDocument(
            "pages:\n  - title: A\n    children:\n      - title: B\n        children:\n          - title: C\n---\n{% IMPORT a WITH pages %}");
        var templates = new Dictionary<string, Template>
        {
            ["a"] = new("a", "a", "{% FOREACH n IN pages %}{{ n.title }}{% IF n.children %}{% IMPORT b WITH n.children AS pages %}{% ENDIF %}{% ENDFOREACH %}"),
            ["b"] = new("b", "b", "{% FOREACH n IN pages %}{{ n.title }}{% IF n.children %}{% IMPORT a WITH n.children AS pages %}{% ENDIF %}{% ENDFOREACH %}")
        };
        Assert.AreEqual("ABC", new TemplateRenderer().Render(document, templates));
        templates["a"] = new("a", "a", "{% IMPORT b WITH pages %}");
        templates["b"] = new("b", "b", "{% IMPORT a WITH pages %}");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(document, templates));
        StringAssert.Contains(error.Message, "Import cycle");
    }

    /// <summary>Handles empty sequence fields supplied by API callers.</summary>
    [TestMethod]
    public void HandlesEmptyNestedSequence()
    {
        var fields = new Dictionary<string, MetadataValue> { ["children"] = new(true, Array.Empty<string>()) };
        var pages = new MetadataValue(true, Array.Empty<string>()) { ObjectValues = new[] { fields } };
        var document = new Document(new Dictionary<string, MetadataValue> { ["pages"] = pages }, Array.Empty<string>(),
            "{% FOREACH n IN pages %}{% IF n.children %}bad{% ELSE %}empty{% ENDIF %}" +
            "{% IFDEFINED n.children %}!{% ENDIF %}{% FOREACH c IN n.children %}bad{% ENDFOREACH %}{% ENDFOREACH %}");
        Assert.AreEqual("empty!", new TemplateRenderer().Render(document, new Dictionary<string, Template>()));
    }

    /// <summary>Allows a nested sequence as the first field of an object item.</summary>
    [TestMethod]
    public void ReadsSequenceAsFirstObjectField()
    {
        Document document = new YamlParser().ParseDocument(
            "pages:\n  - children:\n      - title: Child\n    title: Parent\n---\n" +
            "{% FOREACH n IN pages %}{{ n.title }}{% FOREACH c IN n.children %}{{ c.title }}{% ENDFOREACH %}{% ENDFOREACH %}");
        Assert.AreEqual("ParentChild", new TemplateRenderer().Render(document, new Dictionary<string, Template>()));
    }

    /// <summary>Bounds combined nested blocks and imports before exhausting the call stack.</summary>
    [TestMethod]
    public void RejectsExcessiveCombinedRenderDepth()
    {
        string opening = string.Concat(Enumerable.Repeat("{% IF flag %}", 100));
        string closing = string.Concat(Enumerable.Repeat("{% ENDIF %}", 100));
        var templates = new Dictionary<string, Template>();
        for (int i = 0; i < 3; i++)
            templates.Add("t" + i, new Template("t" + i, "templates",
                opening + (i == 2 ? "end" : "{% IMPORT t" + (i + 1) + " %}") + closing));
        Document document = new YamlParser().ParseDocument("flag: yes\n---\n{% IMPORT t0 %}");
        var error = Assert.ThrowsExactly<RDocsFormatException>(() => new TemplateRenderer().Render(document, templates));
        StringAssert.Contains(error.Message, "Render nesting limit");
    }
}
