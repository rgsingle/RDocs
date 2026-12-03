![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

## Overview

A simple `.rdoc` file such as:

```RDoc
exe: "RDoc.exe"
args:
- "example.rdoc"
- "-o out.md"
---
# Command-Line

{{ exe }} {% FOREACH arg IN args %}{{arg}} {% ENDFOR %}
```

Can generate: 

```
RDoc.exe example.rdoc -o out.md
```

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