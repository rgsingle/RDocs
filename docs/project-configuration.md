# Project configuration

The `build` command uses one project file for document rendering and asset
copying. The same schema supports Markdown/raw outputs and HTML pages, replacing
the former separate batch-project and site-manifest examples.

The project file declares `sourceDirectory` and `outputDirectory`. If any
document output has a case-insensitive `.html` extension, it must also declare
`templateDirectory`; otherwise, it is optional. Those directory paths are resolved
relative to the project file. Optional `data` is a YAML mapping of values
applied to each top-level document after its local and imported values. The
reserved `data.sidebarNavigation` key may hold an ordered sequence of sidebar
links, each with a `label` and `url`; links and labels are authored explicitly
and are not inferred from document declarations. A top-level entry may also
have a `children` sequence containing one level of child mappings with `label`
and `url`. Child mappings cannot contain further children. An omitted or null
value produces no menu.

Each document entry has an `input` relative to `sourceDirectory` and an `output`
relative to `outputDirectory`. Inputs are `.rdoc` files. The output extension
determines rendering: `.html` outputs parse the evaluated RDoc result as
Markdown and render HTML; all other extensions receive the evaluated result
as raw text. HTML documents may specify an optional `template` filename.
The optional `assets` mapping declares a source directory relative to
`sourceDirectory` and a destination directory relative to `outputDirectory`;
files and directories are copied recursively with their bytes preserved.

