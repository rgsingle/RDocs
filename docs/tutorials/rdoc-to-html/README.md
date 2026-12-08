# Tutorial: one RDoc, then a project, then HTML

Create one data-driven workshop document, render it to Markdown, put the same input into a project, and finally build both Markdown and HTML from that input. No CSS authoring, navigation, or custom HTML is needed.

These instructions use **Windows Command Prompt**. Run commands in the working directory stated for each step.

## Before you start: get the CLI and supplied templates

Choose **one** setup:

**From this repository:** install a stable .NET 10 SDK and build the application as described in the [quick start](../../../README.md#quick-start). The build places the executable at `build\RDocs.exe` at the repository root.

**From a built or published application:** locate its `RDocs.exe` executable.

The commands below assume the executable's directory is on your `PATH`. From the repository root, run `set "PATH=%CD%\build;%PATH%"` in Command Prompt for the current session, then use that same prompt for the tutorial. Alternatively, add the executable's directory using the Windows environment-variable settings and open a new Command Prompt, or replace `RDocs.exe` in each command with its full path in double quotes, such as `"C:\Tools\RDocs\RDocs.exe"`.

Both application build and publish outputs include a `templates` folder beside the executable; use it in step 4. Alternatively, use `src\RDocs.Core\Rendering\HTML\Templates` in the repository. In the same Command Prompt, set the following variable to the **actual full path** of your chosen folder, replacing the example path:

```console
set "RDOCS_TEMPLATES=C:\Tools\RDocs\templates"
```

Keep using this prompt so the variable is available in step 4. There is no root `templates` folder in the repository; do not copy templates from test fixtures. The tutorial does not bundle CSS or an HTML template kit.

Confirm the CLI is available:

```console
RDocs.exe --help
```

## 1. Create your RDoc file

Create a fresh, writable folder named `RDocsTutorial` so a previous run cannot conflict with the single-document output. Inside it, create empty `content` and `single` folders. In the Command Prompt where you set `PATH`, change to `RDocsTutorial` with `cd /d` and the folder's full path. If `RDocs.exe` is already on your system `PATH`, you can instead open the folder in File Explorer, enter `cmd` in its address bar, and press Enter.

**Working directory from now on: `RDocsTutorial`.** In your text editor, create `content\workshop.rdoc` and save this complete file as UTF-8:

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
RDocsTutorial\
  content\
    workshop.rdoc
  single\                 (empty)
```

## 2. Render that one document to Markdown

**Working directory: `RDocsTutorial`.**

```console
RDocs.exe render content\workshop.rdoc --output single\workshop.md
```

Open `single\workshop.md` in an editor. Expected file contents:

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
RDocsTutorial\
  content\
    workshop.rdoc
  single\
    workshop.md
```

**Rerunning:** `render` never overwrites an existing file. Choose another output filename, start a fresh tutorial folder, or manually remove only `single\workshop.md` before repeating the command. Do not remove it to continue to step 3: that step uses a different destination.

## 3. Wrap the same RDoc in a Markdown project

**Working directory: `RDocsTutorial`.** Create `project.yaml` next to `content` with this complete content:

```yaml
sourceDirectory: content
outputDirectory: output
documents:
  - input: workshop.rdoc
    output: workshop.md
```

You do not move or recreate the RDoc. The project declares what to read and where to write it. Build it:

```console
RDocs.exe build project.yaml
```

Build creates `output` when needed. Open `output\workshop.md` in an editor: it has exactly the same contents shown in step 2. Use your editor's comparison feature to compare the two files if desired.

![Project build Markdown source showing the same evaluated workshop document](screenshots/project-build-markdown.png)

*Step 3: actual `output\workshop.md` from `build`, shown as Markdown source in the viewer, not as an HTML page. It is identical to step 2's document; only the command and output location differ.*

```text
RDocsTutorial\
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

**Working directory: `RDocsTutorial`.** Copy the canonical HTML components and stylesheet from the folder selected during setup:

```console
mkdir html-templates assets
copy /y "%RDOCS_TEMPLATES%\*.html" html-templates\
copy /y "%RDOCS_TEMPLATES%\style.css" assets\style.css
```

These are local working copies, not bundled example files. There are no component subfolders. A complete HTML copy is optional: you can instead supply only the files you want to override. Replace `project.yaml` with this complete version:

```yaml
sourceDirectory: content
templateDirectory: html-templates
outputDirectory: output
documents:
  - input: workshop.rdoc
    output: workshop.md
  - input: workshop.rdoc
    output: workshop.html
assets:
  source: ../assets
  destination: assets
```

The second declaration uses the **same input**. Only its output extension changes. `.html` or `.HTML` selects Markdown-to-HTML rendering after RDoc evaluation; all other extensions receive the evaluated text unchanged. Renaming the output to `.txt`, for example, would still produce the Markdown text from step 2, not HTML.

`templateDirectory` selects a per-file override directory and is relative to the project file. This tutorial specifies it to use the local copy; if omitted, the embedded kit is used. The supplied directory must exist and be valid and accessible, even if it is empty. Without a document `template` setting, the HTML page shell defaults to `page.html`. To explicitly select it, you could add `template: page.html` to the HTML declaration only. Custom page selections must be single filenames ending in lowercase `.html`, not paths; a named page absent from both the directory and embedded kit fails.

Fragment templates have fixed names, such as `heading.html`, `paragraph.html`, `text.html`, `bold.html`, `unordered-list.html`, and `list-item.html` for this document. RDocs reads the selected page shell and required fragments at render time. Each supplied file wins independently; if absent, the matching embedded file is used. A needed unreadable override or malformed HTML template fails instead of falling back; unused templates are not prevalidated. The default shell links to `{{assetBasePath}}style.css`; the asset declaration copies the sibling `assets` folder to `output/assets`. The root page links to `assets/style.css`, and a nested output would automatically link to `../assets/style.css`. Keep the copied files intact to reproduce this walkthrough.

Build again:

```console
RDocs.exe build project.yaml
```

Inspect `output\workshop.md` and `output\workshop.html` in an editor. Expected: `workshop.md` is replaced with the same Markdown and `workshop.html` is created. The HTML has `<!DOCTYPE html>`, `<title>Workshop plan</title>`, and evaluated headings, paragraphs, bold text, and a list. Open the `.html` file itself in your browser, not the `.rdoc` or Markdown file.

![Generated HTML page with Workshop plan heading, bold six participants, three sessions, eighteen total places, and a bulleted checklist](screenshots/project-build-html.png)

*Step 4: `output\workshop.html` opened in a browser, styled by the copied `assets/style.css`.*

Final folder structure, including every supplied canonical template:

```text
RDocsTutorial\
  project.yaml
  content\
    workshop.rdoc
  assets\
    style.css
  single\
    workshop.md
  output\
    workshop.md
    workshop.html
    assets\
      style.css
  html-templates\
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

The companion [RDoc](content/workshop.rdoc), [Markdown project](project-markdown.yaml), and [mixed-output project](project.yaml) match this walkthrough. They contain no stylesheet or copied template kit. The mixed configuration expects `html-templates` and `assets` in the project you create, not in this checkout's tutorial directory.

**Working directory: repository root.** For a quicker CLI-from-scratch version, choose a new `tutorial-example` directory or an existing empty one. `init` exports the canonical HTML/CSS kit; the copy commands add the workshop input and its configurations:

```console
RDocs.exe init tutorial-example
copy /y docs\tutorials\rdoc-to-html\content\workshop.rdoc tutorial-example\content\workshop.rdoc
copy /y docs\tutorials\rdoc-to-html\project-markdown.yaml tutorial-example\project-markdown.yaml
copy /y docs\tutorials\rdoc-to-html\project.yaml tutorial-example\project.yaml
RDocs.exe build tutorial-example\project-markdown.yaml
RDocs.exe build tutorial-example\project.yaml
```

These commands replace the freshly generated sample configuration and write `workshop.md` and `workshop.html` under `tutorial-example\output`. Open `tutorial-example\output\workshop.html` in a browser to view it. Repeat just the two build commands to rebuild; `init` rejects a nonempty directory. The standalone `render` example is step 2, using its separate `single` output folder.

Both Markdown images display generated source in a minimal viewer; the HTML image captures the generated file directly.

For more options, see the [CLI guide](../../cli.md), [project configuration](../../project-configuration.md), and [RDoc format](../../rdoc-format.md).
