![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Quick Start

Install the .NET SDK version specified in `global.json`, then run this from
Windows Command Prompt at the repository root:

```console
scripts\build.bat
```

The self-contained executable is `build\RDocs.exe`; running it does not require
an installed .NET runtime. Building can overwrite files in `build`; see the
[build instructions](scripts/README.md) for details. Releases are manual.
To run `RDocs.exe` by name in other examples, add the folder to `PATH` for this
Command Prompt session:

```cmd
set "PATH=%CD%\build;%PATH%"
```

Run the following examples from the repository root.

Create `example.rdoc` in the repository root:

```rdoc
title: "Project Notes"
---
# {{ title }}

Write your notes here.
```

Render it to a Markdown file:

```console
build\RDocs.exe render example.rdoc --output example.md
```

The resulting `example.md` contains:

```markdown
# Project Notes

Write your notes here.
```

To render the same input as HTML, use the built-in templates without specifying a template directory. The default page includes the built-in stylesheet inline:

```console
build\RDocs.exe render example.rdoc --output example.html
```

For customization, `--templates` accepts an existing template directory containing only the page, component, or `style.css` files you want to override; missing files come from the embedded kit. See the [CLI guide](docs/cli.md#render) for errors and details.

The resulting `example.html`, opened in a browser:

![Generated HTML page showing the Project Notes heading and Write your notes here paragraph](assets/quick-start-html.png)

The CLI writes Markdown output as raw UTF-8 (without a byte-order mark). A single `render` does not overwrite an existing output; choose another path or remove the old output before rerunning. See the [complete example](docs/examples/quick-start.rdoc), including its companion files, for YAML imports, control flow, and `INCLUDE`. Run that example from the repository root with `build\RDocs.exe render docs\examples\quick-start.rdoc --output quick-start.md`. The checked-in [mixed-output project](docs/examples/project.yaml) combines Markdown, HTML, and copied assets in one build. From the repository root, run:

```console
build\RDocs.exe build docs\examples\project.yaml
```

The project writes `index.md`, `index.html`, `about/index.html`, and `assets/notice.txt` under `docs/examples/output/`. Its HTML pages include the stylesheet inline; see the [styling example](docs/examples/styling/README.md).

Create and build a runnable example project with editable templates:

```console
build\RDocs.exe init my-project
build\RDocs.exe build my-project\project.yaml
```

The target must be new or an existing empty directory. Edit `my-project\templates\style.css` to change the example's inline styling.

## Documentation

- [RDoc format](docs/rdoc-format.md), [YAML data](docs/yaml-data.md), and [template syntax](docs/markdown-template.md)
- [CLI guide](docs/cli.md) and [project configuration](docs/project-configuration.md)
- [Step-by-step tutorial](docs/tutorials/rdoc-to-html/README.md) and [styling example](docs/examples/styling/README.md)
- [Architecture and supported Markdown subset](docs/architecture.md)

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

This checkout does not include a root `templates/` directory. The canonical HTML/CSS kit in `src/RDocs.Core/Rendering/HTML/Templates` is embedded in the library, and application build and publish outputs also include it in a `templates/` folder for customization. See the [CLI guide](docs/cli.md) for invocation forms, output behavior, diagnostics, and exit codes.