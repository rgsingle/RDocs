![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Quick Start

Install a stable .NET 10 SDK, then run this from Windows Command Prompt at the
repository root:

```console
scripts\build.bat
```

The self-contained executable is `build\RDocs.exe`; running it does not require
an installed .NET runtime. Building can overwrite files in `build`; see the
[build instructions](scripts/README.md) for details. Releases are manual.

For the examples below, add the full path of `build` to `PATH` and run commands
from the repository root.

Create `example.rdoc`:

```rdoc
title: "Project Notes"
---
# {{ title }}

Write your notes here.
```

Render it to a Markdown file:

```console
RDocs.exe render example.rdoc --output example.md
```

The resulting `example.md` contains:

```markdown
# Project Notes

Write your notes here.
```

To render the same input as HTML, use the built-in templates without specifying a template directory. The default page links to `style.css` and `rdocs.js`, which are created beside the output HTML unless they already exist:

```console
RDocs.exe render example.rdoc --output example.html
```

For customization, `--templates` accepts an existing template directory containing only the page, component, `style.css`, or `rdocs.js` files you want to override; missing files come from the embedded kit. See the [CLI guide](docs/cli.md#render) for errors and details.

The resulting `example.html`, opened in a browser:

![Generated HTML page showing the Project Notes heading and Write your notes here paragraph](assets/quick-start-html.png)

The CLI writes Markdown output as raw UTF-8 (without a byte-order mark). A single `render` does not overwrite an existing output; choose another path or remove the old output before rerunning. See the [complete example](docs/examples/quick-start.rdoc), including its companion files, for YAML imports, control flow, and `INCLUDE`. Run that example from the repository root with `RDocs.exe render docs\examples\quick-start.rdoc --output quick-start.md`.

The [mixed-output project configuration](docs/examples/project.yaml) combines Markdown, HTML, and copied assets in one build. It is intended for a fresh initialized project, not a direct build inside `docs`. From the repository root, choose a new `mixed-example` directory and run:

```console
RDocs.exe init mixed-example
copy /y docs\examples\site-content\*.rdoc mixed-example\content\
copy /y docs\examples\site-content\static\notice.txt mixed-example\assets\notice.txt
copy /y docs\examples\project.yaml mixed-example\project.yaml
RDocs.exe build mixed-example\project.yaml
```

`init` exports the canonical HTML components to `html-templates` and CSS and JavaScript to `assets`; the copy commands replace only the newly generated sample document/configuration and add the example content. No stylesheet or complete template kit is bundled with the examples. The project writes `index.md`, `index.html`, `about/index.html`, `assets/style.css`, `assets/rdocs.js`, and `assets/notice.txt` under `mixed-example/output/`. Its HTML pages link to the copied assets at the correct relative URL; see the [styling example](docs/examples/styling/README.md).

Create and build a runnable example project with editable templates:

```console
RDocs.exe init my-project
RDocs.exe build my-project\project.yaml
```

The target must be new or an existing empty directory. Edit `my-project\assets\style.css` to change the styling and `my-project\html-templates` to customize HTML components. The generated project copies `assets` to its output.

## Documentation

- [RDoc format](docs/rdoc-format.md), [YAML data](docs/yaml-data.md), and [template syntax](docs/markdown-template.md)
- [Core Markdown syntax](docs/markdown-syntax.md), [RDocs Markdown extensions](docs/markdown-extensions.md), and [HTML customization](docs/html-customization.md)
- [CLI guide](docs/cli.md), [project configuration](docs/project-configuration.md), and [live static-site development](docs/build-live.md)
- [Step-by-step tutorial](docs/tutorials/rdoc-to-html/README.md) and [styling example](docs/examples/styling/README.md)
- [Architecture](docs/architecture.md)

## Project Structure

```
assets: Project images
docs: Documentation and runnable examples
src/
  RDocs: Console CLI application
  RDocs.Core: Library containing document and HTML rendering
  RDocs.Dynamic: Library containing dynamic expression parser
  RDocs.Tests: MSTest unit test project
```

This checkout does not include a root `templates/` directory. The canonical HTML/CSS kit in `src/RDocs.Core/Rendering/HTML/Templates` is embedded in the library. Published applications do not include a separate template directory; use `init` to create a project with editable templates. Publishing to an existing directory does not remove templates left by earlier publishes, so use a clean destination. See the [CLI guide](docs/cli.md) for invocation forms, output behavior, diagnostics, and exit codes.