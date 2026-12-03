"""Check HTMLKit presentation in Edge and optionally refresh documentation images.

Requires Python, websocket-client, Edge, and an available .NET SDK.
Pass --screenshots to capture the real showcase and procedure examples.
"""
import base64
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import urllib.request

import websocket

ROOT = Path(__file__).resolve().parents[2]
EDGE = Path(os.environ.get("EDGE_PATH", r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"))


def main():
    """Generate examples and inspect their layout and interactive controls."""
    with tempfile.TemporaryDirectory(prefix=".rdocs-kit-visual-", dir=ROOT) as directory:
        temp = Path(directory)
        pages = ("showcase", "procedure-example", "stage-1", "stage-2", "stage-3", "stage-4", "guide")
        for name in pages:
            subprocess.run(["dotnet", "run", "--project", str(ROOT / "src" / "RDocs"), "--framework", "net10.0",
                            "--", str(ROOT / "docs" / "HTMLKit" / (name + ".rdoc")),
                            "-o", str(temp / (name + ".html"))], check=True, cwd=ROOT)
        profile = temp / "profile"
        browser = subprocess.Popen([str(EDGE), "--headless", "--disable-gpu", "--no-first-run",
                                    "--remote-debugging-port=0", "--remote-allow-origins=*",
                                    f"--user-data-dir={profile}", (temp / "showcase.html").as_uri()],
                                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            portfile = profile / "DevToolsActivePort"
            for _ in range(100):
                if portfile.exists():
                    break
                if browser.poll() is not None:
                    raise RuntimeError("Edge exited before DevTools became available")
                time.sleep(.1)
            else:
                raise RuntimeError("Edge DevTools did not start")
            port = portfile.read_text().splitlines()[0]
            targets = json.load(urllib.request.urlopen(f"http://127.0.0.1:{port}/json"))
            connection = websocket.create_connection(next(t for t in targets if t["type"] == "page")["webSocketDebuggerUrl"], timeout=10)
            sequence = 0

            def call(method, params=None):
                """Send one DevTools command and return its result."""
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
                """Run a browser expression, propagating exceptions."""
                result = call("Runtime.evaluate", {"expression": expression, "returnByValue": True, "awaitPromise": True})
                if "exceptionDetails" in result:
                    raise AssertionError(result["exceptionDetails"])
                return result["result"].get("value")

            def screenshot(name, selector=None):
                """Capture a rendered page or component, without altering its DOM."""
                if "--screenshots" not in sys.argv:
                    return
                params = {"format": "png", "captureBeyondViewport": True}
                if selector:
                    rect = evaluate(f"""(() => {{
                        const r = document.querySelector({json.dumps(selector)}).getBoundingClientRect();
                        const x = Math.max(0, r.left + scrollX - 12), y = Math.max(0, r.top + scrollY - 12);
                        return {{x, y, width: r.right + scrollX + 12 - x, height: r.bottom + scrollY + 12 - y, scale: 1}};
                    }})()""")
                    params["clip"] = rect
                else:
                    params["clip"] = evaluate("""(() => ({
                        x: 0, y: 0,
                        width: document.documentElement.scrollWidth,
                        height: document.documentElement.scrollHeight,
                        scale: 1
                    }))()""")
                data = call("Page.captureScreenshot", params)["data"]
                (ROOT / "docs" / "HTMLKit" / name).write_bytes(base64.b64decode(data))

            def wait_for(expression):
                """Wait for the requested page or verification result."""
                for _ in range(100):
                    if evaluate(expression):
                        return
                    time.sleep(.1)
                raise AssertionError("Timed out waiting for " + expression)

            call("Emulation.setDeviceMetricsOverride", {"width": 1100, "height": 1350, "deviceScaleFactor": 1, "mobile": False})
            call("Runtime.enable")
            wait_for("document.readyState === 'complete' && !!document.querySelector('.rdoc-code')")
            assert evaluate("document.documentElement.scrollWidth <= innerWidth")
            assert evaluate("""(() => {
                const link = document.querySelector('nav a[href="#overview"]');
                const target = document.getElementById('overview');
                link.click();
                return location.hash === '#overview' && target.matches('section.rdoc-section') &&
                       target.querySelector('h2').textContent === 'A clear starting point';
            })()""")
            assert evaluate("""(() => {
                const table = document.querySelector('.rdoc-table-scroll');
                return table.getAttribute('role') === 'region' &&
                       table.getAttribute('aria-label') === 'Supported output' &&
                       table.tabIndex === 0 &&
                       table.querySelector('caption').textContent === 'Supported output' &&
                       [...table.querySelectorAll('thead th')].length === 2 &&
                       [...table.querySelectorAll('thead th')].every(cell => cell.scope === 'col') &&
                       [...table.querySelectorAll('tbody th')].length === 1 &&
                       table.querySelector('tbody th').scope === 'row' &&
                       table.querySelectorAll('tbody td').length === 1;
            })()""")
            assert evaluate("""(() => {
                const luminance = color => {
                    const rgb = color.match(/\\d+/g).slice(0, 3).map(Number).map(c => {
                        c /= 255;
                        return c <= .04045 ? c / 12.92 : ((c + .055) / 1.055) ** 2.4;
                    });
                    return .2126 * rgb[0] + .7152 * rgb[1] + .0722 * rgb[2];
                };
                const contrast = (text, background) => {
                    const a = luminance(text), b = luminance(background);
                    return (Math.max(a, b) + .05) / (Math.min(a, b) + .05);
                };
                const title = getComputedStyle(document.querySelector('.rdoc-title p'));
                const page = getComputedStyle(document.querySelector('.rdoc-page'));
                const note = getComputedStyle(document.querySelector('.rdoc-note'));
                return contrast(title.color, page.backgroundColor) >= 4.5 &&
                       contrast(note.color, note.backgroundColor) >= 4.5;
            })()""")
            for name, selector in (("page.png", None), ("title.png", ".rdoc-title"), ("section.png", ".rdoc-section"),
                                   ("note.png", ".rdoc-note"), ("code.png", ".rdoc-code"),
                                   ("navigation-link.png", "nav"), ("lists.png", "#lists"), ("table.png", "table")):
                screenshot(name, selector)
            assert evaluate("""(() => {
                const wrapper = document.querySelector('.rdoc-table-scroll');
                wrapper.querySelector('table').style.width = '1200px';
                wrapper.focus();
                wrapper.scrollLeft = 100;
                return wrapper.scrollWidth > wrapper.clientWidth &&
                       wrapper.scrollLeft > 0;
            })()""")
            call("Emulation.setDeviceMetricsOverride", {"width": 375, "height": 800, "deviceScaleFactor": 1, "mobile": True})
            assert evaluate("document.documentElement.scrollWidth <= innerWidth")
            assert evaluate("document.querySelector('.rdoc-table-scroll').scrollWidth > document.querySelector('.rdoc-table-scroll').clientWidth")
            evaluate("document.querySelector('nav a').focus()")
            call("Input.dispatchKeyEvent", {"type": "keyDown", "key": "Tab", "code": "Tab",
                                             "windowsVirtualKeyCode": 9, "nativeVirtualKeyCode": 9})
            call("Input.dispatchKeyEvent", {"type": "keyUp", "key": "Tab", "code": "Tab",
                                             "windowsVirtualKeyCode": 9, "nativeVirtualKeyCode": 9})
            call("Input.dispatchKeyEvent", {"type": "keyDown", "key": "Tab", "code": "Tab",
                                             "windowsVirtualKeyCode": 9, "nativeVirtualKeyCode": 9})
            call("Input.dispatchKeyEvent", {"type": "keyUp", "key": "Tab", "code": "Tab",
                                             "windowsVirtualKeyCode": 9, "nativeVirtualKeyCode": 9})
            assert evaluate("""(() => {
                const wrapper = document.querySelector('.rdoc-table-scroll');
                return wrapper.scrollWidth > wrapper.clientWidth &&
                       wrapper.tabIndex === 0 &&
                       document.activeElement === wrapper &&
                       getComputedStyle(wrapper).outlineStyle !== 'none';
            })()""")
            call("Emulation.setDeviceMetricsOverride", {"width": 1100, "height": 850, "deviceScaleFactor": 1, "mobile": False})
            for name in ("stage-1", "stage-2", "stage-3", "stage-4", "guide"):
                call("Page.navigate", {"url": (temp / (name + ".html")).as_uri()})
                wait_for("document.readyState === 'complete' && !!document.querySelector('.rdoc-page')")
                assert evaluate("document.documentElement.scrollWidth <= innerWidth")
                screenshot(name + ".png")
            call("Page.navigate", {"url": (temp / "stage-4.html").as_uri()})
            wait_for("document.readyState === 'complete' && !!document.querySelector('.rdoc-sidebar')")
            call("Emulation.setDeviceMetricsOverride", {"width": 375, "height": 800, "deviceScaleFactor": 1, "mobile": True})
            assert evaluate("document.documentElement.scrollWidth <= innerWidth")
            evaluate("document.querySelector('.rdoc-sidebar > details > summary').click()")
            assert evaluate("document.documentElement.scrollWidth <= innerWidth")
            screenshot("stage-4-mobile.png")
            call("Emulation.setDeviceMetricsOverride", {"width": 1100, "height": 850, "deviceScaleFactor": 1, "mobile": False})
            call("Page.navigate", {"url": (temp / "procedure-example.html").as_uri()})
            wait_for("document.readyState === 'complete' && document.querySelectorAll('.rdoc-procedure-step input').length === 3")
            tree = call("Accessibility.getFullAXTree")["nodes"]
            assert sum(1 for node in tree if node.get("role", {}).get("value") == "status" and not node.get("ignored")) >= 2
            screenshot("procedure.png")
            evaluate("document.querySelectorAll('.rdoc-procedure-next')[0].click()")
            evaluate("document.querySelector('.rdoc-procedure-step input[type=checkbox]').click()")
            screenshot("procedure-check.png")
            evaluate("document.querySelectorAll('.rdoc-procedure-next')[1].click()")
            evaluate("""(() => {
                const step = document.querySelectorAll('.rdoc-procedure-step')[2];
                step.querySelector('input').value = 'READY';
                step.querySelector('.rdoc-procedure-control button').click();
            })()""")
            wait_for("document.querySelectorAll('.rdoc-procedure-result')[2].textContent.includes('Pass:')")
            assert evaluate("document.querySelector('.rdoc-procedure-step input[type=text]').getBoundingClientRect().height >= 44")
            assert evaluate("getComputedStyle(document.activeElement).outlineStyle !== 'none'")
            screenshot("procedure-input.png")
            evaluate("document.querySelectorAll('.rdoc-procedure-next')[2].click()")
            root = call("DOM.getDocument")["root"]["nodeId"]
            file_node = call("DOM.querySelector", {"nodeId": root, "selector": ".rdoc-procedure-step input[type=file]"})["nodeId"]
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "ready.txt")]})
            evaluate("document.querySelectorAll('.rdoc-procedure-step')[3].querySelector('.rdoc-procedure-control button').click()")
            wait_for("document.querySelectorAll('.rdoc-procedure-result')[3].textContent.includes('Pass:')")
            screenshot("procedure-file.png")
            call("Emulation.setDeviceMetricsOverride", {"width": 375, "height": 800, "deviceScaleFactor": 1, "mobile": True})
            assert evaluate("document.documentElement.scrollWidth <= innerWidth")
            connection.close()
        finally:
            browser.terminate()
            browser.wait(timeout=10)


if __name__ == "__main__":
    main()
