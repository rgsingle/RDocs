using System.Diagnostics;

namespace RDocs.Tests.Browser;

/// <summary>Runs procedure navigation checks in an available Chromium-based browser.</summary>
[TestClass]
[TestCategory("Browser")]
public sealed class ProcedureBrowserTests
{
    /// <summary>Checks enhanced navigation and the hidden-control fallback when the script is omitted.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ProcedureFixture_RespectsHooksAndScriptAvailability(bool omitScript)
    {
        string browser = FindBrowser();
        string profile = Path.Combine(Path.GetTempPath(), "rdocs-browser-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);
        try
        {
            var start = new ProcessStartInfo(browser)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            foreach (string argument in new[] {
                "--headless=new", "--disable-gpu", "--disable-extensions", "--disable-background-networking",
                "--no-first-run", "--no-default-browser-check", "--dump-dom", "--user-data-dir=" + profile
            })
                start.ArgumentList.Add(argument);
            string fixture = omitScript ? "procedure-no-script.html" : "procedure-browser.html";
            start.ArgumentList.Add(new Uri(Path.Combine(AppContext.BaseDirectory, "Browser", fixture)).AbsoluteUri);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start browser.");
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(30000))
            {
                process.Kill(true);
                process.WaitForExit();
                Assert.Fail("Browser check timed out.");
            }
            string output = outputTask.GetAwaiter().GetResult();
            string error = errorTask.GetAwaiter().GetResult();
            Assert.AreEqual(0, process.ExitCode, error);
            if (omitScript)
            {
                StringAssert.Contains(output, "data-status=\"pending\"");
                StringAssert.Contains(output, "id=\"modern-next\" data-rdocs-next=\"modern-second\" hidden");
                Assert.IsFalse(output.Contains("data-rdocs-initialized", StringComparison.Ordinal));
            }
            else
                StringAssert.Contains(output, "data-status=\"passed\"");
        }
        finally
        {
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }
    }

    /// <summary>Finds an explicitly configured or locally installed browser.</summary>
    private static string FindBrowser()
    {
        string? configured = Environment.GetEnvironmentVariable("RDOCS_BROWSER");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (!File.Exists(configured)) throw new FileNotFoundException("RDOCS_BROWSER does not name a browser.", configured);
            return configured;
        }
        string[] candidates = OperatingSystem.IsWindows()
            ? [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe")
            ]
            : [
                Path.Combine(Path.DirectorySeparatorChar.ToString(), "usr", "bin", "chromium"),
                Path.Combine(Path.DirectorySeparatorChar.ToString(), "usr", "bin", "chromium-browser"),
                Path.Combine(Path.DirectorySeparatorChar.ToString(), "usr", "bin", "google-chrome")
            ];
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) return candidate;
        Assert.Inconclusive("Set RDOCS_BROWSER to a Chromium-based browser to run browser checks.");
        return string.Empty;
    }
}
