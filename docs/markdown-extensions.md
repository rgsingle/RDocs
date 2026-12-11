# RDocs Markdown extensions

RDocs recognizes the following extension when converting evaluated Markdown to HTML. See [core Markdown syntax](markdown-syntax.md) for the supported subset and [template syntax](markdown-template.md) for evaluation before Markdown parsing.

## Procedures

For HTML output, an RDocs procedure uses explicit `:::` lines:

````markdown
:::procedure Create a project
:::step Initialize
Run `RDocs.exe init Example`.

```console
RDocs.exe init Example
```
:::endstep
:::step Build
Run the build and inspect the output.
:::endstep
:::endprocedure
````

Procedure and step titles are optional. A procedure must contain at least one step, and each step must have a title or nonblank body. Steps may contain the supported Markdown subset. Each marker occupies its own line, with at most three leading spaces. Code-fenced and escaped markers, for example `\:::procedure`, are literal. A procedure may appear in a blockquote or list item subject to the parser's existing container restrictions; nested procedures are not supported. Malformed procedures report an error at the opening line of the **evaluated Markdown** when rendering HTML. The standalone parser exposes diagnostics and retains the malformed text.

All steps remain visible. With the global `rdocs.js` asset available and JavaScript enabled, each step except the last has a Next button that moves focus and scrolls to the following step, respecting reduced-motion preferences. Next does not modify the URL or browser history. Without the script, including when a content security policy blocks it, Next buttons stay hidden and all steps can still be read and scrolled normally. See [HTML customization](html-customization.md) for script, style, and component setup. Generated step IDs can be linked but may change when the document changes. RDocs does not record progress; input validation below checks entered values, not whether a real-world task was completed.

### Interactive procedure inputs

Add a standalone `:::input` directive inside a step to render a validated control. It is recognized at normal step-body block level, not in fenced code or nested list/blockquote content. Each attribute value must be double-quoted using JSON-string escapes (for example `pass="^ID-\\d+$"`). Unknown, duplicate, or type-incompatible attributes are errors. `type` and `label` are required; `name` is optional metadata, not a validation requirement or DOM ID. Names may repeat, including within a step; each occurrence validates independently. `required` defaults to `true`.

```markdown
:::procedure Inspect equipment
:::step Verify the unit
Confirm the guard, measure the voltage, check the serial number, and optionally inspect a log.
:::input type="checkbox" label="Guard is fitted"
:::input type="number" label="Voltage" validate="value >= 10 && value <= 15"
:::input type="string" label="Serial number" pass="^SN-[0-9]+$" fail="^SN-0+$"
:::input type="file" label="Inspection log" required="false" pass="RESULT: PASS" fail="RESULT: FAIL" flags="i"
:::endstep
:::step Finish
Record the completed inspection.
:::endstep
:::endprocedure
```

The supported types and validation behavior are:

| Type | Required attributes | Validation |
|---|---|---|
| `checkbox` | `label` | Passes when checked. An optional unchecked checkbox is neutral and does not block Next. |
| `number` | `label`, `validate` | Evaluates a bounded expression against `value`. Supports numeric and boolean literals, `value`, parentheses, unary `+`/`-`/`!`, arithmetic `+ - * / %`, comparisons, equality, and logical operators; the final result must be true or false. Expressions are parsed into data and never executed as JavaScript source. |
| `string` | `label`, `pass` and/or `fail` | Tests the entered text against JavaScript-compatible regular expressions. |
| `file` | `label`, `pass` and/or `fail` | Reads the selected file as strict UTF-8 text in the browser, then applies the same patterns. Files over 1 MiB or with invalid UTF-8 produce a validation error. |

`name` values must begin with an ASCII letter and contain at most 64 letters, digits, underscores, or hyphens; labels are limited to 256 characters. `required` accepts only `"true"` or `"false"`. Numeric expressions have a 256-character, 128-node, 32-level limit and use finite IEEE-754 binary64 arithmetic, not the template engine's checked integral/decimal arithmetic. Division by zero or a nonfinite intermediate result is an error, even if a later comparison could produce true. Logical `&&` and `||` operators short-circuit. Calls, properties, assignments, other variables, and `eval` are not supported.

Regex patterns match anywhere in the whole text unless anchored; `m` changes anchor behavior, not line-by-line processing. A matching `fail` always takes precedence over `pass`. If neither pattern matches, a configured `pass` remains unmet (neutral), while a fail-only rule passes. String controls accept up to 65,536 UTF-16 code units. Regex patterns are limited to 512 characters and support each of the `i`, `m`, and `u` flags at most once. They run in disposable workers with a 250 ms time limit; a timeout, invalid pattern, or blocked worker is an explicit error and prevents advancing.

