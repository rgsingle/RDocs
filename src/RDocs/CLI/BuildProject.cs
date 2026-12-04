using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using RDocs.Core.Parsing.Yaml;

namespace RDocs.CLI;

/// <summary>
/// Defines a YAML batch project containing RDoc inputs and output names.
/// </summary>
internal sealed class BuildProject
{
    /// <summary>
    /// Initializes a validated project with absolute paths.
    /// </summary>
    private BuildProject(
        string outputDirectory,
        IReadOnlyList<BuildProjectDocument> documents,
        ReadOnlyDictionary<string, object?> data)
    {
        OutputDirectory = outputDirectory;
        Documents = documents;
        Data = data;
    }

    /// <summary>
    /// Gets the absolute directory that receives rendered files.
    /// </summary>
    public string OutputDirectory { get; }

    /// <summary>
    /// Gets the validated input and destination paths.
    /// </summary>
    public IReadOnlyList<BuildProjectDocument> Documents { get; }

    /// <summary>
    /// Gets the project-level overrides for top-level documents.
    /// </summary>
    public ReadOnlyDictionary<string, object?> Data { get; }

    /// <summary>
    /// Loads and validates a YAML build project relative to its own location.
    /// </summary>
    public static BuildProject Load(string projectFilePath)
    {
        var fullProjectPath = Path.GetFullPath(projectFilePath);
        var projectDirectory = Path.GetDirectoryName(fullProjectPath)!;
        var parsed = new SimpleYamlDeserializer(
            File.ReadAllText(fullProjectPath),
            fullProjectPath).Deserialize();
        if (parsed.Directives.Count > 0)
            throw new InvalidDataException("Build project files do not support YAML directives.");

        var root = parsed.Data;
        ValidateProperties(root, ["outputDirectory", "documents", "data"], "project");
        var data = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (root.TryGetValue("data", out var rawData))
        {
            if (rawData is not IReadOnlyDictionary<string, object?> dataMapping)
                throw new InvalidDataException("Project property 'data' must be a YAML mapping.");
            foreach (var item in dataMapping)
                data.Add(item.Key, item.Value);
        }

        var outputDirectoryValue = GetRequiredString(root, "outputDirectory", "project");
        var outputDirectory = Path.GetFullPath(outputDirectoryValue, projectDirectory);
        if (!root.TryGetValue("documents", out var rawDocuments) ||
            rawDocuments is not List<object?> documentEntries)
            throw new InvalidDataException("Project property 'documents' must be a YAML sequence.");
        if (documentEntries.Count == 0)
            throw new InvalidDataException("Project property 'documents' must contain at least one entry.");

        var pathComparer = OperatingSystem.IsWindows()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal;
        var destinations = new HashSet<string>(pathComparer);
        var entries = new List<BuildProjectDocument>();
        var index = 0;
        foreach (var entry in documentEntries)
        {
            var location = $"documents[{index}]";
            if (entry is not IReadOnlyDictionary<string, object?> entryMapping)
                throw new InvalidDataException($"{location} must be a YAML mapping.");
            ValidateProperties(entryMapping, ["input", "output"], location);

            var input = GetRequiredString(entryMapping, "input", location);
            if (!string.Equals(
                    Path.GetExtension(input),
                    ".rdoc",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"{location}.input must use the .rdoc extension.");
            }

            var inputPath = Path.GetFullPath(input, projectDirectory);
            if (!File.Exists(inputPath))
                throw new FileNotFoundException($"{location}.input file '{inputPath}' does not exist.", inputPath);

            var output = GetRequiredString(entryMapping, "output", location);
            if (Path.IsPathRooted(output) ||
                output is "." or ".." ||
                !string.Equals(Path.GetFileName(output), output, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"{location}.output must be a file name inside 'outputDirectory', not a path.");
            }

            var outputPath = Path.GetFullPath(output, outputDirectory);
            if (!destinations.Add(outputPath))
                throw new InvalidDataException($"{location}.output duplicates destination '{outputPath}'.");

            entries.Add(new BuildProjectDocument(inputPath, outputPath));
            index++;
        }

        return new BuildProject(outputDirectory, entries, new ReadOnlyDictionary<string, object?>(data));
    }

    /// <summary>
    /// Rejects non-mapping entries and properties outside the project contract.
    /// </summary>
    private static void ValidateProperties(
        IReadOnlyDictionary<string, object?> mapping,
        string[] allowedProperties,
        string location)
    {
        var allowed = new HashSet<string>(allowedProperties, StringComparer.Ordinal);
        foreach (var property in mapping.Keys)
        {
            if (!allowed.Contains(property))
                throw new InvalidDataException($"{location} contains unsupported property '{property}'.");
        }
    }

    /// <summary>
    /// Reads a required non-empty YAML string property with a path-aware diagnostic.
    /// </summary>
    private static string GetRequiredString(
        IReadOnlyDictionary<string, object?> mapping,
        string propertyName,
        string location)
    {
        if (!mapping.TryGetValue(propertyName, out var property) ||
            property is not string value ||
            string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"{location}.{propertyName} must be a non-empty string.");
        }

        return value;
    }
}

/// <summary>
/// Identifies one input document and its absolute output destination.
/// </summary>
internal sealed record BuildProjectDocument(string InputPath, string OutputPath);
