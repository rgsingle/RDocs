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

For each page and component, a supplied file overrides the matching embedded file; an absent file falls back to the embedded kit. The supplied directory itself must exist and be valid and accessible. A needed override that is unreadable or a malformed HTML template fails rather than falling back; a named page absent from both sources fails. Unused files are not validated.

The default `page.html` links to `{{assetBasePath}}style.css` and `{{assetBasePath}}rdocs.js`. A standalone HTML render using the embedded page writes both files beside the output HTML, using matching overrides from `--templates` if present or the embedded assets otherwise. Each existing output asset is left untouched, without reading its source. A directory at either path or a write failure is an error; HTML is not published if asset publication fails. Assets are published without overwriting existing files before the final HTML move; a later failure can leave already published assets in place. The output parent directory must already exist.

A supplied custom page controls its own assets and does not trigger automatic publication. Custom pages may use `{{style}}` inside a `<style>` element to inline CSS, and may opt into the shared script with `<script src="{{assetBasePath}}rdocs.js" defer></script>`; provide the script alongside standalone output yourself, for example from an initialized project's `assets` folder. Omit the tag to omit JavaScript. CSS syntax is not validated. `{{assetBasePath}}` is empty for standalone rendering; a project with declared assets calculates a relative URL prefix to their destination. A CSP must permit the external script; if unavailable or blocked, procedure steps remain visible and Next controls remain hidden.

See [HTML customization](html-customization.md) for page and component placeholders, styles, and script setup.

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

