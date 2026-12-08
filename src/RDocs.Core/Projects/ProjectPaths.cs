using System;
using System.IO;

namespace RDocs.Core.Projects
{
    /// <summary>Path validation shared by project loading and building.</summary>
    internal static class ProjectPaths
    {
        /// <summary>Compares paths using platform casing.</summary>
        internal static readonly StringComparer Comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        /// <summary>Checks path equality or containment.</summary>
        internal static bool IsWithin(string path, string root)
        {
            string p = Path.TrimEndingDirectorySeparator(path);
            string r = Path.TrimEndingDirectorySeparator(root);
            string prefix = Path.EndsInDirectorySeparator(r) ? r : r + Path.DirectorySeparatorChar;
            return Comparer.Equals(p, r) || p.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        /// <summary>Checks whether either path contains the other.</summary>
        internal static bool Overlaps(
            string first,
            string second
        ) => IsWithin(first, second) || IsWithin(second, first);

        /// <summary>Resolves a relative declaration strictly within its root.</summary>
        internal static string ResolveRelative(string root, string value, string location)
        {
            string normalized = value.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(normalized) || normalized.Contains(':') || normalized == ".")
                throw new InvalidDataException($"{location} must be a relative path inside its root.");
            foreach (string segment in normalized.Split(Path.DirectorySeparatorChar))
                if (segment == "..")
                    throw new InvalidDataException($"{location} must not contain parent traversal.");
            string path = Path.GetFullPath(normalized, root);
            if (Comparer.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(root)) || !IsWithin(path, root))
                throw new InvalidDataException($"{location} must be a relative path inside its root.");
            return path;
        }

        /// <summary>Allows sibling asset sources inside the project while retaining existing source-relative paths.</summary>
        internal static string ResolveAssetSource(string sourceRoot, string projectRoot, string value)
        {
            string normalized = value.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            if (!Array.Exists(normalized.Split(Path.DirectorySeparatorChar), segment => segment == ".."))
                return ResolveRelative(sourceRoot, value, "assets.source");
            if (Path.IsPathRooted(normalized) || normalized.Contains(':'))
                throw new InvalidDataException("assets.source must be a relative path inside its source or project root.");
            string path = Path.GetFullPath(normalized, sourceRoot);
            if (Comparer.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(projectRoot)) ||
                !IsWithin(path, projectRoot))
                throw new InvalidDataException("assets.source must not escape the project root.");
            return path;
        }

        /// <summary>Rejects links or junctions in existing path components.</summary>
        internal static void CheckPath(string path)
        {
            string? current = Path.GetFullPath(path);
            while (current is not null)
            {
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException($"Symbolic links and junctions are not supported in project paths: '{current}'.");
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                current = Path.GetDirectoryName(current);
            }
        }

        /// <summary>Rejects files blocking destination ancestors.</summary>
        internal static void CheckParents(string path)
        {
            for (string? parent = Path.GetDirectoryName(path); parent is not null; parent = Path.GetDirectoryName(parent))
                if (File.Exists(parent))
                    throw new IOException($"Output parent '{parent}' is an existing file.");
        }
    }
}
