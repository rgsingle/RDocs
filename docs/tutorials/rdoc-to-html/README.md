# Tutorial: one RDoc, then a project, then HTML

Create one data-driven workshop document, render it to Markdown, put the same input into a project, and finally build both Markdown and HTML from that input. No CSS, navigation, or custom HTML is needed.

These instructions use **Windows PowerShell**. Run commands in the working directory stated for each step. Paths containing spaces are supported.

## Before you start: get the CLI and supplied templates

Choose **one** setup:

**From this repository:** install the .NET 10 SDK (or a compatible newer SDK) and start PowerShell at the repository root, the folder containing `README.md` and `src`. Build the real application and remember its absolute location:

```powershell
dotnet build src\RDocs --configuration Release
if ($LASTEXITCODE -ne 0) { throw "RDocs build failed" }
$RDocs = (Resolve-Path src\RDocs\bin\Release\net10.0\RDocs.exe).Path
$TemplateSource = Join-Path (Split-Path $RDocs) "templates"
```

**From a built or published application:** use its absolute executable path instead (replace the example location with yours):

```powershell
$RDocs = "C:\Tools\RDocs\RDocs.exe"
$TemplateSource = Join-Path (Split-Path $RDocs) "templates"
```

Both application build and publish outputs include a `templates` folder beside the executable. Copy from that folder in step 4. Alternatively, when starting at the repository root, select the canonical source folder before changing directory:

```powershell
$TemplateSource = (Resolve-Path src\RDocs.Core\Rendering\HTML\Templates).Path
```

There is no root `templates` folder in the repository. Do not copy templates from test fixtures. `$RDocs` and `$TemplateSource` must remain absolute paths because the next step changes working directory. Confirm the setup:

```powershell
& $RDocs --help
Get-ChildItem $TemplateSource -Filter *.html
```

## 1. Create your RDoc file

**Working directory: any folder.** Create a fresh tutorial folder so a previous run cannot conflict with the single-document output:

```powershell
$TutorialRoot = Join-Path $env:TEMP ("rdocs-tutorial-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $TutorialRoot | Out-Null
Set-Location $TutorialRoot
New-Item -ItemType Directory -Path content, single | Out-Null
```

**Working directory from now on: `$TutorialRoot`.** In your text editor, create `content\workshop.rdoc` and save this complete file as UTF-8:

```rdoc
title: "Workshop plan"
participants: 6
sessions: 3
---
# {{ title }}

We have **{{ participants }} participants** attending {{ sessions }} sessions.

Total participant places: {{ participants * sessions }}.

## Checklist

- Bring a notebook.
- Arrive ten minutes early.
```

The lines above `---` are YAML data. The separator must be on its own line. Below it is the Markdown template: `#` creates a heading, `**...**` marks bold text, and `-` starts a list item. Expressions inside `{{ ... }}` insert values; `participants * sessions` calculates `18`. Variable names are case-sensitive. The `.rdoc` file itself is your document template; the HTML templates used later are a separate rendering layer.

Your folder now contains:

```text
rdocs-tutorial-<unique-id>\
  content\
    workshop.rdoc
  single\                 (empty)
```

## 2. Render that one document to Markdown

**Working directory: `$TutorialRoot`.**

```powershell
& $RDocs render content\workshop.rdoc --output single\workshop.md
if ($LASTEXITCODE -ne 0) { throw "Single render failed" }
Get-Content single\workshop.md
```

Expected file contents:

```markdown
# Workshop plan

We have **6 participants** attending 3 sessions.

Total participant places: 18.

## Checklist

- Bring a notebook.
- Arrive ten minutes early.
```

The CLI wrote a **Markdown file**, UTF-8 without a byte-order mark. It did not produce an HTML page or open a preview. Open it in an editor to see the source or choose your editor's Markdown preview to see formatted Markdown.

![Single render Markdown source with evaluated heading, six participants, three sessions, total eighteen, and checklist](screenshots/single-render-markdown.png)

