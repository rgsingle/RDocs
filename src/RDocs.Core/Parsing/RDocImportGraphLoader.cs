using System;
using System.Collections.Generic;
using System.IO;

namespace RDocs.Core.Parsing;

/// <summary>
/// Loads, validates, orders, and overlays an RDocs import graph.
/// </summary>
internal sealed class RDocImportGraphLoader
{
    /// <summary>
    /// Stores the graph-wide merged data mapping.
    /// </summary>
    private readonly Dictionary<string, object?> _data;

    /// <summary>
    /// Stores definitions merged in import and declaration order.
    /// </summary>
    private readonly Dictionary<string, StatementTemplateSection> _definitions;

    /// <summary>
    /// Stores document paths already merged into the result.
    /// </summary>
    private readonly HashSet<string> _completed;

    /// <summary>
    /// Stores the current depth-first traversal stack.
    /// </summary>
    private readonly List<string> _stack;

    /// <summary>
    /// Initializes an import graph loader.
    /// </summary>
    public RDocImportGraphLoader()
    {
        _data = new Dictionary<string, object?>(StringComparer.Ordinal);
        _definitions = new Dictionary<string, StatementTemplateSection>(StringComparer.Ordinal);
        _completed = new HashSet<string>(PathComparer);
        _stack = new List<string>();
    }

    /// <summary>
    /// Gets the path comparer appropriate for the current file system.
    /// </summary>
    private static StringComparer PathComparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    /// <summary>
    /// Loads a root document from a file.
    /// </summary>
    public RDocDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = GetFullPath(path, new SourceLocation(path, 0, 1, 1));
        return LoadCore(fullPath, path, null);
    }

    /// <summary>
    /// Parses a root document from supplied content.
    /// </summary>
    public RDocDocument Parse(string content, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        var fullPath = GetFullPath(sourceName, new SourceLocation(sourceName, 0, 1, 1));
        return LoadCore(fullPath, sourceName, content);
    }

    /// <summary>
    /// Traverses a document graph and creates the merged root document.
    /// </summary>
    private RDocDocument LoadCore(string fullPath, string displayName, string? rootContent)
    {
        var root = Visit(fullPath, displayName, rootContent, null);
        return root.WithResolvedImports(_data, _definitions);
    }

    /// <summary>
    /// Visits one source once, after all of its new transitive imports.
    /// </summary>
    private RDocDocument Visit(string fullPath, string displayName, string? suppliedContent, SourceLocation? referenceLocation)
    {
        var cycleIndex = _stack.FindIndex(path => PathComparer.Equals(path, fullPath));
        if (cycleIndex >= 0)
        {
            var paths = _stack.GetRange(cycleIndex, _stack.Count - cycleIndex);
            paths.Add(fullPath);
            var chain = string.Join(" -> ", paths);
            throw new DocumentParseException($"Import cycle detected: {chain}.", referenceLocation ?? new SourceLocation(displayName, 0, 1, 1));
        }

        if (_completed.Contains(fullPath))
            throw new InvalidOperationException("A completed import should not be visited directly.");

        _stack.Add(fullPath);
        try
        {
            var content = suppliedContent ?? ReadDocument(fullPath, displayName, referenceLocation);
            var document = new RDocDocument(displayName, content, fullPath);

            foreach (var import in document.Imports)
            {
                var importedPath = ResolveImport(fullPath, import);
                if (_completed.Contains(importedPath))
                    continue;

                Visit(importedPath, importedPath, null, import.Location);
            }

            foreach (var pair in document.Data)
                _data[pair.Key] = pair.Value;

            foreach (var pair in document.TemplateProgram.Definitions)
                _definitions[pair.Key] = pair.Value;

            _completed.Add(fullPath);
            return document;
        }
        finally
        {
            _stack.RemoveAt(_stack.Count - 1);
        }
    }

    /// <summary>
    /// Resolves and validates a relative import path.
    /// </summary>
    private static string ResolveImport(string importingPath, RDocSource import)
    {
        if (Path.IsPathRooted(import.Path))
            throw new DocumentParseException("%IMPORT paths must be relative.", import.Location);

        try
        {
            var directory = Path.GetDirectoryName(importingPath) ?? Directory.GetCurrentDirectory();
            return Path.GetFullPath(Path.Combine(directory, import.Path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException($"Invalid %IMPORT path '{import.Path}'.", import.Location, exception);
        }
    }

    /// <summary>
    /// Reads one imported document and wraps file-system failures as parse errors.
    /// </summary>
    private static string ReadDocument(string path, string displayName, SourceLocation? referenceLocation)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var location = referenceLocation ?? new SourceLocation(displayName, 0, 1, 1);
            throw new DocumentParseException($"Unable to read imported document '{path}'.", location, exception);
        }
    }

    /// <summary>
    /// Converts a source name to an absolute graph identity.
    /// </summary>
    private static string GetFullPath(string path, SourceLocation location)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException($"Invalid document path '{path}'.", location, exception);
        }
    }
}
