using RDocs.Core.Parsing.Yaml;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace RDocs.Core;

/// <summary>
/// Represents a document's raw YAML header, local data, and imported effective data.
/// </summary>
public sealed class RDocHeader
{
    private readonly string _filePath;
    private readonly Dictionary<string, object?> _localData;
    private readonly IReadOnlyList<YamlDirective> _importDirectives;
    private readonly IReadOnlyList<ImportOperand> _importOperands;
    private readonly Action<string>? _dependency;
    private IReadOnlyList<ImportReference> _importReferences = Array.Empty<ImportReference>();
    private IReadOnlyDictionary<string, RDocHeader>? _importedHeaders;
    private Dictionary<string, object?>? _effectiveData;

    /// <summary>
    /// Gets the original YAML header text, including its line endings.
    /// </summary>
    public string RawYAML { get; }

    /// <summary>
    /// Gets the direct import operands in declaration order, including duplicates.
    /// </summary>
    public IReadOnlyList<string> Imports { get; }

    /// <summary>
    /// Gets the read-only, case-sensitive data mapping from this header only.
    /// </summary>
    /// <remarks>Nested YAML collections retain their existing mutable value types.</remarks>
    public IReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Gets the resolved import paths in declaration order, including duplicates.
    /// </summary>
    public IReadOnlyList<string> ResolvedImports { get; private set; }

    /// <summary>
    /// Gets the read-only data mapping after imported values and local values are merged.
    /// </summary>
    /// <remarks>Nested YAML collections retain their existing mutable value types.</remarks>
    public IReadOnlyDictionary<string, object?> EffectiveData { get; private set; }

    /// <summary>
    /// Gets the original %IMPORT directives in declaration order, including duplicates and locations.
    /// </summary>
    internal IReadOnlyList<YamlDirective> ImportDirectives => _importDirectives;

    /// <summary>
    /// Parses local header data and validates directive declarations and ordering.
    /// </summary>
    internal RDocHeader(string rawYAML, string filePath, Action<string>? dependency = null)
    {
        RawYAML = rawYAML;
        _filePath = filePath;
        _dependency = dependency;

        var yaml = string.IsNullOrWhiteSpace(rawYAML)
            ? new YamlDeserializationResult(new Dictionary<string, object?>(), [])
            : new SimpleYamlDeserializer(rawYAML, filePath).Deserialize();

        _localData = new Dictionary<string, object?>(yaml.Data, StringComparer.Ordinal);
        Data = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(_localData, StringComparer.Ordinal));
        EffectiveData = Data;

        var directives = new List<YamlDirective>();
        var operands = new List<string>();
        var importOperands = new List<ImportOperand>();

        foreach (var directive in yaml.Directives)
        {
            if (!string.Equals(directive.Name, "%IMPORT", StringComparison.Ordinal))
                throw new DocumentParseException($"Unknown YAML directive '{directive.Name}'.", directive.Location);

            if (yaml.FirstDataLocation is { } firstDataLocation &&
                directive.Location.Offset > firstDataLocation.Offset)
                throw new DocumentParseException("%IMPORT directives must precede all YAML data.", directive.Location);

            if (directive.Value is not List<object?> paths || paths.Count == 0)
                throw new DocumentParseException("%IMPORT must contain a non-empty sequence of relative paths.", directive.ValueLocation);

            directives.Add(directive);
            for (var index = 0; index < paths.Count; index++)
            {
                var location = directive.ItemLocations[index];
                if (paths[index] is not string operand || string.IsNullOrWhiteSpace(operand))
                    throw new DocumentParseException("Each %IMPORT entry must be a non-empty string path.", location);

                operands.Add(operand);
                importOperands.Add(new ImportOperand(operand, location));
            }
        }

