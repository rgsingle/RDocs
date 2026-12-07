# Command-Line Interface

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

The original two-path command form remains supported:

```console
RDocs.exe example.rdoc out.md
```

The input is evaluated as an RDoc before output is written. An output path with a case-insensitive `.html` extension is rendered as HTML: the RDoc result is parsed as Markdown and rendered with built-in HTML templates by default. To use custom templates, select a flat HTML template directory with `--templates`; this option applies only to `.html` output:

```console
RDocs.exe render example.rdoc --output out.html --templates path\to\templates
```

The built-in `page.html` links `rdocs.css` beside a standalone generated page. Built-in rendering publishes the stylesheet there, reuses an identical file, and fails without overwriting different existing content. With custom templates, `render` does not publish CSS automatically. A project with declared assets instead calculates a relative URL prefix to the asset destination; custom page templates can use the optional `{{assetBasePath}}` placeholder or omit the stylesheet link. An explicitly supplied template directory is authoritative: missing or invalid templates are errors, not a fallback to built-ins.

Other output extensions receive the rendered RDoc text as raw UTF-8 without a byte-order mark; Markdown, HTML, and expression values are not escaped or converted in this mode except for an explicitly requested line-ending conversion described below. A single `render` never overwrites an existing output file. Rendering completes before output is written, and the output is published only after it has been fully written.

For built-in HTML, stylesheet conflicts are checked before the page is published. If stylesheet publication succeeds but page publication subsequently fails, the new stylesheet remains and the diagnostic identifies it.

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

See [`docs/examples/project.yaml`](examples/project.yaml) for a runnable mixed-output project. Project directory paths are relative to the project file; document `input` paths are relative to `sourceDirectory`, while document `output` paths and asset destinations are relative to `outputDirectory`. Document inputs must be `.rdoc` files. The output extension selects the behavior: `.html` (case-insensitive) invokes Markdown-to-HTML rendering, while other extensions receive the rendered RDoc text unchanged. An optional document `template` selects a page shell and is valid only for `.html` outputs; it must be a lowercase `.html` filename in the selected built-in or custom kit.

`templateDirectory` is optional; when omitted, HTML output uses the embedded kit. If supplied, its files are used exclusively. `data`, when present, is a YAML mapping applied to each listed document after its imported and local YAML data. Keys are case-sensitive, and matching values are replaced shallowly, including by null. Project data is scoped to each top-level document: included documents receive their own data and only values explicitly passed with `INCLUDE ... WITH`. Omit `data` to apply no overrides. The project uses the same YAML subset as [document data](yaml-data.md).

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

Its pages link to `output/rdocs.css` and `output/guide/rdocs.css` respectively; both are published automatically.

Build first renders every document into a temporary directory, then publishes those rendered documents and copies declared assets into the output directory. The output directory is created if needed; declared files replace existing files, and unrelated files are preserved. A document render failure occurs before publication, so it leaves final outputs untouched. A later publication failure can leave earlier published files in place. See the [project configuration guide](project-configuration.md) for path restrictions and the complete HTML template requirements.

A built-in HTML project publishes `rdocs.css` in the declared asset destination, or beside each HTML page when no assets are declared. Identical existing stylesheets are reused; a different existing stylesheet causes preflight to fail. If the declared asset source contains `rdocs.css`, that explicit asset takes precedence and follows the normal asset overwrite behavior. Custom template directories do not trigger implicit CSS publication.

A build writes its resolved project and output roots to standard output, then prints each document after rendering to temporary storage and again after publication, with its selected `HTML` or `raw` mode. It prints each asset file after it is copied as bytes, regardless of extension, and each asset directory after it is prepared. Newly published built-in stylesheets are reported; identical reused stylesheets are not. `published` and `copied` do not indicate whether a destination previously existed. An empty asset tree still reports its prepared directory.

On failure, the diagnostic goes to standard error and identifies whether project loading, document rendering, or final publication failed, with paths where known. Successful operations already printed to standard output remain completed; the failed operation is not reported as successful. A render-stage failure leaves final outputs untouched; a publication-stage failure may leave earlier outputs in place. Temporary render files are removed after the build or on failure. If cleanup fails, the diagnostic also identifies the temporary path and says it may remain.

## Output line endings

Both `render` and `build` accept `--line-endings lf` or `--line-endings crlf`:

```console
RDocs.exe render example.rdoc --output example.html --line-endings crlf
RDocs.exe build project.yaml --line-endings lf
```

By default, rendered output retains its existing line endings. When the option is supplied, all CRLF, LF, and lone CR sequences in each completed generated document are converted to the chosen format before writing, including line endings inside code blocks and other literal content. This applies to HTML and raw/Markdown outputs; copied assets, templates, source documents, stylesheets, and files created by `init` are not converted. Values are case-insensitive; other values are usage errors.

## Create a project

`RDocs.exe init my-project` creates a runnable example in a new directory or an existing empty directory. Its parent must already exist. Existing files, nonempty directories, and linked paths are rejected; nothing is overwritten. On a conflict during initialization, previously created project files may remain and are reported.

The project contains `project.yaml`, a `content/index.rdoc` example, the complete editable HTML/CSS kit in `templates`, and `content/static/rdocs.css` for publication as a declared asset. Build it with `RDocs.exe build my-project\project.yaml`; edit the stylesheet in `content/static` to change the published styling.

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
