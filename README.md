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

The CLI writes the template result as raw UTF-8 (without a byte-order mark); it
does not convert Markdown to HTML or escape generated Markdown/HTML. See the
[complete example](docs/examples/quick-start.rdoc), including its companion
files, for YAML imports, control flow, and `INCLUDE`. Run that example from the
repository root with `RDocs.exe render docs/examples/quick-start.rdoc --output quick-start.md`.
To render the same example as a batch build, run
`RDocs.exe build docs/examples/build-project.yaml`; outputs go to
`docs/examples/output/`.

## Project Structure

```
assets: Project images
docs: Documentation and runnable examples
src/
  RDocs: Console CLI application
  RDocs.Core: Library containing flat template parsing
  RDocs.Dynamic: Library containing dynamic expression parser
  RDocs.Tests: MSTest unit test project
```

This checkout does not include a `templates/` directory or a standalone HTML
site generator. The application build includes the example HTML templates from
`src/RDocs.Core/Rendering/HTML/Templates` in its output `templates/` folder;
see the [site configuration guide](docs/site-configuration.md) for the library
API. See the [CLI guide](docs/cli.md) for invocation forms,
output behavior, diagnostics, and exit codes.