        _importDirectives = new ReadOnlyCollection<YamlDirective>(directives);
        _importOperands = new ReadOnlyCollection<ImportOperand>(importOperands);
        Imports = new ReadOnlyCollection<string>(operands);
        ResolvedImports = Array.Empty<string>();
    }

    /// <summary>
    /// Resolves every import and validates the complete graph for cycles.
    /// </summary>
    internal void ResolveAndValidateImports()
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var rootPath = Path.GetFullPath(_filePath);
        var active = new HashSet<string>(comparer) { rootPath };
        var headers = new Dictionary<string, RDocHeader>(comparer) { [rootPath] = this };
        var stack = new Stack<(string Path, RDocHeader Header, int Index)>();

        ResolveImportPaths();
        stack.Push((rootPath, this, 0));

        while (stack.Count > 0)
        {
            var frame = stack.Pop();
            if (frame.Index == frame.Header._importReferences.Count)
            {
                active.Remove(frame.Path);
                continue;
            }

            var import = frame.Header._importReferences[frame.Index];
            stack.Push((frame.Path, frame.Header, frame.Index + 1));

            if (active.Contains(import.ResolvedPath))
                throw new DocumentParseException(
                    $"Circular %IMPORT reference to '{import.ResolvedPath}'.",
                    import.Location);

            if (headers.ContainsKey(import.ResolvedPath))
                continue;

            var content = ReadImport(import.ResolvedPath, import.Location);
            var framed = RDocDocument.Split(content, import.ResolvedPath);
            var importedHeader = new RDocHeader(framed.RawYAML, import.ResolvedPath, _dependency);
            importedHeader.ResolveImportPaths();

            headers.Add(import.ResolvedPath, importedHeader);
            active.Add(import.ResolvedPath);
            stack.Push((import.ResolvedPath, importedHeader, 0));
        }

        _importedHeaders = new ReadOnlyDictionary<string, RDocHeader>(headers);
    }

    /// <summary>
    /// Recursively loads resolved imports, builds this header's effective data, and returns it.
    /// </summary>
    internal IReadOnlyDictionary<string, object?> LoadEffectiveData(IReadOnlyDictionary<string, RDocHeader>? importedHeaders = null)
    {
        importedHeaders ??= _importedHeaders
            ?? throw new InvalidOperationException("Imports must be resolved and validated before loading effective data.");
        if (_effectiveData is not null)
            return EffectiveData;

        var data = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var import in _importReferences)
        {
            foreach (var entry in importedHeaders[import.ResolvedPath].LoadEffectiveData(importedHeaders))
                data[entry.Key] = entry.Value;
        }

        foreach (var entry in _localData)
            data[entry.Key] = entry.Value;

        _effectiveData = data;
        EffectiveData = new ReadOnlyDictionary<string, object?>(data);
        return EffectiveData;
    }

    /// <summary>
    /// Resolves this header's operands relative to the document that declared them.
    /// </summary>
    private void ResolveImportPaths()
    {
        var paths = new List<string>(_importOperands.Count);
        var references = new List<ImportReference>(_importOperands.Count);
        foreach (var import in _importOperands)
        {
            var resolvedPath = ResolveImport(_filePath, import.Operand, import.Location);
            _dependency?.Invoke(resolvedPath);
            paths.Add(resolvedPath);
            references.Add(new ImportReference(import.Operand, resolvedPath, import.Location));
        }

        ResolvedImports = new ReadOnlyCollection<string>(paths);
        _importReferences = new ReadOnlyCollection<ImportReference>(references);
    }

    /// <summary>
    /// Reads an imported document and locates file access failures at its import operand.
    /// </summary>
    private static string ReadImport(string path, SourceLocation location)
    {
        try
        {
            return Encoding.UTF8.GetString(File.ReadAllBytes(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new DocumentParseException($"Unable to read imported document '{path}'.", location, exception);
        }
    }

    /// <summary>
    /// Resolves an import relative to its declaring document.
    /// </summary>
    private static string ResolveImport(string filePath, string path, SourceLocation location)
    {
        if (Path.IsPathRooted(path))
            throw new DocumentParseException("%IMPORT paths must be relative.", location);

        try
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(filePath)!, path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new DocumentParseException($"Invalid %IMPORT path '{path}'.", location, exception);
        }
    }

    /// <summary>
    /// Associates an import operand and source location with its resolved file path.
    /// </summary>
    private readonly record struct ImportOperand(string Operand, SourceLocation Location);

    /// <summary>
    /// Associates an import operand and source location with its resolved file path.
    /// </summary>
    private readonly record struct ImportReference(string Operand, string ResolvedPath, SourceLocation Location);
}
