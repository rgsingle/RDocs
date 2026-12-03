![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Overview

A simple `.rdoc` file such as:

```RDoc
exe: "RDocs.exe"
args:
- "example.rdoc"
- "out.md"
---
# Command-Line

{{ exe }} {% FOREACH arg IN args %}{{arg}} {% ENDFOR %}
```

Can be generated with:

```console
RDocs.exe example.rdoc out.md
```

The CLI requires one input `.rdoc` path and one output path. Successful rendering atomically replaces an existing output file. Output uses UTF-8 without a BOM and preserves the generated line breaks exactly. Exit code `0` indicates success, `1` indicates a document/template/rendering failure, and `2` indicates invalid command-line usage.

Diagnostics use the original source path followed by one-based line and column values. Underlying expression, import, and rendering exceptions are retained as causes where available.

## Project Structure

```
docs: Documentation for the project, including provided templates
src/
  RDocs: Console CLI application
  RDocs.Core: Library containing template parser
  RDocs.Dynamic: Library containing dynamic expression parser
  RDocs.Tests: MSTest unit test project
templates: Provided templates for generating a standalone HTML site
```

##