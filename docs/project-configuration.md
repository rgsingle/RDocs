# Project configuration

The `build` command uses one project file for document rendering and asset copying. The same schema supports Markdown/raw outputs and HTML pages.

The project file declares `sourceDirectory` and `outputDirectory`. An optional `templateDirectory` selects custom HTML templates; when omitted, HTML outputs use the built-in kit. Those directory paths are resolved relative to the project file. Optional `data` is a YAML mapping of values applied to each top-level document after its local and imported values.

`RDocs.exe build project.yaml --line-endings lf` or `--line-endings crlf` converts line endings in every generated document after rendering, including code blocks. Omitting the option preserves existing output behavior. Asset copies, templates, and source files are not converted. See the [CLI guide](cli.md#output-line-endings) for details.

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

`template` must be a lowercase `.html` filename; when omitted, `page.html` is selected. A supplied `templateDirectory` overrides the embedded kit file by file; a named page absent from both sources is an error. The canonical HTML and asset kit is in `src/RDocs.Core/Rendering/HTML/Templates` and embedded in Core. Published applications do not include a separate template directory. The example configurations use `html-templates` exported by `init`; they do not bundle their own assets or template kits. When authoring your own project, supply that directory or omit `templateDirectory` to use the built-ins, and provide CSS and JavaScript through the asset declaration. The project file uses the same YAML subset as [document data](yaml-data.md); unknown keys, directives, and invalid declarations are errors.

The supplied `page.html` links to `{{assetBasePath}}style.css` and `{{assetBasePath}}rdocs.js`. When `assets` is declared, the prefix is the URL-encoded relative path from each HTML page to the asset destination, ending in `/`. For example, an `assets` destination gives `assets/rdocs.js` for a root page and `../assets/rdocs.js` for a page one directory deeper. Include both files in your declared asset source; project builds never implicitly add them. Without declared assets the prefix is empty, and you must provide both files beside each default HTML page. Custom shells can use `{{style}}` to inline CSS and can opt into the script with `<script src="{{assetBasePath}}rdocs.js" defer></script>`, or omit either asset. If the script is unavailable or CSP-blocked, procedure steps remain visible but Next buttons stay hidden.

## Site navigation and page contents

Site navigation and the page table of contents are independently opt-in. Navigation is shared by the project's HTML outputs; a `toc` belongs to one output declaration, so the same input can have different settings for different outputs.

![Desktop page with an open nested navigation menu and contents sidebar](assets/navigation-desktop.png)

Desktop: nested navigation alongside the page contents.

![Mobile page with navigation and the contents list above the article](assets/navigation-mobile.png)

Mobile: the contents list stacks above the article.

```yaml
sourceDirectory: content
outputDirectory: output
navigation:
  items:
    - label: Home
      page: index.html
    - label: Guide
      page: guide/index.html
      children:
        - label: Installation
          page: guide/install.html
        - label: Options
          page: guide/install.html
          fragment: options
        - label: External reference
          href: https://example.com/reference
documents:
  - input: index.rdoc
    output: index.html
  - input: guide.rdoc
    output: guide/index.html
  - input: install.rdoc
    output: guide/install.html
    toc:
      enabled: true
      minLevel: 2
      maxLevel: 3
```

`navigation.items` is a nonempty ordered sequence with at most three levels. Every item requires a nonempty `label` and a destination, nonempty `children`, or both. Specify at most one destination: `page` names an exact declared HTML output relative to `outputDirectory`, while `href` accepts an absolute HTTP, HTTPS, or `mailto:` URL or a same-page `#fragment`. With `page`, optional `fragment` is an ASCII heading ID without `#`; it may contain letters, digits, underscores, and hyphens. Links to declared pages are encoded and made relative to the current output page. Duplicate destinations, unsafe URLs, unsupported properties, missing declared HTML outputs, and excess nesting fail project loading with a YAML source location. Fragment existence in another page is not checked.

`toc` is valid only for HTML outputs. It defaults to disabled; when enabled, `minLevel` and `maxLevel` default to 2 and 3. Both must be integers from 1 to 6, with the minimum no greater than the maximum. Headings in that range are listed in document order; a page with no matching headings has no contents landmark. Enabled TOCs generate deterministic ASCII heading IDs when none are explicit, with `section` as a fallback and `-2`, `-3`, etc. to resolve collisions. Explicit IDs are preserved and reserved before generated IDs; duplicate explicit IDs fail rendering when TOC is enabled. Generated IDs may change if headings change, so use explicit IDs for stable links. An RDoc template must produce the Markdown ID syntax through an expression, for example `## Options {{ "{#options}" }}`, because literal `{#` starts an RDoc comment.

The built-in shell supports both features. An existing custom or previously exported page shell must add `{{navigation}}` and/or `{{toc}}` when that feature is enabled; otherwise rendering fails with the missing slot. For a TOC, a custom heading component must retain `{{idAttribute}}`. Update customized copies of `style.css` and `rdocs.js` from the current kit (or add equivalent styling and behavior); `init` does not replace existing project files. All menu links and TOC links remain available when JavaScript is unavailable. With the global script, menu buttons toggle nested lists, Tab navigates links, Enter/Space activate buttons, and Escape closes the nearest menu and restores focus. Narrow screens stack the contents above the article.

## Example

The checked-in [`project.yaml`](examples/project.yaml) demonstrates Markdown and HTML documents, project data, a selected page template, and copied assets. After [building the CLI and setting `PATH`](../README.md#quick-start), create a fresh project from the repository root in Command Prompt:

```console
RDocs.exe init mixed-example
copy /y docs\examples\site-content\*.rdoc mixed-example\content\
copy /y docs\examples\site-content\static\notice.txt mixed-example\assets\notice.txt
copy /y docs\examples\project.yaml mixed-example\project.yaml
RDocs.exe build mixed-example\project.yaml
```

Choose a new `mixed-example` directory or an existing empty one. `init` supplies the HTML templates, CSS, and JavaScript; the copy commands deliberately replace its sample document/configuration and add the example content. Rebuild with only the final command; do not rerun `init` in a nonempty directory. The checked-in YAML alone is not a self-contained project.

The initialized example keeps its `content`, `html-templates`, `assets`, and `output` roots separate, so the source and output trees do not overlap. It writes `index.md`, `index.html`, `about/index.html`, `assets/style.css`, `assets/rdocs.js`, and `assets/notice.txt` beneath `mixed-example/output/`. All documents are evaluated as RDoc before extension-based output rendering; a failed evaluation is never used as raw Markdown. HTML content is escaped and URLs follow the renderer's default safety policy. Templates are trusted HTML.

Build first renders all declared documents into an isolated temporary directory, then copies the rendered documents and declared assets into the final output directory. A render error occurs before publication and leaves final outputs untouched. During final publication, a later error can leave earlier completed outputs in place. Declared file destinations are replaced; unrelated files are preserved. Temporary rendered files are cleaned up after success or failure.

For iterative authoring, `RDocs.exe build-live project.yaml` continuously rebuilds affected outputs. Unlike one-shot `build`, it publishes an escaped HTML error page for an individual HTML document that fails, while retaining the last raw output on failure. See [Develop a static site with `build-live`](build-live.md) for the workflow and the [CLI guide](cli.md#continuous-build) for monitoring, replacement, cleanup, and recovery behavior.

The build writes its resolved roots first, then reports each document after temporary rendering and again after publication, and each asset file or directory as its operation completes. On failure, stderr identifies whether project loading, document rendering, or final publication failed. A render failure does not publish final outputs; a publication failure can leave earlier completed outputs. These messages describe this invocation, not the entire output tree. See the [CLI guide](cli.md#diagnostics-and-exit-codes) for streams and exit codes.

Core callers load an `RDocProject`, call `Render()` to prepare its documents, then call `Build()` on the same instance to publish them and copy assets. `Build()` removes the temporary render directory on success or failure; dispose the project after use to clean up if the build was not attempted or cleanup must be retried. `Build()` requires a successful render; rendering again while a workspace exists is rejected. Processing failures carry operation and cleanup context in `RDocProjectBuildException`. If publication and temporary render cleanup both fail, the publication failure remains primary and the cleanup exception and path are in its `Data` entries `RDocs.RenderCleanupError` and `RDocs.RenderTemporaryPath`. Reporting callbacks run immediately after each document render, document publication, asset-file copy, or asset-directory preparation succeeds. Processing errors are reported as `RDocProjectBuildException` with the original error as its inner exception.

## Flat templates

All custom HTML templates are files directly in the supplied template directory. If no directory is supplied, the embedded kit is used. A supplied directory may contain a complete kit or only overrides: for each requested page, fixed-name Markdown component (such as `paragraph.html`), and `style.css`, the supplied file wins if present; otherwise the matching embedded file is used. `page.html` is the default page shell. A page may name a different page template, such as `custom-page.html`; it must exist in one of the two sources. Unrelated or unused files are ignored, even if invalid. A selected page template must contain `{{title}}` and `{{body}}`. Template HTML is trusted, not sanitized.

Page-template selections must be single filenames with lowercase `.html` extensions; paths and traversal are rejected. Custom file lookup follows the filesystem's case rules; built-in names are case-sensitive. When rendering HTML, a supplied directory must exist and be valid and accessible; a missing, invalid, or inaccessible directory is an error, not a request for built-ins. Raw outputs do not read the template directory. The selected page file, each component needed by the rendered nodes, and `style.css` when `{{style}}` is present are read at render time. A needed override that is unreadable or a malformed HTML template fails rather than falling back. Subsequent renders see custom file changes. See [HTML customization](html-customization.md) for the template placeholder rules.

The canonical files are in `src/RDocs.Core/Rendering/HTML/Templates`. Run `RDocs.exe init my-project` to create a runnable project with editable HTML files in `html-templates`, CSS and JavaScript in the separate root `assets` folder, and an asset declaration that copies that folder to `output/assets`.

Initialization also exports the editable `content/_includes/procedure.rdoc` include for [YAML-driven interactive procedures](markdown-extensions.md#yaml-driven-procedures). Keep it in the source tree rather than the HTML component directory. Existing projects must install the include and merge the current runtime/assets explicitly; their copies are never automatically replaced.

## Path safety

The source directory and declared input and asset-source paths must exist; the output directory may be absent. The source, template, and asset-source directories must not overlap the output tree. Document inputs and outputs and asset destinations must be relative to their declared roots and cannot contain `..` segments. Asset sources are also relative to `sourceDirectory`; existing source-contained declarations retain their behavior. A source containing `..` is allowed only when it resolves strictly inside the project file's directory, for example `../assets` alongside `content`; it cannot select the project root itself, escape it, or use an absolute path. Document output paths must not overlap one another or asset destinations. Comparisons use the operating system's path casing rules.

Project validation checks paths lexically. Build additionally rejects symbolic links and junctions in configured paths, asset entries, and output path components, and checks output conflicts before writing. This deliberately conservative policy also rejects linked ancestors of the supplied roots. It does not guard against concurrent filesystem changes between checking and use; build only in a trusted workspace that other processes cannot modify during the run.
