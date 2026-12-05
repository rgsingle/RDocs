![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Quick Start

Create `example.rdoc`:

```RDoc
title: "Project Notes"
---
# {{ title }}

Write your notes here.
```

Render it to a Markdown file:

```console
RDocs.exe render example.rdoc --output example.md
```

The CLI writes Markdown output as raw UTF-8 (without a byte-order mark). For
HTML output, it parses the rendered Markdown and uses the HTML templates. See
the [complete example](docs/examples/quick-start.rdoc), including its companion
files, for YAML imports, control flow, and `INCLUDE`. Run that example from the
repository root with `RDocs.exe render docs/examples/quick-start.rdoc --output quick-start.md`.
The checked-in [mixed-output project](docs/examples/project.yaml) combines
Markdown, HTML, and copied assets in one build. From the repository root, run:

```powershell
Copy-Item src\RDocs.Core\Rendering\HTML\Templates\rdocs.css docs\examples\site-content\static\rdocs.css
dotnet run --project src\RDocs -- build docs\examples\project.yaml
```

The copy stages the canonical template stylesheet for the example. The project
writes to `docs/examples/output/`. See the [CLI guide](docs/cli.md)
and [project configuration guide](docs/project-configuration.md) for output
selection, project paths, overwrite behavior, and safety limitations.

## Project Structure

For a step-by-step walkthrough with real output screenshots, follow
[one RDoc, then a project, then HTML](docs/tutorials/rdoc-to-html/README.md).

```
assets: Project images
docs: Documentation and runnable examples
src/
  RDocs: Console CLI application
  RDocs.Core: Library containing document and HTML rendering
  RDocs.Dynamic: Library containing dynamic expression parser
  RDocs.Tests: MSTest unit test project
```

This checkout does not include a root `templates/` directory. The application
build includes the example HTML templates from
`src/RDocs.Core/Rendering/HTML/Templates` in its output `templates/` folder;
see the [CLI guide](docs/cli.md) for invocation forms,
output behavior, diagnostics, and exit codes.