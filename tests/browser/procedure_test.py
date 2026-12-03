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
    with tempfile.TemporaryDirectory(prefix=".rdocs-browser-test-", dir=ROOT) as directory:
        temp = Path(directory)
        page = temp / "procedure.html"
        subprocess.run(["dotnet", "run", "--project", str(ROOT / "src" / "RDocs"),
                        "--framework", "net10.0", "--", str(ROOT / "docs" / "HTMLKit" / "procedure-example.rdoc"),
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
                if ([...steps].filter(step => !step.hidden).length !== 1 || steps[0].hidden)
                  throw new Error('Only the first step should be visible');
                if (![...steps].every(step => step.querySelector('.rdoc-procedure-next')))
                  throw new Error('Every step needs Next');
                const create = URL.createObjectURL.bind(URL), revoke = URL.revokeObjectURL.bind(URL);
                window.workerUrlsCreated = 0;
                window.workerUrlsRevoked = 0;
                URL.createObjectURL = blob => { window.workerUrlsCreated++; return create(blob); };
                URL.revokeObjectURL = url => { window.workerUrlsRevoked++; revoke(url); };
                const button = steps[0].querySelector('.rdoc-procedure-next');
                const contrast = () => {
                  const css = getComputedStyle(button);
                  const luminance = color => {
                    const rgb = color.match(/\\d+/g).slice(0, 3).map(Number).map(value => {
                      value /= 255;
                      return value <= .04045 ? value / 12.92 : ((value + .055) / 1.055) ** 2.4;
                    });
                    return .2126 * rgb[0] + .7152 * rgb[1] + .0722 * rgb[2];
                  };
                  const a = luminance(css.color), b = luminance(css.backgroundColor);
                  return (Math.max(a, b) + .05) / (Math.min(a, b) + .05);
                };
                const style = getComputedStyle(button);
                if (button.getBoundingClientRect().height < 44 || parseFloat(style.borderRadius) < 4)
                  throw new Error('Button target or corners are too small');
                if (contrast() < 4.5) throw new Error('Button text contrast is insufficient');
                const enabledBackground = style.backgroundColor;
                button.disabled = true;
                if (contrast() < 4.5 || getComputedStyle(button).cursor !== 'not-allowed' ||
                    getComputedStyle(button).backgroundColor === enabledBackground)
                  throw new Error('Disabled button styling is insufficient');
                button.disabled = false;
                button.focus();
                if (getComputedStyle(button).outlineStyle === 'none')
                  throw new Error('Keyboard focus indicator is missing');
            """)
            position = evaluate("""(() => {
                const rect = document.querySelector('.rdoc-procedure-next').getBoundingClientRect();
                return {x: rect.x + rect.width / 2, y: rect.y + rect.height / 2};
            })()""")
            before_hover = evaluate("getComputedStyle(document.querySelector('.rdoc-procedure-next')).backgroundColor")
            call("Input.dispatchMouseEvent", {"type": "mouseMoved", "x": position["x"], "y": position["y"]})
            if evaluate("getComputedStyle(document.querySelector('.rdoc-procedure-next')).backgroundColor") == before_hover:
                raise AssertionError("Hover should visibly change the button")
            run("""
                const style = getComputedStyle(document.querySelector('.rdoc-procedure-next'));
                const rgb = style.backgroundColor.match(/\\d+/g).slice(0, 3).map(Number).map(value => {
                  value /= 255;
                  return value <= .04045 ? value / 12.92 : ((value + .055) / 1.055) ** 2.4;
                });
                const luminance = .2126 * rgb[0] + .7152 * rgb[1] + .0722 * rgb[2];
                if (style.color !== 'rgb(255, 255, 255)' || 1.05 / (luminance + .05) < 4.5)
                  throw new Error('Hover button text contrast is insufficient');
            """)
            call("Input.dispatchMouseEvent", {"type": "mouseMoved", "x": 1, "y": 1})
            call("Input.dispatchKeyEvent", {"type": "keyDown", "key": "Enter", "code": "Enter",
                                            "text": "\r", "unmodifiedText": "\r", "windowsVirtualKeyCode": 13})
            call("Input.dispatchKeyEvent", {"type": "keyUp", "key": "Enter", "code": "Enter", "windowsVirtualKeyCode": 13})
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
                assert(input.getAttribute('aria-label').includes('Enter the displayed status'), 'input name needs step context');
                assert(button.getAttribute('aria-label').includes('Enter the displayed status'), 'verify name needs step context');
                assert(steps[1].querySelector('.rdoc-procedure-next').getAttribute('aria-label').includes('Record that the setup'),
                  'next name needs step context');
                assert(steps[0].hidden && !steps[1].hidden, 'keyboard advances instruction');
                assert(document.activeElement === steps[1].querySelector('.rdoc-procedure-instruction'), 'focus moves to next instruction');
                steps[1].querySelector('.rdoc-procedure-next').click();
                assert(!steps[1].hidden && steps[1].textContent.includes('before continuing'), 'unchecked step blocked');
                steps[1].querySelector('input').click();
                await wait(steps[1], 'not verified');
                steps[1].querySelector('.rdoc-procedure-next').click();
                assert(!inputStep.hidden && steps[1].hidden, 'acknowledgment advances');
                const next = inputStep.querySelector('.rdoc-procedure-next');
                next.click();
                assert(!inputStep.hidden && inputStep.textContent.includes('Verify this step'), 'unverified input blocked');
                input.value = 'READY'; button.click(); await wait(inputStep, 'Pass:');
                input.value = 'NO'; input.dispatchEvent(new Event('input'));
                assert(inputStep.textContent.includes('Not verified.'), 'editing clears result');
                next.click(); assert(!inputStep.hidden, 'edited input blocks progression');
                button.click(); await wait(inputStep, 'Fail:');
                next.click(); assert(!inputStep.hidden, 'mismatch blocks progression');
                inputStep.dataset.pattern = '['; button.click(); await wait(inputStep, 'Invalid regular expression');
                next.click(); assert(!inputStep.hidden, 'invalid pattern blocks progression');
                inputStep.dataset.pattern = ''; button.click(); await wait(inputStep, 'pattern is required');
                inputStep.dataset.pattern = '(a+)+$'; input.value = 'a'.repeat(30000) + '!';
                button.click(); await wait(inputStep, 'timed out');
                next.click(); assert(!inputStep.hidden, 'timeout blocks progression');
                inputStep.dataset.pattern = '^READY$'; input.value = 'READY';
                inputStep.dataset.failPattern = 'READY'; button.click(); await wait(inputStep, 'fail-pattern matched');
                next.click(); assert(!inputStep.hidden, 'failure pattern overrides acceptance');
                inputStep.dataset.failPattern = '['; input.value = 'NO'; button.click();
                await wait(inputStep, 'Invalid fail-pattern');
                next.click(); assert(!inputStep.hidden, 'invalid failure pattern blocks progression even on mismatch');
                inputStep.dataset.failPattern = ''; button.click(); await wait(inputStep, 'fail-pattern cannot be empty');
                inputStep.dataset.failPattern = '(a+)+$'; input.value = 'a'.repeat(30000) + '!';
                button.click(); await wait(inputStep, 'timed out');
                next.click(); assert(!inputStep.hidden, 'failure pattern timeout blocks progression');
                delete inputStep.dataset.failPattern; input.value = 'READY'; button.click(); await wait(inputStep, 'Pass:');
                inputStep.dataset.failPattern = 'FAULT';
                inputStep.dataset.pattern = '^READY$'; input.value = 'READY';
                input.dispatchEvent(new Event('input')); button.click(); await wait(inputStep, 'Pass:');
                next.click(); assert(inputStep.hidden && !fileStep.hidden, 'verified input advances');
                fileStep.querySelector('button').click(); await wait(fileStep, 'select a file');
                fileStep.querySelector('.rdoc-procedure-next').click();
                assert(!fileStep.hidden, 'missing file blocks progression');
            """)
            document = call("DOM.getDocument")["root"]["nodeId"]
            file_node = call("DOM.querySelector", {"nodeId": document, "selector": ".rdoc-procedure-step input[type=file]"})["nodeId"]
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "not-ready.txt")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('.rdoc-procedure-control button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.querySelector('[role=status]').textContent.includes('fail-pattern matched')) break;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                if (!step.textContent.includes('fail-pattern matched')) throw new Error('File failure pattern not detected');
                step.querySelector('.rdoc-procedure-next').click();
                if (step.hidden) throw new Error('File mismatch advanced');
            """)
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
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "not-ready.txt")]})
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "ready.txt")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('.rdoc-procedure-control button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.querySelector('[role=status]').textContent.includes('Pass:')) break;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                if (!step.textContent.includes('Pass:')) throw new Error('Matching file did not pass');
                step.dataset.failPattern = 'READY';
                step.querySelector('.rdoc-procedure-control button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.querySelector('[role=status]').textContent.includes('fail-pattern matched')) break;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                if (!step.textContent.includes('fail-pattern matched')) throw new Error('Failure pattern did not override file acceptance');
                step.querySelector('.rdoc-procedure-next').click();
                if (step.hidden) throw new Error('File failure pattern advanced');
                step.dataset.failPattern = '[';
                step.querySelector('.rdoc-procedure-control button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.querySelector('[role=status]').textContent.includes('Invalid fail-pattern')) break;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                if (!step.textContent.includes('Invalid fail-pattern')) throw new Error('Invalid file failure pattern was accepted');
                step.dataset.failPattern = 'FAULT';
            """)
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "not-ready.txt")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('.rdoc-procedure-next').click();
                if (step.hidden || !step.textContent.includes('Verify this step'))
                  throw new Error('Changing a verified file must block advancement');
            """)
            call("DOM.setFileInputFiles", {"nodeId": file_node, "files": [str(ROOT / "tests" / "browser" / "ready.txt")]})
            run("""
                const step = document.querySelectorAll('.rdoc-procedure-step')[3];
                step.querySelector('.rdoc-procedure-control button').click();
                for (let i = 0; i < 100; i++) {
                  if (step.querySelector('[role=status]').textContent.includes('Pass:')) break;
                  await new Promise(resolve => setTimeout(resolve, 50));
                }
                if (!step.textContent.includes('Pass:')) throw new Error('Matching file did not pass');
                step.querySelector('.rdoc-procedure-next').click();
                const steps = document.querySelectorAll('.rdoc-procedure-step');
                const progress = document.querySelector('.rdoc-procedure-progress');
                if ([...steps].some(item => !item.hidden)) throw new Error('Steps remain visible after completion');
                if (!progress.textContent.includes('Procedure complete') || document.activeElement !== progress)
                  throw new Error('Completion is not announced or focused');
                if (!window.workerUrlsCreated || window.workerUrlsCreated !== window.workerUrlsRevoked)
                  throw new Error('Worker object URLs were not released');
            """)
            call("Page.enable")
            call("Page.addScriptToEvaluateOnNewDocument", {
                "source": "window.workerBlockedTest = true; URL.createObjectURL = () => { throw new Error('blocked'); };"
            })
            call("Page.reload")
            for _ in range(100):
                if evaluate("window.workerBlockedTest === true && document.readyState === 'complete' && document.querySelectorAll('.rdoc-procedure-step input').length === 3"):
                    break
                time.sleep(.1)
            else:
                raise AssertionError("Procedure did not initialize without worker URLs: " + str(
                    evaluate("({ready:document.readyState, injected:window.workerBlockedTest, inputs:document.querySelectorAll('.rdoc-procedure-step input').length})")))
            run("""
                const steps = document.querySelectorAll('.rdoc-procedure-step');
                steps[0].querySelector('.rdoc-procedure-next').click();
                steps[1].querySelector('input').click();
                steps[1].querySelector('.rdoc-procedure-next').click();
                const step = steps[2];
                step.querySelector('input').value = 'READY';
                step.querySelector('.rdoc-procedure-control button').click();
                if (!step.textContent.includes('verification could not run'))
                  throw new Error('Worker setup failure was not reported');
                step.querySelector('.rdoc-procedure-next').click();
                if (step.hidden) throw new Error('Worker setup failure advanced the procedure');
            """)
            connection.close()
            print("Procedure browser checks passed.")
        finally:
            browser.terminate()
            browser.wait(timeout=10)


if __name__ == "__main__":
    main()
