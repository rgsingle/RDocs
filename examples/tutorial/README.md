# Build a site with HTMLKit

This walkthrough creates a two-page, offline field guide. Each snapshot is a
complete source file: copy it into the project as directed, then inspect and
edit it. The screenshots are from the generated pages, not mockups. Commands
below use PowerShell from the repository root.

## Set up

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
to publish the generator. A distributed, framework-dependent build needs the
matching .NET runtime on the machine that runs it; it does not include that
runtime. See [distribution](../../docs/distribution.md). Publish and create
a clean project in a temporary directory:

```powershell
dotnet publish src\RDocs\RDocs.csproj --property:PublishProfile=FrameworkDependent --framework net10.0
$rdocs = (Resolve-Path src\RDocs\bin\Release\net10.0\publish\RDocs.dll).Path
$kit = (Resolve-Path src\RDocs\bin\Release\net10.0\publish\templates\HTMLKit).Path
$work = Join-Path $env:TEMP "rdocs-field-guide"
if (Test-Path $work) { throw "Choose a new, empty project path." }
New-Item -ItemType Directory -Path (Join-Path $work "templates") -Force | Out-Null
Copy-Item -Recurse $kit (Join-Path $work "templates\HTMLKit")
```

Use an empty `$work` directory; choose a different name if that directory
already contains a project. The following commands still run from the
repository root. Each `.rdoc` file includes
`templates/HTMLKit/starter.rdoc` relative to the copied source file, not to
the current directory. The starter loads the entire kit: do not include its
individual files again. The generated HTML contains its assets inline and can
be opened without a network connection.

## 1. Generate a minimal page

Copy [stage 1](stage-1.rdoc) into the project and generate it:

```powershell
Copy-Item examples\tutorial\stage-1.rdoc (Join-Path $work "index.rdoc")
dotnet $rdocs (Join-Path $work "index.rdoc")
```

Open `index.html` in `$work`. The [`page`](../../templates/HTMLKit/README.md#starter-bundle-and-page-shells)
preset uses `title`, `summary`, `heading`, and `text` to create a complete
document. It includes the inline [`styles`](../../templates/HTMLKit/README.md#starter-bundle-and-page-shells),
a [title block](../../templates/HTMLKit/README.md#title-block), and a
[section](../../templates/HTMLKit/README.md#section).

![The first field guide page, with its title and welcome section](screenshots/stage-1.png)

## 2. Compose a page

Replace the source with [stage 2](stage-2.rdoc), then regenerate:

```powershell
Copy-Item examples\tutorial\stage-2.rdoc (Join-Path $work "index.rdoc") -Force
dotnet $rdocs (Join-Path $work "index.rdoc")
```

Instead of `page`, paired [`page_start` and `page_end`](../../templates/HTMLKit/README.md#starter-bundle-and-page-shells)
enclose individually imported components. `page_start` imports `styles`.
The [title block](../../templates/HTMLKit/README.md#title-block) and
[section](../../templates/HTMLKit/README.md#section) reproduce the initial
content. A labeled [note](../../templates/HTMLKit/README.md#note) adds an
aside, and a [code block](../../templates/HTMLKit/README.md#code-block)
displays the sample command as escaped text. `WITH` selects values and `AS`
renames them for each component; the source shows the complete imports.

![The composed field guide with a note and sample command](screenshots/stage-2.png)

## 3. Add structured reference content

Copy [stage 3](stage-3.rdoc) and regenerate:

```powershell
Copy-Item examples\tutorial\stage-3.rdoc (Join-Path $work "index.rdoc") -Force
dotnet $rdocs (Join-Path $work "index.rdoc")
```

The labeled [navigation](../../templates/HTMLKit/README.md#navigation)
wraps a [link](../../templates/HTMLKit/README.md#link) to the references
section. The [list components](../../templates/HTMLKit/README.md#lists)
show individually imported items in unordered and ordered wrappers, an
`items`-driven unordered list, and a static five-point `rating_scale`. The
[table components](../../templates/HTMLKit/README.md#table) create a
captioned table with column headers, a row header, and a data cell. The
wrappers must be correctly nested, as in the source.

![The field guide with navigation, lists, and a status table](screenshots/stage-3.png)

## 4. Build a multi-page site

Copy [stage 4](stage-4.rdoc), the [inspection page](guide.rdoc), and the
[manifest](site.yaml); build both pages together:

```powershell
Copy-Item examples\tutorial\stage-4.rdoc (Join-Path $work "index.rdoc") -Force
Copy-Item examples\tutorial\guide.rdoc (Join-Path $work "guide.rdoc")
Copy-Item examples\tutorial\site.yaml (Join-Path $work "site.yaml")
dotnet $rdocs build (Join-Path $work "site.yaml")
```

Open `index.html`. The [hierarchical sidebar](../../templates/HTMLKit/README.md#collapsible-sidebar)
adds links to both pages and a disclosure for the procedure anchor; expand
Inspection and follow the link. Both pages define the same `pages` tree.
The [manifest](../../docs/format.md#build-manifests) resolves source and
output paths relative to itself; links resolve relative to the output HTML.
Both outputs are in the same directory here. Output directories must already
exist. Each source's includes still resolve relative to that source.

![The final home page with a sidebar linking to the inspection page](screenshots/stage-4.png)

The inspection page adds an [engineering procedure](../../templates/HTMLKit/README.md#engineering-procedure).
It displays one step at a time: an instruction, an acknowledgment, a
verified input, and a verified local UTF-8 file. Try **Next**, check the box,
then verify `READY`. For the last step, create a UTF-8 text file containing
`STATUS=READY` and select it. Verification uses the supplied JavaScript
regular expressions, requires JavaScript and Web Workers, and stays local to
the browser. It is not a safety check or proof of authenticity; use real
reviewed procedures for real equipment.

![The inspection page showing the first procedure step and sidebar](screenshots/guide.png)

The kit escapes interpolated values, but authored body markup and URLs are
trusted input. Use safe URLs and verify links after changing output locations.
See the [component reference](../../templates/HTMLKit/README.md#component-reference)
for all options and the [format reference](../../docs/format.md) for syntax.
