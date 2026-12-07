# Project configuration

The `build` command uses one project file for document rendering and asset copying. The same schema supports Markdown/raw outputs and HTML pages, replacing the former separate batch-project and site-manifest examples.

The project file declares `sourceDirectory` and `outputDirectory`. An optional `templateDirectory` selects custom HTML templates; when omitted, HTML outputs use the built-in kit. Those directory paths are resolved relative to the project file. Optional `data` is a YAML mapping of values applied to each top-level document after its local and imported values.

`build project.yaml --line-endings lf` or `--line-endings crlf` converts line endings in every generated document after rendering, including code blocks. Omitting the option preserves existing output behavior. Asset copies, templates, and source files are not converted. See the [CLI guide](cli.md#output-line-endings) for details.

Each document entry has an `input` relative to `sourceDirectory` and an `output` relative to `outputDirectory`. Inputs are `.rdoc` files. The output extension determines rendering: `.html` outputs parse the evaluated RDoc result as Markdown and render HTML; all other extensions receive the evaluated result as raw text. HTML documents may specify an optional `template` filename. The optional `assets` mapping declares a source directory relative to `sourceDirectory` and a destination directory relative to `outputDirectory`; files and directories are copied recursively with their bytes preserved.

```yaml
sourceDirectory: content
templateDirectory: templates
outputDirectory: output
data:
  edition: "Example build"
documents:
  - input: guide/start.rdoc
    output: guide/index.html
    template: page.html
  - input: notes.rdoc
    output: notes.md
assets:
  source: static
  destination: assets
```

`template` must be a lowercase `.html` filename; when omitted, `page.html` is selected. A supplied `templateDirectory` overrides the embedded kit file by file; a named page absent from both sources is an error. The canonical HTML/CSS kit is in `src/RDocs.Core/Rendering/HTML/Templates` and embedded in Core; the application build and publish outputs also include it in a `templates` directory beside the application. This checkout has no root `templates/` directory. The checked-in example explicitly points to the canonical template directory using a path relative to its project file. When copying the example elsewhere, update that path or omit `templateDirectory` to use the built-ins. The project file uses the same YAML subset as [document data](yaml-data.md); unknown keys, directives, and invalid declarations are errors.

The supplied `page.html` uses `{{style}}` to inline `style.css`, resolved independently from the page template. A custom shell can omit `{{style}}` and does not then require a stylesheet. Custom page shells may also use `{{assetBasePath}}` for explicitly managed assets. When `assets` is declared, the prefix is the URL-encoded relative path from each HTML page to the asset destination, ending in `/`. For example, an `assets` destination gives `assets/` for a root page and `../assets/` for a page one directory deeper. Without declared assets the prefix is empty. Declared assets, including any independently linked stylesheet, are copied normally.

## Migration

The old batch schema must add `sourceDirectory`; its document inputs are now relative to that directory. For an old site manifest, move the source, template, and output directory arguments into `sourceDirectory`, `templateDirectory`, and `outputDirectory`, rename `pages` to `documents`, and rename each page's `source` and `destination` to `input` and `output`. Asset keys are unchanged. Invoke `build project.yaml`; `generate` is no longer available.

The checked-in [`project.yaml`](examples/project.yaml) demonstrates Markdown and HTML documents, project data, a selected page template, and copied assets. From the repository root, build and run it with:

```console
dotnet run --project src\RDocs -- build docs\examples\project.yaml
```

The example keeps its `site-content`, canonical template, and `output` roots separate, so the source and output trees do not overlap. It writes `index.md`, `index.html`, `about/index.html`, and `assets/notice.txt` beneath `docs/examples/output/`. All documents are evaluated as RDoc before extension-based output rendering; a failed evaluation is never used as raw Markdown. HTML content is escaped and URLs follow the renderer's default safety policy. Templates are trusted HTML.

Build first renders all declared documents into an isolated temporary directory, then copies the rendered documents and declared assets into the final output directory. A render error occurs before publication and leaves final outputs untouched. During final publication, a later error can leave earlier completed outputs in place. Declared file destinations are replaced; unrelated files are preserved. Temporary rendered files are cleaned up after success or failure.

The build writes its resolved roots first, then reports each document after temporary rendering and again after publication, and each asset file or directory as its operation completes. On failure, stderr identifies whether project loading, document rendering, or final publication failed. A render failure does not publish final outputs; a publication failure can leave earlier completed outputs. These messages describe this invocation, not the entire output tree. See the [CLI guide](cli.md#diagnostics-and-exit-codes) for streams and exit codes.

Core callers load an `RDocProject`, call `Render()` to prepare its documents, then call `Build()` on the same instance to publish them and copy assets. `Build()` removes the temporary render directory on success or failure; dispose the project after use to clean up if the build was not attempted or cleanup must be retried. `Build()` requires a successful render; rendering again while a workspace exists is rejected. Processing failures carry operation and cleanup context in `RDocProjectBuildException`. If publication and temporary render cleanup both fail, the publication failure remains primary and the cleanup exception and path are in its `Data` entries `RDocs.RenderCleanupError` and `RDocs.RenderTemporaryPath`. Reporting callbacks run immediately after each document render, document publication, asset-file copy, or asset-directory preparation succeeds. The former `RDocProjectBuilder` API has been removed. Callers must render and build on the loaded `RDocProject` and dispose it after use. Processing errors are reported as `RDocProjectBuildException` with the original error as its inner exception.

## Flat templates

All custom HTML templates are files directly in the supplied template directory. If no directory is supplied, the embedded kit is used. A supplied directory may contain a complete kit or only overrides: for each requested page, fixed-name Markdown component (such as `paragraph.html`), and `style.css`, the supplied file wins if present; otherwise the matching embedded file is used. `page.html` is the default page shell. A page may name a different page template, such as `custom-page.html`; it must exist in one of the two sources. Unrelated or unused files are ignored, even if invalid. A selected page template must contain `{{title}}` and `{{body}}`. Template HTML is trusted, not sanitized.

Page-template selections must be single filenames with lowercase `.html` extensions; paths and traversal are rejected. Custom file lookup follows the filesystem's case rules; built-in names are case-sensitive. When rendering HTML, a supplied directory must exist and be valid and accessible; a missing, invalid, or inaccessible directory is an error, not a request for built-ins. Raw outputs do not read the template directory. The selected page file, each component needed by the rendered nodes, and `style.css` when `{{style}}` is present are read at render time. A needed override that is unreadable or a malformed HTML template fails rather than falling back. Subsequent renders see custom file changes. See the [rendering architecture](architecture.md#markdown-html-rendering) for the template placeholder rules.

The canonical files are in `src/RDocs.Core/Rendering/HTML/Templates`. Application build and publish outputs include these files in a `templates` folder beside the application. This folder can be passed as a custom template directory. `init` also copies the kit into a runnable example project.

## Path safety

The source directory and declared input and asset-source paths must exist; the output directory may be absent. The source and output directories must not overlap, nor may the template and output directories. Document inputs and outputs, plus asset source and destination paths, must be relative to their declared roots and cannot contain `..` segments. Document output paths must not overlap one another or asset destinations. Comparisons use the operating system's path casing rules.

Project validation checks paths lexically. Build additionally rejects symbolic links and junctions in configured paths, asset entries, and output path components, and checks output conflicts before writing. This deliberately conservative policy also rejects linked ancestors of the supplied roots. It does not guard against concurrent filesystem changes between checking and use; build only in a trusted workspace that other processes cannot modify during the run.