```yaml
sourceDirectory: content
templateDirectory: templates
outputDirectory: output
data:
  edition: "Example build"
  sidebarNavigation:
    - label: Getting started
      url: /guide/index.html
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

The list order is the navigation order. The default `page.html` shell includes
the optional `{{sidebarNavigation}}` slot; custom shells can add that slot where
the sidebar should appear. URLs are emitted as authored (with HTML attribute
escaping and the renderer's existing link safety policy). Use a URL that works
from every page using this shared list: root-relative URLs work across nested
outputs when hosted at the origin root, while a deployment under a path prefix
must include that prefix. No output-path inference or per-page URL rewriting
occurs. The project keeps the original `data` mapping for RDoc evaluation and
passes a validated, immutable sidebar-only view to HTML page rendering.

`template` must be a lowercase `.html` filename directly inside
`templateDirectory`; when omitted, `page.html` is selected. Every required
component template is also read directly from that directory. The canonical
HTML templates are in `src/RDocs.Core/Rendering/HTML/Templates`; the
application build and publish outputs include them in a `templates` directory
beside the application. This checkout has no root `templates/` directory.
The checked-in example points to that canonical template directory using a
path relative to its project file. When copying the example elsewhere, retain
that relative layout or update `templateDirectory` to the canonical files.
The project file uses the same YAML subset as [document data](yaml-data.md);
unknown keys, directives, and invalid declarations are errors.

The supplied `page.html` links `{{assetBasePath}}rdocs.css`. When `assets` is
declared, the prefix is the URL-encoded relative path from each HTML page to the
asset destination, ending in `/`. For example, an `assets` destination gives
`assets/rdocs.css` for a root page and `../assets/rdocs.css` for a page one
directory deeper. Stage `rdocs.css` in the declared asset source to copy it;
build does not add it implicitly. Without an `assets` declaration, the prefix
is empty and the stylesheet must be placed beside each generated page. Custom
page shells may use or omit `{{assetBasePath}}`.

## Migration

The old batch schema must add `sourceDirectory`; its document inputs are now
relative to that directory. For an old site manifest, move the source, template,
and output directory arguments into `sourceDirectory`, `templateDirectory`,
and `outputDirectory`, rename `pages` to `documents`, and rename each page's
`source` and `destination` to `input` and `output`. Asset keys are unchanged.
Invoke `build project.yaml`; `generate` is no longer available.

The checked-in [`project.yaml`](examples/project.yaml) demonstrates Markdown
and HTML documents, project data including an authored sidebar list, a selected
page template, and copied assets.
From the repository root, build and run it with:

```powershell
Copy-Item src\RDocs.Core\Rendering\HTML\Templates\rdocs.css docs\examples\site-content\static\rdocs.css
dotnet run --project src\RDocs -- build docs\examples\project.yaml
```

The copy stages the canonical stylesheet as an example asset; repeat it after
changing the template CSS. It is not a separate maintained stylesheet.
The example keeps its `site-content`, canonical template, and `output` roots separate,
so the source and output trees do not overlap. It writes `index.md`, `index.html`,
`about/index.html`, `assets/rdocs.css`, and `assets/notice.txt` beneath
`docs/examples/output/`. All documents are evaluated
as RDoc before extension-based output rendering; a failed evaluation is never
used as raw Markdown. HTML content is escaped and URLs follow the renderer's
default safety policy. Templates are trusted HTML.

## Menu example

The checked-in example renders the same authored top-level `Home` and `About`
entries on both HTML pages. `Home` includes one child entry, `Welcome`. The
default `page.html` shell places the optional `{{sidebarNavigation}}` menu at
the top of the page before the document content. With the default stylesheet,
child links drop down when their parent is hovered or receives keyboard focus.
On touch-oriented devices, child links remain visible.

![Home page rendered with project-authored sidebar navigation](screenshots/sidebar-navigation-home.png)

*The home page shows the child link while the parent menu is open.*

![About page rendered with the same project-authored sidebar navigation](screenshots/sidebar-navigation-about.png)

*The About page uses the same shared menu while rendering its own page content.*

Build replaces existing files at declared document and asset destinations
without deleting unrelated files. It produces outputs as it proceeds, so a
later error can leave earlier outputs in place; rerunning replaces those
destinations again. Remove stale outputs manually if declarations have been
removed.

## Flat templates

All HTML templates are files directly in the supplied template directory.
`page.html` is the default page shell. A page may name a different page
template, such as `custom-page.html`. Each Markdown component requires its
own fixed filename, such as `paragraph.html`; no embedded fallback is used.
The fixed sidebar component files are `sidebar-navigation.html` and
`sidebar-navigation-item.html`; they are required only when a nonempty
`data.sidebarNavigation` is supplied and the selected shell contains
`{{sidebarNavigation}}`. The item component also requires `{{children}}` to
support the one-level child list. The default shell includes the optional slot; existing
custom shells remain valid with only `{{title}}` and `{{body}}`, and opt in by
adding the slot. Standalone `render` has no project data and does not render a
sidebar. The renderers do not scan the directory. Unrelated or unused files
are ignored, even if invalid. A selected page template must contain
`{{title}}` and `{{body}}`. Template HTML is trusted, not sanitized.

Page-template selections must be single filenames with lowercase `.html`
extensions; paths and traversal are rejected. File lookup follows the
filesystem's case rules. The selected page file and each component needed
by the rendered nodes are read and validated at render time. Missing or
invalid required templates fail at that point, and subsequent renders see
file changes. See the [rendering architecture](architecture.md#markdown-html-rendering)
for the template placeholder rules.

The canonical example files are in
`src/RDocs.Core/Rendering/HTML/Templates`. Application build and publish
outputs include these files in a `templates` folder beside the application.
This folder can be passed as the template directory.

## Path safety

The source directory and declared input and asset-source paths must exist; the
output directory may be absent. The source and output directories must not
overlap, nor may the template and output directories. Document inputs and
outputs, plus asset source and destination paths, must be relative to their
declared roots and cannot contain `..` segments. Document output paths must not
overlap one another or asset destinations. Comparisons use the operating
system's path casing rules.

Project validation checks paths lexically. Build additionally rejects symbolic
links and junctions in configured paths, asset entries, and output path
components, and checks output conflicts before writing. This deliberately
conservative policy also rejects linked ancestors of the supplied roots. It
does not guard against concurrent filesystem changes between checking and use;
build only in a trusted workspace that other processes cannot modify during
the run.
