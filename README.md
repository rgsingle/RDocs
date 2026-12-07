![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Quick Start

Install the .NET 10 SDK, then open PowerShell at the repository root and build the application:

```console
dotnet build src\RDocs
```

Create `example.rdoc` in the repository root:

```rdoc
title: "Project Notes"
---
# {{ title }}

Write your notes here.
```

Render it to a Markdown file:

```console
dotnet run --project src\RDocs -- render example.rdoc --output example.md
```

The resulting `example.md` contains:

```markdown
# Project Notes

Write your notes here.
```

To render the same input as HTML, supply the HTML template directory and place the supplied stylesheet beside the output. The check below avoids replacing an existing `rdocs.css`:

```powershell
if (Test-Path rdocs.css) { throw "rdocs.css already exists; inspect it before proceeding" }
dotnet run --project src\RDocs -- render example.rdoc --output example.html --templates src\RDocs.Core\Rendering\HTML\Templates
if ($LASTEXITCODE -ne 0) { throw "HTML render failed" }
Copy-Item src\RDocs.Core\Rendering\HTML\Templates\rdocs.css rdocs.css
Start-Process example.html
```

The resulting `example.html`, opened in a browser with the supplied stylesheet:

![Generated HTML page showing the Project Notes heading and Write your notes here paragraph](assets/quick-start-html.png)

The CLI writes Markdown output as raw UTF-8 (without a byte-order mark). A single `render` does not overwrite an existing output; choose another path or remove the old output before rerunning. For HTML output, it parses the rendered Markdown and uses the HTML templates. See the [complete example](docs/examples/quick-start.rdoc), including its companion files, for YAML imports, control flow, and `INCLUDE`. Run that example from the repository root with `dotnet run --project src\RDocs -- render docs\examples\quick-start.rdoc --output quick-start.md`. The checked-in [mixed-output project](docs/examples/project.yaml) combines Markdown, HTML, and copied assets in one build. From the repository root, run:

```console
dotnet run --project src\RDocs -- build docs\examples\project.yaml
```

The project writes `index.md`, `index.html`, `about/index.html`, and `assets/notice.txt` under `docs/examples/output/`. The default HTML shell links `rdocs.css`, but this example does not copy it; see the [styling example](docs/examples/styling/README.md) to add the stylesheet.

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

This checkout does not include a root `templates/` directory. The application build includes the example HTML templates from `src/RDocs.Core/Rendering/HTML/Templates` in its output `templates/` folder; see the [CLI guide](docs/cli.md) for invocation forms, output behavior, diagnostics, and exit codes.