*Step 2: actual `single\workshop.md` from `render`, shown in a readable source viewer. The caption and monospace display belong to the viewer, not to the generated file; this is not CLI-generated HTML.*

```text
rdocs-tutorial-<unique-id>\
  content\
    workshop.rdoc
  single\
    workshop.md
```

**Rerunning:** `render` never overwrites an existing file. Choose another output filename, start a fresh tutorial folder, or deliberately remove just this output before repeating the command:

```powershell
Remove-Item single\workshop.md
```

Do not remove it to continue to step 3: that step uses a different destination.

## 3. Wrap the same RDoc in a Markdown project

**Working directory: `$TutorialRoot`.** Create `project.yaml` next to `content` with this complete content:

```yaml
sourceDirectory: content
outputDirectory: output
documents:
  - input: workshop.rdoc
    output: workshop.md
```

You do not move or recreate the RDoc. The project declares what to read and where to write it. Build it:

```powershell
& $RDocs build project.yaml
if ($LASTEXITCODE -ne 0) { throw "Markdown project build failed" }
Get-Content output\workshop.md
```

Build creates `output` when needed. `output\workshop.md` has exactly the same contents shown in step 2. Compare them if you like:

```powershell
(Get-FileHash single\workshop.md).Hash -eq (Get-FileHash output\workshop.md).Hash
```

Expected result: `True`.

![Project build Markdown source showing the same evaluated workshop document](screenshots/project-build-markdown.png)

*Step 3: actual `output\workshop.md` from `build`, shown as Markdown source in the viewer, not as an HTML page. It is identical to step 2's document; only the command and output location differ.*

```text
rdocs-tutorial-<unique-id>\
  project.yaml
  content\
    workshop.rdoc
  single\
    workshop.md
  output\
    workshop.md
```

Project roots are resolved **relative to the project file**, not the shell's working directory: `content` and `output` are beside `project.yaml`. Each document's `input` is relative to `sourceDirectory`; its `output` is relative to `outputDirectory`. Thus `input: workshop.rdoc`, not `input: content/workshop.rdoc`. An absolute project filename works even if you invoke `build` from another folder.

Unlike `render`, `build` **replaces declared outputs**. It keeps unrelated output files. A failed build can leave earlier successful outputs in place; it is not an all-or-nothing transaction. Check the exit code and fix the reported error before trusting the whole output folder.

## 4. Add HTML rendering to the project

**Working directory: `$TutorialRoot`.** Get the provided HTML templates using the absolute `$TemplateSource` selected during setup:

```powershell
New-Item -ItemType Directory -Path templates | Out-Null
Copy-Item (Join-Path $TemplateSource "*.html") -Destination templates
```

Copy the **whole flat folder's HTML files**, not just `page.html`. There are no component subfolders. Replace `project.yaml` with this complete version:

```yaml
sourceDirectory: content
templateDirectory: templates
outputDirectory: output
documents:
  - input: workshop.rdoc
    output: workshop.md
  - input: workshop.rdoc
    output: workshop.html
```

The second declaration uses the **same input**. Only its output extension changes. `.html` or `.HTML` selects Markdown-to-HTML rendering after RDoc evaluation; all other extensions receive the evaluated text unchanged. Renaming the output to `.txt`, for example, would still produce the Markdown text from step 2, not HTML.

`templateDirectory` selects custom templates and is relative to the project file. This tutorial specifies it to use the local copy; if omitted, the embedded kit is used. Without a document `template` setting, the HTML page shell defaults to `page.html`. To explicitly select it, you could add `template: page.html` to the HTML declaration only. Custom page selections must be single filenames ending in lowercase `.html`, not paths.

Fragment templates have fixed names, such as `heading.html`, `paragraph.html`, `text.html`, `bold.html`, `unordered-list.html`, and `list-item.html` for this document. RDocs reads the selected page shell and required fragments at render time. Missing or invalid required templates fail then; unused templates are not prevalidated and a supplied custom directory never falls back to embedded files. Keep the provided files intact.

