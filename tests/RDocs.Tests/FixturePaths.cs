namespace RDocs.Tests;

/// <summary>Locates checked-in test inputs copied beside the test assembly.</summary>
internal static class FixturePaths
{
    /// <summary>Returns the absolute path of a fixture.</summary>
    public static string Get(params string[] parts) =>
        Path.Combine(new[] { AppContext.BaseDirectory, "Fixtures" }.Concat(parts).ToArray());
}
