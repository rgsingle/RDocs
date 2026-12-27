![RDocs banner: Simple source. Structured documents.](docs/src/assets/images/banner.png)

# RDocs

RDocs is a simple documentation generator. It combines YAML and Markdown with a built-in template system, and can render the generated Markdown documentation to static HTML sites. 

## Quick Start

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

The resulting `example.html`, opened in a browser:

![Generated HTML page showing the Project Notes heading and Write your notes here paragraph](docs/src/assets/images/quick-start-html.png)

The `init` and `build` subcommands initialize a project directory and render files defined in a project manifest for ease of use on large projects. `init` also exports the built-in HTML components and CSS and JavaScript assets to the project directory for customization.

```console
RDocs.exe init my-project
RDocs.exe build my-project\project.yaml
```

## Build/Test

Install a stable .NET 10 SDK, then run this from Windows Command Prompt at the repository root:

```console
scripts\build.bat
```

## Documentation

The current release documentation can be found [here](https://rgsingle.github.io/RDocs/).

RDocs documentation is generated from an RDoc project. From the repository root, run:

```console
build\RDocs.exe build docs\src\project.yaml
```

Then, navigate to [docs\output\index.html](docs\output\index.html) to read the rendered documentation.

## Project Structure

```
build: Compiled executable for the RDocs CLI
docs: 
├─ src: RDocs project to build documentation
└─ output: Rendered RDocs documentation
scripts: Batch scripts for the project
src
├─ RDocs: Console CLI application
├─ RDocs.Core: Library containing document and HTML rendering
│  └─ Rendering\HTML\Templates: Built-in HTML, CSS, and JavaScript assets
├─ RDocs.Dynamic: Library containing dynamic expression parser
└─ RDocs.Tests: MSTest unit test project
```

## To-Do List:
- Add `--clean` option to remove stale outputs before building (implemented as `--clean` flag)
- Remove sourceDirectory/outputDirectory from project file configuration
- Allow markdown input -> html render for individual and project files, and INCLUDE directives
- Consider swapping INCLUDE and IMPORT - or finding new names that are less ambiguous
- Make `inputs` of data-driven procedure nullable so it's not required for steps
- Dark mode :)
- Add 'copy' function to generated HTML code block
