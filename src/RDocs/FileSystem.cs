namespace RDocs;

/// <summary>Defines the file operations used by document processing.</summary>
internal interface IFileSystem
{
    /// <summary>Reads all bytes from a file.</summary>
    byte[] ReadAllBytes(string path);
    /// <summary>Creates a new file and returns its writable stream.</summary>
    Stream CreateNew(string path);
    /// <summary>Moves a file, optionally replacing the destination.</summary>
    void Move(string source, string destination, bool overwrite);
    /// <summary>Checks whether a file exists.</summary>
    bool Exists(string path);
    /// <summary>Deletes a file.</summary>
    void Delete(string path);
    /// <summary>Resolves existing symbolic links in a full path.</summary>
    string ResolveSymbolicLinks(string path);
}

/// <summary>Provides the production implementation of document file operations.</summary>
internal sealed class PhysicalFileSystem : IFileSystem
{
    /// <summary>Gets the shared physical file-system implementation.</summary>
    public static PhysicalFileSystem Instance { get; } = new();

    /// <summary>Prevents creating additional physical file-system instances.</summary>
    private PhysicalFileSystem() { }

    /// <summary>Reads all bytes from a file.</summary>
    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);

    /// <summary>Creates a new file and returns its writable stream.</summary>
    public Stream CreateNew(string path) =>
        new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

    /// <summary>Moves a file, optionally replacing the destination.</summary>
    public void Move(string source, string destination, bool overwrite) =>
        File.Move(source, destination, overwrite);

    /// <summary>Checks whether a file exists.</summary>
    public bool Exists(string path) => File.Exists(path);

    /// <summary>Deletes a file.</summary>
    public void Delete(string path) => File.Delete(path);

    /// <summary>Resolves existing symbolic links in a full path.</summary>
    public string ResolveSymbolicLinks(string path) => ResolvePath(path, 0);

    /// <summary>Resolves link targets and their parent components with a bounded traversal.</summary>
    private static string ResolvePath(string path, int depth)
    {
        if (depth > 40) throw new IOException($"Too many symbolic links while resolving '{path}'.");
        string fullPath = Path.GetFullPath(path);
        string root = Path.GetPathRoot(fullPath)!;
        string current = root;
        string[] segments = fullPath[root.Length..].Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (string segment in segments)
        {
            current = Path.Combine(current, segment);
            FileSystemInfo entry = Directory.Exists(current)
                ? new DirectoryInfo(current)
                : new FileInfo(current);
            if (entry.Exists && entry.ResolveLinkTarget(true) is FileSystemInfo target)
                current = ResolvePath(target.FullName, depth + 1);
        }
        return Path.GetFullPath(current);
    }
}
