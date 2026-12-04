![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Overview

A simple `.rdoc` file such as:

```RDoc
exe: "RDocs.exe"
args:
- "render"
- "example.rdoc"
- "out.md"
---
# Command-Line

{{ exe }} {% FOREACH arg IN args %}{{arg}} {% ENDFOR %}
```

Renders to the following output:

```console
RDocs.exe render example.rdoc out.md
```

See the [CLI guide](docs/cli.md) for commands, options, diagnostics, and exit codes.

## Project Structure

```
docs: Documentation for the project, including provided templates
src/
  RDocs: Console CLI application
  RDocs.Core: Library containing flat template parsing
  RDocs.Dynamic: Library containing dynamic expression parser
  RDocs.Tests: MSTest unit test project
templates: Provided templates for generating a standalone HTML site
```

The parser produces a flat, linked template section list. The library renderer supports expressions, conditionals, loops, and INCLUDE statements; the CLI render command loads an `.rdoc` file and writes the rendered output without overwriting an existing destination.