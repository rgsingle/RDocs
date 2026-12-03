"""Exercise the generated offline sidebar in headless Edge.

Requires Python, websocket-client, Edge, and an available .NET SDK.
Pass --screenshots to update the HTMLKit documentation screenshots.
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
    """Generate the example and check native keyboard and link behavior."""
    with tempfile.TemporaryDirectory(prefix="rdocs-sidebar-test-") as directory:
        temp = Path(directory)
        for name in ("index", "guide"):
            subprocess.run(["dotnet", "run", "--project", str(ROOT / "src" / "RDocs"),
                            "--framework", "net10.0", "--", str(ROOT / "examples" / "sidebar" / (name + ".rdoc")),
                            "-o", str(temp / (name + ".html"))], check=True, cwd=ROOT)
        profile = temp / "profile"
        browser = subprocess.Popen([str(EDGE), "--headless", "--disable-gpu", "--no-first-run",
                                    "--remote-debugging-port=0", "--remote-allow-origins=*",
                                    f"--user-data-dir={profile}", (temp / "index.html").as_uri()],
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
            target = next(item for item in targets if item["type"] == "page")
            connection = websocket.create_connection(target["webSocketDebuggerUrl"], timeout=10)
            sequence = 0

            def call(method, params=None):
                """Send a DevTools command and return its response."""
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
                """Evaluate an assertion and surface browser exceptions."""
                response = call("Runtime.evaluate", {"expression": expression, "returnByValue": True})
                if "exceptionDetails" in response:
                    raise AssertionError(response["exceptionDetails"])
                return response["result"].get("value")

            def key(name, code, virtual):
                """Send a real keyboard press to the focused control."""
                params = {"key": name, "code": code, "windowsVirtualKeyCode": virtual, "nativeVirtualKeyCode": virtual}
                text = "\r" if name == "Enter" else name
                call("Input.dispatchKeyEvent", dict(params, type="keyDown", text=text, unmodifiedText=text))
                call("Input.dispatchKeyEvent", dict(params, type="keyUp"))

            def screenshot(name):
                """Capture the rendered viewport for the component documentation."""
                if "--screenshots" in sys.argv:
                    data = call("Page.captureScreenshot", {"format": "png"})["data"]
                    (ROOT / "templates" / "HTMLKit" / "screenshots" / name).write_bytes(base64.b64decode(data))

            def expanded_state():
                """Read the disclosure's state from the browser accessibility tree."""
                tree = call("Accessibility.getFullAXTree")["nodes"]
                toggle = next(node for node in tree if node.get("name", {}).get("value") == "Toggle Documentation")
                return next(prop["value"]["value"] for prop in toggle["properties"] if prop["name"] == "expanded")

            call("Emulation.setDeviceMetricsOverride", {"width": 1200, "height": 800, "deviceScaleFactor": 1, "mobile": False})
            call("Runtime.enable")
            for _ in range(100):
                if evaluate("document.readyState === 'complete' && !!document.querySelector('.rdoc-sidebar')"):
                    break
                time.sleep(.1)
            else:
                raise AssertionError("Sidebar did not load")
            assert evaluate("document.querySelector('.rdoc-sidebar').getAttribute('aria-label')") == "Documentation"
            assert evaluate("document.querySelectorAll('.rdoc-sidebar a').length") == 4
            assert evaluate("document.querySelectorAll('.rdoc-sidebar details').length") == 3
            assert evaluate("document.querySelector('.rdoc-sidebar > details').open")
            assert expanded_state()
            assert evaluate("""(() => {
                const pane = document.querySelector('.rdoc-sidebar').getBoundingClientRect();
                return pane.left === 0 && pane.top === 0 && pane.height === innerHeight &&
                       document.querySelector('.rdoc-page').getBoundingClientRect().left >= pane.right;
            })()""")
            assert not evaluate("document.querySelector('.rdoc-sidebar li details').open")
            evaluate("document.querySelector('.rdoc-sidebar li details > summary').focus()")
            key("Enter", "Enter", 13)
            assert evaluate("document.querySelector('.rdoc-sidebar li details').open")
            evaluate("document.querySelectorAll('.rdoc-sidebar li details > summary')[1].focus()")
            key(" ", "Space", 32)
            assert evaluate("document.querySelectorAll('.rdoc-sidebar li details')[1].open")
            assert evaluate("getComputedStyle(document.activeElement).outlineStyle !== 'none'")
            assert evaluate("document.querySelectorAll('.rdoc-sidebar li details')[1].querySelector('a').textContent.trim()") == "Next steps"
            screenshot("sidebar-expanded.png")
            evaluate("""(() => {
                const list = document.querySelector('.rdoc-sidebar > details > ul');
                for (let i = 0; i < 80; i++) {
                    const item = document.createElement('li');
                    item.className = 'scroll-test';
                    item.textContent = 'Long navigation item ' + i;
                    list.appendChild(item);
                }
                const filler = document.createElement('div');
                filler.id = 'scroll-test';
                filler.style.height = '3000px';
                document.querySelector('main').appendChild(filler);
                window.scrollTo(0, 500);
            })()""")
            assert evaluate("window.scrollY > 0")
            assert evaluate("document.querySelector('.rdoc-sidebar').getBoundingClientRect().top === 0")
            assert evaluate("document.querySelector('.rdoc-sidebar').scrollTop === 0")
            evaluate("window.savedScroll = window.scrollY; document.querySelector('.rdoc-sidebar').scrollTop = 500")
            assert evaluate("document.querySelector('.rdoc-sidebar').scrollTop > 0 && window.scrollY === window.savedScroll")
            assert evaluate("document.querySelector('.rdoc-sidebar > details > summary').getBoundingClientRect().top >= 0")
            evaluate("""(() => {
                document.querySelectorAll('.scroll-test').forEach(item => item.remove());
                document.querySelector('#scroll-test').remove();
                document.querySelector('.rdoc-sidebar').scrollTop = 0;
                window.scrollTo(0, 0);
            })()""")
            evaluate("document.querySelector('.rdoc-sidebar > details > summary').focus()")
            key("Enter", "Enter", 13)
            assert not evaluate("document.querySelector('.rdoc-sidebar > details').open")
            assert not expanded_state()
            assert not evaluate("document.querySelector('.rdoc-sidebar a').checkVisibility()")
            assert evaluate("""(() => {
                const pane = document.querySelector('.rdoc-sidebar').getBoundingClientRect();
                const toggle = document.querySelector('.rdoc-sidebar > details > summary').getBoundingClientRect();
                return pane.left === 0 && pane.width <= 60 && pane.height <= 60 &&
                       toggle.width >= 44 && toggle.height >= 44 &&
                       !document.querySelector('.rdoc-sidebar > details > summary span').checkVisibility();
            })()""")
            screenshot("sidebar-collapsed.png")
            key(" ", "Space", 32)
            assert evaluate("document.querySelector('.rdoc-sidebar > details').open")
            assert expanded_state()
            key("Tab", "Tab", 9)
            assert evaluate("document.activeElement === document.querySelector('.rdoc-sidebar a')")
            assert evaluate("getComputedStyle(document.activeElement).outlineStyle !== 'none'")
            call("Emulation.setDeviceMetricsOverride", {"width": 375, "height": 800, "deviceScaleFactor": 1, "mobile": True})
            assert evaluate("""(() => {
                const pane = document.querySelector('.rdoc-sidebar').getBoundingClientRect();
                return pane.left === 0 && pane.top === 0 && pane.height === innerHeight && pane.right < innerWidth;
            })()""")
            assert evaluate("document.documentElement.scrollWidth <= window.innerWidth")
            evaluate("document.querySelector('.rdoc-sidebar > details > summary').focus()")
            key("Enter", "Enter", 13)
            assert evaluate("document.querySelector('.rdoc-sidebar').getBoundingClientRect().width <= 60")
            assert not expanded_state()
            key("Enter", "Enter", 13)
            assert expanded_state()
            assert evaluate("new URL(document.querySelectorAll('.rdoc-sidebar a')[1].href).pathname.endsWith('/guide.html')")
            evaluate("document.querySelectorAll('.rdoc-sidebar a')[1].click()")
            for _ in range(100):
                if evaluate("location.pathname.endsWith('/guide.html') && document.readyState === 'complete'"):
                    break
                time.sleep(.1)
            else:
                raise AssertionError("Guide page link did not navigate")
            assert evaluate("document.title") == "Guide"
            connection.close()
        finally:
            browser.terminate()
            browser.wait(timeout=10)


if __name__ == "__main__":
    main()
