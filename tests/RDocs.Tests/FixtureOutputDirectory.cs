namespace RDocs.Tests;

/// <summary>Owns a temporary output directory addressed by checked-in manifests.</summary>
internal sealed class FixtureOutputDirectory : IDisposable
{
    /// <summary>Creates a new output directory without reusing existing files.</summary>
    public static FixtureOutputDirectory Create(string fixtureName, string relativePath)
    {
        string path = FixturePaths.Get(fixtureName, relativePath);
        if (Directory.Exists(path) || File.Exists(path))
            throw new IOException($"Output directory already exists: '{path}'.");
        Directory.CreateDirectory(path);
        return new FixtureOutputDirectory(path);
    }

    /// <summary>Initializes an owned output directory.</summary>
    private FixtureOutputDirectory(string path) => DirectoryPath = path;

    /// <summary>Gets the directory where generated outputs are written.</summary>
    public string DirectoryPath { get; }

    /// <summary>Removes the owned output directory and its generated files.</summary>
    public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
}
