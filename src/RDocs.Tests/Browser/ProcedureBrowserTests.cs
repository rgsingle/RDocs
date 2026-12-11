using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RDocs.CLI;
using RDocs.Tests.CLI;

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
        string fixture = omitScript ? "procedure-no-script.html" : "procedure-browser.html";
        string output = RunFixture(fixture);
        if (omitScript)
        {
            StringAssert.Contains(output, "data-status=\"pending\"");
            StringAssert.Contains(output, "id=\"modern-next\" data-rdocs-next=\"modern-second\" hidden");
            Assert.IsFalse(output.Contains("data-rdocs-initialized", StringComparison.Ordinal));
        }
        else
            StringAssert.Contains(output, "data-status=\"passed\"");
    }

    /// <summary>Checks nested disclosures and their no-script fallback in a browser.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NavigationFixture_RespectsDisclosuresAndNoScriptFallback(bool omitScript)
    {
        string output = RunFixture(omitScript ? "navigation-no-script.html" : "navigation-browser.html");
        if (omitScript)
        {
            StringAssert.Contains(output, "<ul id=\"group\">");
            StringAssert.Contains(output, "class=\"rdoc-nav-toggle\" hidden");
            Assert.IsFalse(output.Contains("rdoc-nav-enhanced", StringComparison.Ordinal));
        }
        else StringAssert.Contains(output, "data-status=\"passed\"");
    }

    /// <summary>Checks input validation, fail precedence, file limits, and regex worker timeouts.</summary>
    [TestMethod]
    public async Task ProcedureInputFixture_ValidatesControlsAndRejectsUnsafeWork()
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-input-browser-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string htmlPath = BuildProcedureExample(Path.Combine(parent, "project"), """

                :::procedure Edge cases
                :::step Independent validation
                :::input type="string" name="duplicate" label="Fail-only string" fail="FAIL"
                :::input type="file" name="duplicate" label="Fail-only file" fail="FAIL"
                :::input type="number" label="Arithmetic" required="false" validate="value * value >= 0 && 1 / value > 0"
                :::input type="number" label="Short circuit" required="false" validate="value == 0 || 1 / value > 0"
                :::endstep
                :::step End
                Finished.
                :::endstep
                :::endprocedure
                """);
            string scriptPath = Path.Combine(Path.GetDirectoryName(htmlPath)!, "input-assertions.js");
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Browser", "procedure-input-browser.js"), scriptPath);
            File.AppendAllText(htmlPath, "<script src=\"input-assertions.js\"></script>");
            string output = await RunInteractivePage(htmlPath, "document.body.dataset.status || ''");
            StringAssert.Contains(output, "data-status=\"passed\"");
            StringAssert.Contains(output, "exceeded the 250 ms time limit");
        }
        finally { Directory.Delete(parent, true); }
    }

    /// <summary>Checks that a blocked regex worker never produces a pass-shaped result.</summary>
    [TestMethod]
    public async Task ProcedureInputFixture_WorkerBlockedByCsp_BlocksNext()
    {
        string output = await RunInteractiveFixture("procedure-input-csp.html",
            "document.querySelector('[data-rdocs-status]').dataset.state");
        StringAssert.Contains(output, "data-state=\"error\"");
        StringAssert.Contains(output, "disabled");
        StringAssert.Contains(output, "worker failed to start or was blocked by Content Security Policy");
    }

    /// <summary>Validates the documented YAML example and optionally captures its browser screenshot.</summary>
    [TestMethod]
    public async Task ProcedureExample_ValidatesAndOptionallyCapturesScreenshot()
    {
        string? screenshotPath = Environment.GetEnvironmentVariable("RDOCS_SCREENSHOT_PATH");
        if (string.IsNullOrWhiteSpace(screenshotPath)) screenshotPath = null;
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-input-screenshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string htmlPath = BuildProcedureExample(Path.Combine(parent, "project"));
            const string initialize = "(() => { const set=(id,fn)=>{const e=document.getElementById(id);fn(e);e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));};" +
                "set('rdoc-procedure-input-1',e=>e.checked=true);set('rdoc-procedure-input-2',e=>e.value='12');" +
                "set('rdoc-procedure-input-3',e=>e.value='SN-42');set('rdoc-procedure-input-4',e=>{const d=new DataTransfer();d.items.add(new File(['RESULT: PASS'],'inspection.txt',{type:'text/plain'}));e.files=d.files;});})()";
            string output = await RunInteractivePage(htmlPath,
                "document.querySelectorAll('[data-rdocs-status][data-state=\"passed\"]').length === 4 && !document.querySelector('[data-rdocs-next]').disabled ? 'passed' : ''",
                screenshotPath, initialize);
            StringAssert.Contains(output, "Guard is fitted");
            StringAssert.Contains(output, "Voltage");
            StringAssert.Contains(output, "Serial number");
            StringAssert.Contains(output, "Inspection log");
            if (screenshotPath is not null)
            {
                Assert.IsTrue(File.Exists(screenshotPath));
                Assert.IsGreaterThan(10000L, new FileInfo(screenshotPath).Length);
                string blockedPath = Path.Combine(Path.GetDirectoryName(screenshotPath)!,
                    Path.GetFileNameWithoutExtension(screenshotPath) + "-blocked.png");
                await RunInteractivePage(htmlPath,
                    "document.querySelectorAll('[data-rdocs-status][data-state=\"failed\"]').length === 2 && document.querySelector('[data-rdocs-next]').disabled ? 'passed' : ''",
                    blockedPath, "(() => { const inputs=document.querySelectorAll('[data-rdocs-control]');" +
                    "inputs[1].value='9';inputs[2].value='SN-0';" +
                    "[inputs[1],inputs[2]].forEach(e=>e.dispatchEvent(new Event('input',{bubbles:true}))); })()");
            }
        }
        finally { Directory.Delete(parent, true); }
    }

    /// <summary>Keeps generated inputs readable and Next unavailable without the runtime script.</summary>
    [TestMethod]
    public async Task ProcedureExample_WithoutScript_DoesNotImplyValidation()
    {
        string parent = Path.Combine(Path.GetTempPath(), "rdocs-input-no-script-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(parent);
        try
        {
            string htmlPath = BuildProcedureExample(Path.Combine(parent, "project"));
            string html = File.ReadAllText(htmlPath);
            const string scriptTag = "<script src=\"assets/rdocs.js\" defer></script>";
            StringAssert.Contains(html, scriptTag);
            File.WriteAllText(htmlPath, html.Replace(scriptTag, "", StringComparison.Ordinal));
            string output = await RunInteractivePage(htmlPath,
                "document.querySelectorAll('[data-rdocs-status][data-state=\"neutral\"]').length === 4 && " +
                "document.querySelector('[data-rdocs-next]').hidden && document.querySelector('[data-rdocs-next]').disabled ? 'passed' : ''");
            StringAssert.Contains(output, "Validation requires JavaScript.");
            Assert.IsFalse(output.Contains("data-rdocs-input-initialized", StringComparison.Ordinal));
        }
        finally { Directory.Delete(parent, true); }
    }

    /// <summary>Builds the documented example with the actual initialized templates and assets.</summary>
    private static string BuildProcedureExample(string root, string extraMarkdown = "")
    {
        var console = new MemoryConsole();
        var application = new RDocApplication(new CommandLineParser(), new DiagnosticPresenter(), console);
        Assert.AreEqual(0, application.Run(["init", root]), console.Error.ToString());
        string example = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "examples", "procedure-input-validation.rdoc"));
        File.WriteAllText(Path.Combine(root, "content", "index.rdoc"), example + "\n" + extraMarkdown);
        Assert.AreEqual(0, application.Run(["build", Path.Combine(root, "project.yaml")]), console.Error.ToString());
        return Path.Combine(root, "output", "index.html");
    }

    /// <summary>Runs a browser fixture over Chrome DevTools until its asynchronous assertion completes.</summary>
    private static Task<string> RunInteractiveFixture(string fixture, string completionExpression) =>
        RunInteractivePage(Path.Combine(AppContext.BaseDirectory, "Browser", fixture), completionExpression);

    /// <summary>Opens a file page, waits for its browser result, and optionally captures the viewport.</summary>
    private static async Task<string> RunInteractivePage(
        string htmlPath, string completionExpression, string? screenshotPath = null, string? initializeScript = null)
    {
        string browser = FindBrowser();
        string profile = Path.Combine(Path.GetTempPath(), "rdocs-browser-" + Guid.NewGuid().ToString("N"));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        Directory.CreateDirectory(profile);
        Process? process = null;
        try
        {
            var start = new ProcessStartInfo(browser)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (string argument in new[] {
                "--headless=new", "--disable-gpu", "--disable-extensions", "--disable-background-networking",
                "--no-first-run", "--no-default-browser-check", "--remote-allow-origins=*",
                "--remote-debugging-port=" + port, "--user-data-dir=" + profile
            })
                start.ArgumentList.Add(argument);
            string pageUrl = new Uri(htmlPath).AbsoluteUri;
            start.ArgumentList.Add(pageUrl);
            process = Process.Start(start) ?? throw new InvalidOperationException("Could not start browser.");
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            JsonElement target = default;
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                process.Refresh();
                if (process.HasExited)
                    throw new InvalidOperationException($"Browser exited with code {process.ExitCode}.");
                try
                {
                    using HttpResponseMessage response = await client.GetAsync($"http://127.0.0.1:{port}/json/list");
                    response.EnsureSuccessStatusCode();
                    using JsonDocument pages = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                    target = pages.RootElement.EnumerateArray()
                        .First(page => page.TryGetProperty("type", out JsonElement type) && type.GetString() == "page" &&
                            page.GetProperty("url").GetString() == pageUrl)
                        .Clone();
                    break;
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
                {
                    await Task.Delay(50);
                }
            }
            if (target.ValueKind == JsonValueKind.Undefined)
                throw new TimeoutException("Browser DevTools did not expose a page.");

            using var socket = new ClientWebSocket();
            await socket.ConnectAsync(new Uri(target.GetProperty("webSocketDebuggerUrl").GetString()!), CancellationToken.None);
            int commandId = 0;
            using (await SendCdp(socket, ++commandId, "Runtime.enable", new { })) { }
            using (await SendCdp(socket, ++commandId, "Page.enable", new { })) { }
            deadline = DateTime.UtcNow.AddSeconds(15);
            bool pageReady = false;
            while (DateTime.UtcNow < deadline)
            {
                using JsonDocument ready = await EvaluateCdp(socket, ++commandId,
                    "document.readyState === 'complete' && location.href === " + JsonSerializer.Serialize(pageUrl));
                pageReady = ready.RootElement.GetProperty("result").GetProperty("result").GetProperty("value").GetBoolean();
                if (pageReady) break;
                await Task.Delay(25);
            }
            if (!pageReady) throw new TimeoutException("Browser did not finish loading the requested page.");
            if (screenshotPath is not null)
                using (await SendCdp(socket, ++commandId, "Emulation.setDeviceMetricsOverride",
                    new { width = 1440, height = 1200, deviceScaleFactor = 1, mobile = false })) { }
            if (initializeScript is not null)
                using (await EvaluateCdp(socket, ++commandId, initializeScript)) { }
            string value = string.Empty;
            deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                using JsonDocument evaluated = await EvaluateCdp(socket, ++commandId, completionExpression);
                value = evaluated.RootElement.GetProperty("result").GetProperty("result")
                    .GetProperty("value").GetString() ?? string.Empty;
                if (value is "passed" or "error") break;
                if (value == "failed")
                {
                    using JsonDocument failure = await EvaluateCdp(socket, ++commandId, "document.body.dataset.error || 'Browser fixture failed.'");
                    throw new AssertFailedException(failure.RootElement.GetProperty("result").GetProperty("result")
                        .GetProperty("value").GetString() ?? "Browser fixture failed.");
                }
                await Task.Delay(25);
            }
            if (value is not ("passed" or "error"))
                throw new TimeoutException($"Browser fixture did not finish. Last status: {value}");
            if (screenshotPath is not null)
            {
                using JsonDocument screenshot = await SendCdp(socket, ++commandId, "Page.captureScreenshot",
                    new { format = "png", captureBeyondViewport = true });
                string base64 = screenshot.RootElement.GetProperty("result").GetProperty("data").GetString()!;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(screenshotPath))!);
                File.WriteAllBytes(screenshotPath, Convert.FromBase64String(base64));
            }
            using JsonDocument markup = await EvaluateCdp(socket, ++commandId, "document.documentElement.outerHTML");
            return markup.RootElement.GetProperty("result").GetProperty("result").GetProperty("value").GetString()!;
        }
        finally
        {
            if (process is not null)
            {
                process.Refresh();
                if (!process.HasExited)
                {
                    process.Kill(true);
                    process.WaitForExit();
                }
                process.Dispose();
            }
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }
    }

    /// <summary>Evaluates a small browser-owned expression through Chrome DevTools.</summary>
    private static async Task<JsonDocument> EvaluateCdp(ClientWebSocket socket, int id, string expression)
    {
        JsonDocument response = await SendCdp(socket, id, "Runtime.evaluate",
            new { expression, returnByValue = true, awaitPromise = true });
        if (response.RootElement.GetProperty("result").TryGetProperty("exceptionDetails", out JsonElement error))
        {
            string details = error.GetRawText();
            response.Dispose();
            throw new AssertFailedException("Browser evaluation failed: " + details);
        }
        return response;
    }

    /// <summary>Sends one DevTools command and returns its matching response.</summary>
    private static async Task<JsonDocument> SendCdp(ClientWebSocket socket, int id, string method, object parameters)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        string request = JsonSerializer.Serialize(new { id, method, @params = parameters });
        byte[] bytes = Encoding.UTF8.GetBytes(request);
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, timeout.Token);
        while (true)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult received;
            do
            {
                byte[] buffer = new byte[8192];
                received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                if (received.MessageType == WebSocketMessageType.Close)
                    throw new InvalidOperationException("Browser closed the DevTools connection.");
                message.Write(buffer, 0, received.Count);
            } while (!received.EndOfMessage);
            using JsonDocument response = JsonDocument.Parse(message.ToArray());
            if (response.RootElement.TryGetProperty("id", out JsonElement responseId) && responseId.GetInt32() == id)
            {
                if (response.RootElement.TryGetProperty("error", out JsonElement error))
                    throw new InvalidOperationException("Browser DevTools command failed: " + error.GetRawText());
                return JsonDocument.Parse(message.ToArray());
            }
        }
    }

    /// <summary>Executes a fixture in a headless browser and returns its resulting DOM.</summary>
    private static string RunFixture(string fixture)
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
                "--no-first-run", "--no-default-browser-check", "--dump-dom", "--virtual-time-budget=7000",
                "--user-data-dir=" + profile
            })
                start.ArgumentList.Add(argument);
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
            return output;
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
