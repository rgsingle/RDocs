using RDocs.Core;
using System;
using System.IO;

namespace RDocs.Tests.Core;

/// <summary>
/// Verifies rendering uses the pre-parsed program and preserves template behavior.
/// </summary>
[TestClass]
public sealed class RDocRendererTests
{
    /// <summary>
    /// Verifies expressions, conditionals, loops, comments, and definitions render as documented.
    /// </summary>
    [TestMethod]
    public void Render_ControlFlowAndDefinition_ProducesExpectedOutput()
    {
        var document = new RDocDocument(
            "render.rdoc",
            "show: true\nitems:\n  - one\n  - two\n---\n{% DEFINE \"item\" %}{{ value }}{% ENDDEFINE %}{% IF show %}{% FOREACH item IN items %}{% CALL \"item\" WITH item AS value %},{% ENDFOR %}{% ELSE %}none{% ENDIF %}{# hidden #}");

        var output = new RDocEngine().Render(document);

        Assert.AreEqual("one,two,", output);
    }

    /// <summary>
    /// Verifies expression values are emitted without HTML escaping.
    /// </summary>
    [TestMethod]
    public void Render_Expression_PreservesRawOutput()
    {
        var document = new RDocDocument("escape.rdoc", "value: \"<em>raw</em>\"\n---\n{{ value }}");

        Assert.AreEqual("<em>raw</em>", new RDocEngine().Render(document));
    }

    /// <summary>
    /// Verifies delimiter text inside a string expression is not treated as a template delimiter.
    /// </summary>
    [TestMethod]
    public void Render_ClosingDelimiterInExpressionString_IsPreserved()
    {
        var document = new RDocDocument("delimiter.rdoc", "---\n{{ \"}}\" }}");

        Assert.AreEqual("}}", new RDocEngine().Render(document));
    }

    /// <summary>
    /// Verifies FOR rejects fractional loop bounds instead of rounding them.
    /// </summary>
    [TestMethod]
    public void Render_FractionalForBound_ThrowsRenderException()
    {
        var document = new RDocDocument(
            "for.rdoc",
            "count: 1.5\n---\n{% FOR index IN count %}x{% ENDFOR %}");

        var exception = Assert.ThrowsExactly<TemplateRenderException>(
            () => new RDocEngine().Render(document));

        StringAssert.Contains(exception.Message, "integer");
    }

    /// <summary>
    /// Verifies includes resolve relative to their document and render in a fresh mapped scope.
    /// </summary>
    [TestMethod]
    public void Render_Include_WithMappings_ResolvesAndRenders()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "part.rdoc"), "---\nHello {{ name }}!");
            var rootPath = Path.Combine(directory, "root.rdoc");
            var document = new RDocDocument(rootPath, "name: RDocs\n---\n{% INCLUDE \"part.rdoc\" WITH name AS name %}");

            Assert.AreEqual("Hello RDocs!", new RDocEngine().Render(document));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies include cycles fail at the back edge with the reference location.
    /// </summary>
    [TestMethod]
    public void Render_IncludeCycle_ThrowsReferenceException()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "cycle.rdoc");
            File.WriteAllText(path, "---\n{% INCLUDE \"cycle.rdoc\" %}");

            var exception = Assert.ThrowsExactly<TemplateReferenceException>(
                () => new RDocEngine().RenderPath(path));

            StringAssert.Contains(exception.Message, "include cycle");
            Assert.IsNotNull(exception.Location);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies all static includes are validated before conditional rendering.
    /// </summary>
    [TestMethod]
    public void Render_MissingIncludeInUnselectedBranch_StillThrowsReferenceException()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "root.rdoc");
            File.WriteAllText(
                path,
                "show: false\n---\n{% IF show %}{% INCLUDE \"missing.rdoc\" %}{% ENDIF %}safe");

            Assert.ThrowsExactly<TemplateReferenceException>(
                () => new RDocEngine().RenderPath(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies malformed included documents retain the child's source diagnostic.
    /// </summary>
    [TestMethod]
    public void Render_MalformedInclude_PreservesChildLocation()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory, "child.rdoc"),
                "title: duplicate\ntitle: again\n---\nbody");
            var path = Path.Combine(directory, "root.rdoc");
            File.WriteAllText(path, "---\n{% INCLUDE \"child.rdoc\" %}");

            var exception = Assert.ThrowsExactly<DocumentParseException>(
                () => new RDocEngine().RenderPath(path));
            Assert.IsNotNull(exception.Location);
            var location = exception.Location.GetValueOrDefault();

            StringAssert.Contains(location.SourceName, "child.rdoc");
            Assert.AreEqual(2, location.Line);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies imported definitions resolve nested includes from the definition's source path.
    /// </summary>
    [TestMethod]
    public void Render_ImportedDefinitionInclude_UsesDefinitionDirectory()
    {
        var directory = CreateTemporaryDirectory();
        var components = Path.Combine(directory, "components");
        Directory.CreateDirectory(components);
        try
        {
            File.WriteAllText(
                Path.Combine(components, "shared.rdoc"),
                "---\n{% DEFINE \"layout\" %}{% INCLUDE \"content.rdoc\" %}{% ENDDEFINE %}");
            File.WriteAllText(Path.Combine(components, "content.rdoc"), "---\nImported");
            var path = Path.Combine(directory, "root.rdoc");
            File.WriteAllText(
                path,
                "%IMPORT:\n  - components/shared.rdoc\n---\n{% CALL \"layout\" %}");

            Assert.AreEqual("Imported", new RDocEngine().RenderPath(path));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    /// Verifies recursive component calls fail with a source-located cycle error.
    /// </summary>
    [TestMethod]
    public void Render_DefinitionCallCycle_ThrowsReferenceException()
    {
        var document = new RDocDocument(
            "call-cycle.rdoc",
            "---\n{% DEFINE \"again\" %}{% CALL \"again\" %}{% ENDDEFINE %}{% CALL \"again\" %}");

        var exception = Assert.ThrowsExactly<TemplateReferenceException>(
            () => new RDocEngine().Render(document));

        StringAssert.Contains(exception.Message, "cycle");
    }

    /// <summary>
    /// Verifies a missing call is rejected even when it is in an unselected branch.
    /// </summary>
    [TestMethod]
    public void Render_MissingCallInUnselectedBranch_ThrowsReferenceException()
    {
        var document = new RDocDocument(
            "missing-call.rdoc",
            "---\n{% IF false %}{% CALL \"missing\" %}{% ENDIF %}");

        Assert.ThrowsExactly<TemplateReferenceException>(
            () => new RDocEngine().Render(document));
    }

    /// <summary>
    /// Creates an isolated temporary directory for render graph tests.
    /// </summary>
    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "RDocs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