Build again and inspect the outputs:

```powershell
& $RDocs build project.yaml
if ($LASTEXITCODE -ne 0) { throw "Markdown and HTML build failed" }
Get-ChildItem output
Get-Content output\workshop.md
Get-Content output\workshop.html
Start-Process (Join-Path $TutorialRoot "output\workshop.html")
```

Expected: `workshop.md` is replaced with the same Markdown and `workshop.html` is created. The HTML has `<!DOCTYPE html>`, `<title>Workshop plan</title>`, and evaluated headings, paragraphs, bold text, and a list. Open the `.html` file itself in your browser, not the `.rdoc` or Markdown file.

![Generated HTML page with Workshop plan heading, bold six participants, three sessions, eighteen total places, and a bulleted checklist](screenshots/project-build-html.png)

*Step 4: the actual generated `output\workshop.html` opened in a browser. The page was captured before the default shell gained its `rdocs.css` link. This tutorial does not copy the stylesheet, so the browser still supplies default fonts, margins, and list styling. To enable the current styling, copy `rdocs.css` from the supplied template folder beside `workshop.html`. No navigation or preview reconstruction was added.*

Final folder structure, including every supplied canonical template:

```text
rdocs-tutorial-<unique-id>\
  project.yaml
  content\
    workshop.rdoc
  single\
    workshop.md
  output\
    workshop.md
    workshop.html
  templates\
    blockquote.html
    bold.html
    definition-description.html
    definition-list.html
    definition-term.html
    emoji.html
    fenced-code.html
    footnote-definition.html
    footnote-reference.html
    heading.html
    highlight.html
    image.html
    inline-code.html
    italic.html
    link.html
    list-item.html
    ordered-list.html
    page.html
    paragraph.html
    strikethrough.html
    subscript.html
    superscript.html
    table-cell.html
    table-header-cell.html
    table-row.html
    table.html
    task-item.html
    text.html
    thematic-break.html
    unordered-list.html
```

Keep source, output, and template roots separate; they must not overlap. Document paths must stay inside their roots and cannot contain `..`. Root paths such as `templateDirectory` may reference another folder. Build rejects symbolic links and junctions in configured paths; use ordinary directories in a trusted working folder.

## Run the checked-in examples

The companion [RDoc](content/workshop.rdoc), [Markdown project](project-markdown.yaml), and [mixed-output project](project.yaml) match this walkthrough. The checked-in mixed project uses `templateDirectory: ../../../src/RDocs.Core/Rendering/HTML/Templates` instead of a local copy, so the repository does **not** duplicate the template kit. That root path is relative to `docs/tutorials/rdoc-to-html/project.yaml`. When moving the example outside the checkout, use step 4's `templates` copy and its complete project file instead.

**Working directory: repository root.** Build both example stages:

```powershell
dotnet run --project src\RDocs -- build docs\tutorials\rdoc-to-html\project-markdown.yaml
if ($LASTEXITCODE -ne 0) { throw "Markdown example failed" }
dotnet run --project src\RDocs -- build docs\tutorials\rdoc-to-html\project.yaml
if ($LASTEXITCODE -ne 0) { throw "Mixed-output example failed" }
Start-Process (Join-Path (Get-Location).Path "docs\tutorials\rdoc-to-html\output\workshop.html")
```

These commands write `workshop.md` and `workshop.html` under this tutorial's ignored `output` folder. They can be repeated because `build` replaces its declared outputs. The standalone `render` example is step 2, using its separate `single` output folder.

The screenshots were captured from outputs of the real CLI built from the repository after PR #44. Both Markdown images display generated source in a minimal viewer; the HTML image captures the generated file directly. The arithmetic result, file contents, identical Markdown outputs, repeat build, and single-render no-overwrite behavior were checked.

For more options, see the [CLI guide](../../cli.md), [project configuration](../../project-configuration.md), and [RDoc format](../../rdoc-format.md).
