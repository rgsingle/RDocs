using RDocs.Core;
using System;
using System.Collections.Generic;

namespace RDocs.Tests.CLI;

/// <summary>
/// Provides controllable engine behavior for application routing tests.
/// </summary>
internal sealed class StubRDocEngine : IRDocEngine
{
    private readonly Func<string, string> _renderPath;

    /// <summary>
    /// Initializes the stub with a rendering callback.
    /// </summary>
    public StubRDocEngine(Func<string, string> renderPath)
    {
        _renderPath = renderPath;
    }

    /// <summary>
    /// Rejects direct loading because application tests use the path boundary.
    /// </summary>
    public RDocDocument Load(string path) =>
        throw new NotSupportedException();

    /// <summary>
    /// Rejects direct parsing because application tests use the path boundary.
    /// </summary>
    public RDocDocument Parse(string content, string sourceName) =>
        throw new NotSupportedException();

    /// <summary>
    /// Rejects document rendering because application tests use the path boundary.
    /// </summary>
    public string Render(
        RDocDocument document,
        IReadOnlyDictionary<string, object?>? overrides = null) =>
        throw new NotSupportedException();

    /// <summary>
    /// Delegates path rendering to the configured test callback.
    /// </summary>
    public string RenderPath(
        string path,
        IReadOnlyDictionary<string, object?>? overrides = null) =>
        _renderPath(path);
}
