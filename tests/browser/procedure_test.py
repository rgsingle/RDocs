"""Exercise the actual generated procedure page in headless Edge.

Requires Python, websocket-client, Edge, and an available .NET SDK.
"""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time
import urllib.request

import websocket

ROOT = Path(__file__).resolve().parents[2]
EDGE = Path(os.environ.get("EDGE_PATH", r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"))


def main():
    """Generate the real example and drive its controls through DevTools."""
    with tempfile.TemporaryDirectory(prefix="rdocs-browser-test-") as directory:
        temp = Path(directory)
        page = temp / "procedure.html"
        subprocess.run(["dotnet", "run", "--project", str(ROOT / "src" / "RDocs"),
                        "--framework", "net10.0", "--", str(ROOT / "templates" / "HTMLKit" / "procedure-example.rdoc"),
                        "-o", str(page)], check=True, cwd=ROOT)
        profile = temp / "profile"
        browser = subprocess.Popen([str(EDGE), "--headless", "--disable-gpu", "--no-first-run",
                                    "--remote-debugging-port=0", "--remote-allow-origins=*",
                                    f"--user-data-dir={profile}", page.as_uri()],
                                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            portfile = profile / "DevToolsActivePort"
            for _ in range(100):
                if portfile.exists():
                    break
                if browser.poll() is not None:
                    raise RuntimeError("Edge exited before DevTools became available")
                time.sleep(.1)
            port = portfile.read_text().splitlines()[0]
            targets = json.load(urllib.request.urlopen(f"http://127.0.0.1:{port}/json"))
            target = next(item for item in targets if item["type"] == "page")
            connection = websocket.create_connection(target["webSocketDebuggerUrl"], timeout=10)
            sequence = 0

            def call(method, params=None):
                """Send one DevTools command, ignoring asynchronous events."""
                nonlocal sequence
                sequence += 1
                request = sequence
                connection.send(json.dumps({"id": request, "method": method, "params": params or {}}))
                while True:
                    response = json.loads(connection.recv())
                    if response.get("id") == request:
                        if "error" in response:
                            raise AssertionError(response["error"])
                        return response["result"]

            def evaluate(expression):
                """Evaluate JavaScript in the generated page and propagate failures."""
                response = call("Runtime.evaluate", {"expression": expression, "returnByValue": True, "awaitPromise": True})
                if "exceptionDetails" in response:
                    raise AssertionError(response["exceptionDetails"])
                return response["result"].get("value")

            def run(js):
                """Run an async browser assertion against live component controls."""
                evaluate("(async () => { " + js + " })()")

            call("Runtime.enable")
            for _ in range(100):
                if evaluate("document.readyState === 'complete' && document.querySelectorAll('.rdoc-procedure-step input').length === 3"):
                    break
                time.sleep(.1)
            else:
                raise AssertionError("Procedure controls did not initialize")

            run("""
                const steps = document.querySelectorAll('.rdoc-procedure-step');
                const assert = (ok, message) => { if (!ok) throw new Error(message); };
                const wait = async (step, expected) => {
                  for (let i = 0; i < 100; i++) {
                    if (step.querySelector('[role=status]').textContent.includes(expected)) return;
                    await new Promise(resolve => setTimeout(resolve, 50));
                  }
                  throw new Error('Expected ' + expected + ': ' + step.textContent);
                };
                const inputStep = steps[2], fileStep = steps[3];
                const input = inputStep.querySelector('input'), button = inputStep.querySelector('button');
                assert(input.labels.length === 1 && fileStep.querySelector('input').labels.length === 1, 'inputs need labels');
                steps[1].querySelector('input').click();
                await wait(steps[1], 'not verified');
                input.value = 'READY'; button.click(); await wait(inputStep, 'Pass:');
                input.value = 'NO'; input.dispatchEvent(new Event('input'));
                assert(inputStep.textContent.includes('Not verified.'), 'editing clears result');
                button.click(); await wait(inputStep, 'Fail:');
                inputStep.dataset.pattern = '['; button.click(); await wait(inputStep, 'Invalid regular expression');
                inputStep.dataset.pattern = ''; button.click(); await wait(inputStep, 'pattern is required');
                inputStep.dataset.pattern = '(a+)+$'; input.value = 'a'.repeat(30000) + '!';
                button.click(); await wait(inputStep, 'timed out');
                fileStep.querySelector('button').click(); await wait(fileStep, 'select a file');
            """)
            document = call("DOM.getDocument")["root"]["nodeId"]
            file_node = call("DOM.querySelector", {"nodeId": document, "selector": ".rdoc-procedure-step input[type=file]"})["nodeId"]
            for filename, expected in [("ready.txt", "Pass:"), ("not-ready.txt", "Fail:")]:
                call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / filename)]})
                run("""
                    const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                    step.querySelector('button').click();
                    for (let i = 0; i < 100; i++) {
                      if (step.querySelector('[role=status]').textContent.includes(%s)) return;
                      await new Promise(resolve => setTimeout(resolve, 50));
                    }
                    throw new Error('Unexpected file result: ' + step.textContent);
                """ % json.dumps(expected))
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                Object.defineProperty(step.querySelector('input').files[0], 'size', { value: 1048577 });
                step.querySelector('button').click();
                if (!step.textContent.includes('exceeds 1 MiB')) throw new Error('Oversize not rejected');
            """)
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "assets" / "icon.png")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.textContent.includes('could not be read as UTF-8')) return;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                throw new Error('Invalid UTF-8 not rejected');
            """)
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "ready.txt")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('input').files[0].arrayBuffer = () => Promise.reject(new Error('read failed'));
                step.querySelector('button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.textContent.includes('could not be read as UTF-8')) return;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                throw new Error('Unreadable file not rejected');
            """)
            connection.close()
            print("Procedure browser checks passed.")
        finally:
            browser.terminate()
            browser.wait(timeout=10)


if __name__ == "__main__":
    main()