An empty optional input does not block Next. Whitespace-only strings and selected zero-byte files count as supplied values and must pass their rules. The file picker suggests `.txt`, `.log`, and `text/plain` files, but this is not enforced by validation; any selected file is read as strict UTF-8 text. A UTF-8 BOM is accepted and removed. Exactly 1,048,576 bytes is allowed; larger files are rejected before reading. Picking a file is a native browser action; reading and validating its contents requires JavaScript.

Each input displays text and a status state, so results are not communicated by color alone. Next stays disabled until every required input in that step passes; a filled optional input must also pass. Without JavaScript, the controls remain visible, report that validation requires JavaScript, and input steps cannot be advanced through Next. Steps remain readable. For accessibility and custom component requirements, see [HTML customization](html-customization.md#html-templates).

Changing or clearing a value immediately invalidates its old result. Pending checks, failed rules, unmet pass rules, and errors block Next; late results for older values are ignored. The last step still validates its controls but has no Next button. Keyboard users can tab between native controls and activate an enabled Next with Enter or Space.

Malformed attributes and numeric rules report the offending **evaluated-Markdown** line and attribute column during HTML rendering. Browser regex/read errors display the input's evaluated directive location beside its label. These locations do not map back to the original YAML or included template.

### Privacy and browser requirements

File contents and entered values stay in the page: RDocs adds no upload, network request, storage, cookies, logging, or recording endpoint. It does not save or restore progress across fresh page loads. Browser-managed autofill, same-origin scripts, extensions, and trusted custom templates are outside that guarantee. Next is a convenience gate, not a security or audit control: all steps remain visible and readers can scroll past them. Future recording needs separately designed identities, per-occurrence keys, consent, and storage; repeated `name` values are not unique record keys.

The runtime needs modern browser support for Web Workers, Blob URLs, the File API, and `TextDecoder`. Regex validation requires `blob:` in the site's `worker-src` Content Security Policy, in addition to permission for the external `rdocs.js` script. If workers are blocked, RDocs reports an error rather than running regex on the UI thread. Checkbox and numeric rules do not use workers. Chromium-based browsers are covered by the browser tests; other browsers are not yet verified.

### YAML-driven procedures

New projects created with `RDocs.exe init` include the editable `content/_includes/procedure.rdoc` template. It accepts a `procedure` mapping with a single-line `title` and a nonempty `steps` sequence; each step has single-line `title`, Markdown `body`, and an `inputs` sequence (use `[]` for none). These structural keys are required even when their text is empty. Each input has a `type` and `label`, plus the type-specific validation attributes shown above. The step body is rendered before its inputs. Body text is trusted Markdown, so marker-shaped lines can change procedure structure.

The [complete YAML example](examples/procedure-input-validation.rdoc) includes all four input types and the relative `INCLUDE` statement. After [building the CLI and setting PATH](../README.md#quick-start), run these PowerShell commands from the repository root, choosing a new directory:

```powershell
RDocs.exe init procedure-example
Copy-Item docs\examples\procedure-input-validation.rdoc procedure-example\content\index.rdoc -Force
RDocs.exe build procedure-example\project.yaml
```

Open `procedure-example\output\index.html`. The copied example uses normal YAML strings, such as `pass: '^SN-[0-9]+$'`; do not pre-escape them as directive values.

![Checkbox, numeric voltage, string serial number, and local log file all passing, with Next enabled](images/procedure-input-validation.png)

*The real YAML-generated example with all four controls passing.*

![Unchecked required checkbox, failed voltage and serial rules, and an empty optional file input, with Next disabled](images/procedure-input-validation-blocked.png)

*Unmet required inputs block Next; the unselected optional file does not.*

For an existing project, initialize a separate temporary project and copy its `content/_includes/procedure.rdoc` into your content folder. Include it relative to the document with `{% INCLUDE "_includes/procedure.rdoc" WITH procedure AS procedureData %}`. The include uses allowlisted `ProcedureTemplate` helpers for YAML schema checks and JSON-string encoding; the Markdown parser remains responsible for type-specific validation. The template is embedded in the application, not installed as a separate global include directory. Project copies are editable and are never auto-upgraded.

Update or merge the current `assets/rdocs.js`, `assets/style.css`, and any customized procedure component overrides from that fresh project; see the [custom-template contract](html-customization.md#html-templates). Older scripts do not implement input validation. Keep both assets in the project's declared asset tree. `init` rejects nonempty project directories, and standalone renders preserve existing assets, so neither operation upgrades old copies silently.

`build-live` watches the local include, HTML components, and declared assets. A one-shot build fails before publishing on a render error; a live HTML error replaces that document with the existing escaped error page and recovers after the source is fixed. See [continuous builds](cli.md#continuous-build).

Raw Markdown output retains the evaluated `:::` lines unchanged; other Markdown renderers may display or interpret them differently. RDoc template expressions are evaluated before Markdown parsing, including inside code fences.
