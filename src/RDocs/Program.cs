using RDocs.Core;
using System;
using System.IO;
using System.Text;

namespace RDocs;

/// <summary>
/// Runs the RDocs command-line generator.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Renders an RDocs input into an output document.
    /// </summary>
    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: RDocs <input.rdoc> <output>");
            return 2;
        }

        var temporaryPath = args[1] + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            var rendered = new RDocEngine().RenderPath(args[0]);
            File.WriteAllText(temporaryPath, rendered, new UTF8Encoding(false));
            File.Move(temporaryPath, args[1], true);
            return 0;
        }
        catch (Exception exception) when (exception is RDocException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Unable to remove temporary file '{temporaryPath}'.");
            }
        }
    }
}
