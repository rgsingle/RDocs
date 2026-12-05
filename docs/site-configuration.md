# Site configuration

`RDocs.Core.SiteGenerator.SiteConfigurationLoader` loads a site manifest and
validates its inputs. `SiteGenerator` uses this configuration to generate a site,
and the CLI exposes the same pipeline as `generate`.

The loader requires four paths: a manifest file, document source directory,
flat template directory, and output directory. Relative arguments are
resolved against the current working directory. Paths inside the manifest
are relative to their designated roots, not to the manifest file:

```yaml
pages:
  - source: guide/start.rdoc
    destination: guide/index.html
  - source: about.rdoc
    destination: about.html
    template: custom-page.html
assets:
  source: static
  destination: assets
```

`pages` is a non-empty sequence. Each `source` is an existing `.rdoc` file
under the document source directory, and each `destination` is an `.html`
path under the output directory. An optional `template` is a filename in the
template directory; when omitted, it selects `page.html`.

The optional `assets` mapping declares exactly one source folder and one
destination folder. Its `source` is relative to the document source directory;
its `destination` is relative to the output directory. Generation copies files
and directories recursively, preserving file bytes.

```csharp
var site = SiteConfigurationLoader.Load(
    "site.yaml", "content", "templates", "output");
new SiteGenerator(site).Generate();
```

The loader returns absolute paths, an ordered read-only list of pages, and an
optional asset folder. It validates page-template filenames but does not read
or require template files; it does not create the output directory. The
manifest uses the existing [YAML subset](yaml-data.md), but site manifests do
not support YAML directives. Unknown keys and invalid declarations are errors.

From the repository root, build and run the checked-in example with:

```console
dotnet run --project src\RDocs -- generate docs\examples\site.yaml docs\examples\site-content src\RDocs\bin\Debug\net10.0\templates docs\examples\site-output
```

The output contains two HTML pages and `assets/notice.txt`. The four paths
are always supplied explicitly and resolve relative to the working directory.
Each page is evaluated as an RDoc (including its data and includes) before
Markdown-to-HTML rendering; a failed evaluation is never used as raw Markdown.
HTML content is escaped and URLs follow the renderer's default safety policy.
Templates are trusted HTML.

Generation replaces existing files at declared page and asset destinations
without deleting unrelated files. It checks paths and collisions before writing,
then publishes each file individually. A later error can leave earlier outputs
in place; rerunning replaces those destinations again. Remove stale outputs
manually if declarations have been removed.

## Flat templates

All HTML templates are files directly in the supplied template directory.
`page.html` is the default page shell. A page may name a different page
template, such as `custom-page.html`. Each Markdown component requires its
own fixed filename, such as `paragraph.html`; no embedded fallback is used.
The renderers do not scan the directory. Unrelated or unused files are
ignored, even if invalid. A selected page template must contain `{{title}}`
and `{{body}}`. Template HTML is trusted, not sanitized.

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

Manifest paths cannot be rooted or contain `..` segments. Input files and
directories must exist. The output directory may be absent, but it must not
overlap the document source, template, or asset source trees. Page destinations
must not overlap one another or the asset destination directory. Comparisons
use the operating system's path casing rules.

The loader's checks are lexical. Generation additionally rejects symbolic links
and junctions in configured paths, asset entries, and output path components,
and checks output conflicts before writing. This deliberately conservative policy
also rejects linked ancestors of the supplied roots. It does not guard against
concurrent filesystem changes between checking and use; generate only in a
trusted workspace that other processes cannot modify during the run.
