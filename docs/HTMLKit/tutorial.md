# Build a site with HTMLKit

This walkthrough creates a two-page, offline field guide. Each `stage-N.rdoc`
is a complete source file you can copy and run. The screenshots are of pages
generated from these sources. Commands below use PowerShell from the
repository root.

## Set up a project

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
to publish the generator. A framework-dependent build requires the matching
.NET runtime on the machine that runs it. See
[distribution](../distribution.md).

Publish RDocs and copy the kit into a new project directory:

```powershell
dotnet publish src\RDocs\RDocs.csproj --property:PublishProfile=FrameworkDependent --framework net10.0
$rdocs = (Resolve-Path src\RDocs\bin\Release\net10.0\publish\RDocs.dll).Path
$kit = (Resolve-Path src\RDocs\bin\Release\net10.0\publish\templates\HTMLKit).Path
$work = Join-Path (Get-Location) "field-guide-project"
if (Test-Path $work) { throw "Choose a new, empty project path." }
New-Item -ItemType Directory -Path (Join-Path $work "templates") -Force | Out-Null
Copy-Item -Recurse $kit (Join-Path $work "templates\HTMLKit")
```

The checked-in examples use `../../templates/HTMLKit/...` because their actual
location is `docs/HTMLKit`. Once copied beside a project's
`templates/HTMLKit` folder, they must instead use `templates/HTMLKit/...`.
Copying and rewriting the sources as a single explicit step:

```powershell
foreach ($name in @("stage-1.rdoc", "stage-2.rdoc", "stage-3.rdoc", "stage-4.rdoc", "guide.rdoc")) {
  $path = Join-Path $work $name
  $source = [IO.File]::ReadAllText((Join-Path "docs\HTMLKit" $name))
  $source = $source.Replace("../../templates/HTMLKit/", "templates/HTMLKit/")
  [IO.File]::WriteAllText($path, $source, [Text.UTF8Encoding]::new($false))
}
Copy-Item docs\HTMLKit\site.yaml (Join-Path $work "site.yaml")
```

The replacement updates the starter include in every page and the explicit
optional `procedure.rdoc` include in `guide.rdoc`. Includes resolve relative to
each `.rdoc` file, not to the current directory. The generated HTML is
self-contained and can be opened offline.

## 1. Start with one composable page

Generate [stage 1](stage-1.rdoc):

```powershell
dotnet $rdocs (Join-Path $work "stage-1.rdoc")
```

The page uses `page_start`, `title_block`, `section`, and `page_end`. The
starter bundle provides the inline styles and all core components; there is no
special one-page `page` component.

![First field guide page](stage-1.png)

## 2. Add a note and code block

The next version adds a labeled [note](README.md#core-templates) and an escaped
code block:

```powershell
dotnet $rdocs (Join-Path $work "stage-2.rdoc")
```

Every component gets one import, with `WITH` selecting the header values and
`AS` renaming them when needed.

![Field guide with a note and code block](stage-2.png)

## 3. Use data-driven lists, navigation, and tables

Stage 3 uses a single `navigation` import, one complete import per list, and a
single `table` import:

```powershell
dotnet $rdocs (Join-Path $work "stage-3.rdoc")
```

List items, navigation links, table columns, and table rows are sequences in
the header. Each table row contains a row-header value and a `cells` sequence
whose length is one fewer than `columns`. See the [component reference](README.md#lists-navigation-and-tables)
for the exact schemas and limitations.

![Field guide with navigation, lists, and a data-driven table](stage-3.png)

## 4. Build a multi-page site

The final home page and the inspection guide share a hierarchical sidebar.
`site.yaml` maps `stage-4.rdoc` to `index.html` and `guide.rdoc` to
`guide.html`. Build both pages from the copied project:

```powershell
dotnet $rdocs build (Join-Path $work "site.yaml")
```

Open `index.html` in `$work`. The sidebar links to both pages and expands
subpage groups with keyboard-operable native disclosure controls. Links are
relative to the generated HTML output, and both outputs share the same
directory in this manifest. The layout uses CSS `:has()` and requires a
supporting browser.

![Final field guide home page with hierarchical sidebar](stage-4.png)

![Field guide at a narrow viewport with the sidebar collapsed](stage-4-mobile.png)

The inspection page demonstrates the optional interactive procedure. It is
explicitly included in `guide.rdoc`, because `starter.rdoc` no longer includes
it. Try **Next**, check the acknowledgment, then verify `READY`. For the last
step, create a UTF-8 text file containing `STATUS=READY` and select it.
Verification requires JavaScript and Web Workers, stays local to the browser,
and does not prove safety or authenticity.

![Inspection guide with the optional procedure and sidebar](guide.png)

HTML interpolation is escaped, but literal body markup and URLs are trusted
input. Use safe URLs and verify links after changing output locations. See the
[HTMLKit reference](README.md) for all components and the
[format reference](../format.md) for syntax.