See [`docs/examples/project.yaml`](examples/project.yaml) for a mixed-output configuration and the [example setup](project-configuration.md#example) for commands that initialize its CSS/templates and copy its content into a fresh project. The examples do not bundle duplicate stylesheets or template kits. Project directory paths are relative to the project file; document `input` paths are relative to `sourceDirectory`, while document `output` paths and asset destinations are relative to `outputDirectory`. Document inputs must be `.rdoc` files. The output extension selects the behavior: `.html` (case-insensitive) invokes Markdown-to-HTML rendering, while other extensions receive the rendered RDoc text unchanged. An optional document `template` selects a page shell and is valid only for `.html` outputs; it must be a lowercase `.html` filename available in the override directory or embedded kit.

`templateDirectory` is optional; when omitted, HTML output uses the embedded kit. If supplied, it provides per-file overrides as described above; when rendering HTML, the directory must be valid and accessible even if it contains no overrides. Raw output does not read the template directory. `data`, when present, is a YAML mapping applied to each listed document after its imported and local YAML data. Keys are case-sensitive, and matching values are replaced shallowly, including by null. Project data is scoped to each top-level document: included documents receive their own data and only values explicitly passed with `INCLUDE ... WITH`. Omit `data` to apply no overrides. The project uses the same YAML subset as [document data](yaml-data.md).

For example, this project uses the built-in HTML kit and copies a sibling assets directory:

```yaml
sourceDirectory: content
outputDirectory: output
documents:
  - input: index.rdoc
    output: index.html
  - input: guide.rdoc
    output: guide/index.html
assets:
  source: ../assets
  destination: assets
```

Place `style.css` and `rdocs.js` in the project's `assets` directory (or start with `init` below). The root page links to `assets/style.css` and `assets/rdocs.js`; the nested page uses `../assets/` for both. Project builds copy only declared assets; they do not automatically add them. Without an asset declaration, the default page links to both files beside each HTML page and you must supply them yourself.

Build first renders every document into a temporary directory, then publishes those rendered documents and copies declared assets into the output directory. The output directory is created if needed; declared files replace existing files, and unrelated files are preserved. A document render failure occurs before publication, so it leaves final outputs untouched. A later publication failure can leave earlier published files in place. See the [project configuration guide](project-configuration.md) for path restrictions and the complete HTML template requirements.

A build writes its resolved project and output roots to standard output, then prints each document after rendering to temporary storage and again after publication, with its selected `HTML` or `raw` mode. It prints each asset file after it is copied as bytes, regardless of extension, and each asset directory after it is prepared. `published` and `copied` do not indicate whether a destination previously existed. An empty asset tree still reports its prepared directory.

On failure, the diagnostic goes to standard error and identifies whether project loading, document rendering, or final publication failed, with paths where known. Successful operations already printed to standard output remain completed; the failed operation is not reported as successful. A render-stage failure leaves final outputs untouched; a publication-stage failure may leave earlier outputs in place. Temporary render files are removed after the build or on failure. If cleanup fails, the diagnostic also identifies the temporary path and says it may remain.

## Continuous build

For an example static-site workflow, see [Develop a static site with `build-live`](build-live.md).

Run `RDocs.exe build-live project.yaml` to build immediately and keep the CLI running until Ctrl+C. It checks the project configuration, document inputs and their transitive imports and includes, HTML template overrides, and declared assets for changes. It rebuilds affected documents and copies changed assets; a configuration change rebuilds the project. Checks use content fingerprints at approximately 300 ms intervals, so bursts can be coalesced and no filesystem notification buffer can overflow. Large asset or template trees can make checks more expensive. Files changing during a build are checked again on a subsequent pass.

Like `build`, live builds replace declared document and asset destinations, including files left by earlier builds. Unrelated files are preserved. When a document or asset becomes obsolete during the same live session, the CLI removes its previous output only if it can verify that the session published it and it has not since been modified. It does not remove unknown prior-run files or files in a former output root; modified stale files are reported and preserved.

If an asset changes between a file and a directory, live build replaces a blocking output only when it can verify that the file or directory tree belongs to the current session and contains no modified or unrelated entries. Such blockers are removed before the replacement can be published, so a later publication failure may leave that output absent. Other conflicts are reported and left untouched.

When an HTML document fails on the initial build or a rebuild, the CLI immediately replaces its intended output file with an HTML error page containing the escaped diagnostic, so refreshing the same URL displays the error. After the source is fixed, the successful HTML replaces the error page at that same path. If the error page cannot be written safely, the CLI reports the write failure and keeps monitoring and retrying. A failed raw/Markdown document keeps its previous output. If project loading fails before destinations can be determined, no error page is written. As with `build`, publication is per file and can be partially completed if a later operation fails. Dependencies inside the output directory are rejected to prevent a rebuild loop. Project paths and output safety checks retain the trusted-workspace limitations described in the [project configuration guide](project-configuration.md#path-safety).

`build-live` accepts `--line-endings lf` or `--line-endings crlf` for generated documents and error pages; copied assets are unchanged.

## Output line endings

`render`, `build`, and `build-live` accept `--line-endings lf` or `--line-endings crlf`:

```console
RDocs.exe render example.rdoc --output example.html --line-endings crlf
RDocs.exe build project.yaml --line-endings lf
```

By default, rendered output retains its existing line endings. When the option is supplied, all CRLF, LF, and lone CR sequences in each completed generated document are converted to the chosen format before writing, including line endings inside inline CSS, code blocks, and other literal content. This applies to HTML and raw/Markdown outputs; copied assets, template and stylesheet source files, source documents, and files created by `init` are not converted. Values are case-insensitive; other values are usage errors.

## Create a project

`RDocs.exe init my-project` creates a runnable example in a new directory or an existing empty directory. Its parent must already exist. Existing files, nonempty directories, and linked paths are rejected; nothing is overwritten. On a conflict during initialization, previously created project files may remain and are reported.

The project contains `project.yaml`, a `content/index.rdoc` example, the editable YAML-driven procedure include at `content/_includes/procedure.rdoc`, HTML components in `html-templates`, and `assets/style.css` and `assets/rdocs.js`. See [procedure inputs](markdown-extensions.md#yaml-driven-procedures) for using the include and installing it in an existing project. Build with `RDocs.exe build my-project\project.yaml`; edit `assets/style.css` to change styling. The generated paths are declared separately:

```yaml
sourceDirectory: content
templateDirectory: html-templates
outputDirectory: output
documents:
  - input: index.rdoc
    output: index.html
assets:
  source: ../assets
  destination: assets
```

Asset sources remain relative to `sourceDirectory`, so `../assets` selects the project-root sibling of `content`. The build copies the entire assets folder to `output/assets`; generated pages reference it correctly even when their output paths are nested.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help`, `RDocs.exe build --help`, `RDocs.exe build-live --help`, or `RDocs.exe init --help` for command help. `RDocs.exe help <command>` is equivalent.

## Diagnostics and Exit Codes

Invalid arguments produce a usage diagnostic. Input, parsing, rendering, output, and initialization failures produce a processing diagnostic. A single `render` rejects an existing destination; `build` replaces destinations declared in the project. Help, initialization, and build operation messages use stdout; errors use stderr. Successful single-document renders remain quiet.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | Project initialization or loading, input loading, parsing, rendering, or output writing failed. |
| `2` | The command line is invalid. |

## Known Limitations

YAML `%IMPORT` cycles are rejected with a diagnostic identifying the import that closes the cycle. Counted `FOR` loops have no maximum iteration limit; keep loop bounds appropriate for the work being rendered.
