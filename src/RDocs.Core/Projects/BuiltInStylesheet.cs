using System;
using System.IO;
using System.Linq;
using RDocs.Core.Rendering.HTML;

namespace RDocs.Core.Projects
{
    /// <summary>Publishes the built-in stylesheet without replacing existing content.</summary>
    internal static class BuiltInStylesheet
    {
        internal const string Filename = "rdocs.css";

        /// <summary>Checks that an existing stylesheet matches the embedded file.</summary>
        internal static bool Check(string path, byte[] content)
        {
            ProjectPaths.CheckPath(path);
            ProjectPaths.CheckParents(path);
            if (Directory.Exists(path))
                throw new IOException($"Stylesheet path '{path}' is an existing directory.");
            if (!File.Exists(path))
                return false;
            if (!File.ReadAllBytes(path).SequenceEqual(content))
                throw new IOException($"Stylesheet '{path}' already exists with different content; it will not be overwritten.");
            return true;
        }

        /// <summary>Returns the canonical built-in stylesheet bytes.</summary>
        internal static byte[] Read() => HtmlTemplateSource.ReadBuiltInBytes(Filename);

        /// <summary>Creates the stylesheet if absent, or reuses an identical file.</summary>
        internal static bool Publish(string path, byte[] content)
        {
            if (Check(path, content))
                return false;
            string directory = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(directory);
            ProjectPaths.CheckPath(path);
            string temporary = Path.Combine(directory, $".rdocs-css-{Guid.NewGuid():N}.tmp");
            bool created = false;
            Exception? failure = null;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    stream.Write(content);
                }
                ProjectPaths.CheckPath(path);
                try
                {
                    File.Move(temporary, path);
                    return true;
                }
                catch (IOException) when (File.Exists(path))
                {
                    if (!Check(path, content))
                        throw;
                    return false;
                }
            }
            catch (Exception exception)
            {
                failure = exception;
                throw;
            }
            finally
            {
                if (created && File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (Exception cleanupException)
                    {
                        if (failure is null)
                        {
                            cleanupException.Data["RDocs.TemporaryPath"] = temporary;
                            cleanupException.Data["RDocs.CleanupError"] = cleanupException;
                            throw;
                        }
                        failure.Data["RDocs.TemporaryPath"] = temporary;
                        failure.Data["RDocs.CleanupError"] = cleanupException;
                    }
                }
            }
        }
    }
}
