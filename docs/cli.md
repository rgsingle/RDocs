# Command-Line Interface

Build the Windows x64 CLI as described in the [quick start](../README.md#quick-start).
The executable is `build\RDocs.exe` at the repository root. The examples below
use Windows Command Prompt and assume that directory is on `PATH`; alternatively,
replace `RDocs.exe` with its quoted absolute path.

Examples using the same output filename are alternatives; `render` does not
overwrite an existing file.

## Render

The `render` command takes one input `.rdoc` path and one output path:

```console
RDocs.exe render example.rdoc --output out.md
```

The output path can be supplied positionally or with `--output` (`-o`):

```console
RDocs.exe render example.rdoc out.md
RDocs.exe render example.rdoc -o out.md
```

The input is evaluated as an RDoc before output is written. An output path with a case-insensitive `.html` extension is rendered as HTML: the RDoc result is parsed as Markdown and rendered with built-in HTML templates by default. To override templates, select a flat HTML template directory with `--templates`; this option applies only to `.html` output:

```console
RDocs.exe render example.rdoc --output out.html --templates path\to\templates
```

For each page, component, and `style.css`, a supplied file overrides the matching embedded file; an absent file falls back to the embedded kit. The supplied directory itself must exist and be valid and accessible. A needed override that is unreadable or a malformed HTML template fails rather than falling back; a named page absent from both sources fails. Unused files are not validated. The default `page.html` uses `{{style}}` to inline the resolved `style.css` in a `<style>` element. A custom page shell may omit `{{style}}`, in which case it does not require the stylesheet. CSS syntax is not validated. Custom page templates can also use the optional `{{assetBasePath}}` placeholder for explicitly managed assets; a project with declared assets calculates a relative URL prefix to their destination.

Other output extensions receive the rendered RDoc text as raw UTF-8 without a byte-order mark; Markdown, HTML, and expression values are not escaped or converted in this mode except for an explicitly requested line-ending conversion described below. A single `render` never overwrites an existing output file. Rendering completes before output is written, and the output is published only after it has been fully written.

## Batch Build

Use `RDocs.exe build project.yaml` to render documents and copy assets from one project configuration. The project file declares source and output directories, and optionally an HTML template directory, project data, documents, and assets:

```yaml
sourceDirectory: content
templateDirectory: templates
outputDirectory: output
data:
  edition: "Example build"
documents:
  - input: guide.rdoc
    output: guide.md
  - input: index.rdoc
    output: index.html
    template: page.html
assets:
  source: static
  destination: assets
```

See [`docs/examples/project.yaml`](examples/project.yaml) for a runnable mixed-output project. Project directory paths are relative to the project file; document `input` paths are relative to `sourceDirectory`, while document `output` paths and asset destinations are relative to `outputDirectory`. Document inputs must be `.rdoc` files. The output extension selects the behavior: `.html` (case-insensitive) invokes Markdown-to-HTML rendering, while other extensions receive the rendered RDoc text unchanged. An optional document `template` selects a page shell and is valid only for `.html` outputs; it must be a lowercase `.html` filename available in the override directory or embedded kit.

`templateDirectory` is optional; when omitted, HTML output uses the embedded kit. If supplied, it provides per-file overrides as described above; when rendering HTML, the directory must be valid and accessible even if it contains no overrides. Raw output does not read the template directory. `data`, when present, is a YAML mapping applied to each listed document after its imported and local YAML data. Keys are case-sensitive, and matching values are replaced shallowly, including by null. Project data is scoped to each top-level document: included documents receive their own data and only values explicitly passed with `INCLUDE ... WITH`. Omit `data` to apply no overrides. The project uses the same YAML subset as [document data](yaml-data.md).

For example, this project uses the built-in kit without an asset declaration:

```yaml
sourceDirectory: content
outputDirectory: output
documents:
  - input: index.rdoc
    output: index.html
  - input: guide.rdoc
    output: guide/index.html
```

Both pages include the built-in stylesheet inline; no stylesheet asset is published.

Build first renders every document into a temporary directory, then publishes those rendered documents and copies declared assets into the output directory. The output directory is created if needed; declared files replace existing files, and unrelated files are preserved. A document render failure occurs before publication, so it leaves final outputs untouched. A later publication failure can leave earlier published files in place. See the [project configuration guide](project-configuration.md) for path restrictions and the complete HTML template requirements.

A build writes its resolved project and output roots to standard output, then prints each document after rendering to temporary storage and again after publication, with its selected `HTML` or `raw` mode. It prints each asset file after it is copied as bytes, regardless of extension, and each asset directory after it is prepared. `published` and `copied` do not indicate whether a destination previously existed. An empty asset tree still reports its prepared directory.

On failure, the diagnostic goes to standard error and identifies whether project loading, document rendering, or final publication failed, with paths where known. Successful operations already printed to standard output remain completed; the failed operation is not reported as successful. A render-stage failure leaves final outputs untouched; a publication-stage failure may leave earlier outputs in place. Temporary render files are removed after the build or on failure. If cleanup fails, the diagnostic also identifies the temporary path and says it may remain.

## Output line endings

Both `render` and `build` accept `--line-endings lf` or `--line-endings crlf`:

```console
RDocs.exe render example.rdoc --output example.html --line-endings crlf
RDocs.exe build project.yaml --line-endings lf
```

By default, rendered output retains its existing line endings. When the option is supplied, all CRLF, LF, and lone CR sequences in each completed generated document are converted to the chosen format before writing, including line endings inside inline CSS, code blocks, and other literal content. This applies to HTML and raw/Markdown outputs; copied assets, template and stylesheet source files, source documents, and files created by `init` are not converted. Values are case-insensitive; other values are usage errors.

## Create a project

`RDocs.exe init my-project` creates a runnable example in a new directory or an existing empty directory. Its parent must already exist. Existing files, nonempty directories, and linked paths are rejected; nothing is overwritten. On a conflict during initialization, previously created project files may remain and are reported.

The project contains `project.yaml`, a `content/index.rdoc` example, and the complete editable HTML/CSS kit in `templates`. Build it with `RDocs.exe build my-project\project.yaml`; edit `templates/style.css` to change the inline styling.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help`, `RDocs.exe build --help`, or `RDocs.exe init --help` for command help. `RDocs.exe help <command>` is equivalent.

## Diagnostics and Exit Codes

Invalid arguments produce a usage diagnostic. Input, parsing, rendering, output, and initialization failures produce a processing diagnostic. A single `render` rejects an existing destination; `build` replaces destinations declared in the project. Help, initialization, and build operation messages use stdout; errors use stderr. Successful single-document renders remain quiet.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | Project initialization or loading, input loading, parsing, rendering, or output writing failed. |
| `2` | The command line is invalid. |

## Known Limitations

YAML `%IMPORT` cycles are rejected with a diagnostic identifying the import that closes the cycle. Counted `FOR` loops have no maximum iteration limit; keep loop bounds appropriate for the work being rendered.
