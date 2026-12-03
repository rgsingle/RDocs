![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

RDocs is a standalone .NET command-line documentation generator. It combines
a YAML-style header and raw text with referenced HTML templates. The header
includes a reserved `%INCLUDE:` extension.

## Status

RDocs parses documents and named template definitions, renders imports,
conditionals, loops over scalar or nested-object sequences, and HTML-escaped
scalar values, and writes the result as
UTF-8 without a BOM. See the [control-flow syntax](docs/format.md#conditional-and-loop-statements).
It implements a limited YAML subset, not full YAML.
Treat source documents and included templates as trusted input: body markup
is preserved, and relative includes are not confined to a project directory.

The CLI accepts `rdocs <input.rdoc> [-o|--output <path>] [--help]`. It returns
0 for success or help, 2 for invalid usage, and 1 for processing errors. The
default output is a sibling `.html` file; an explicit relative output path is
relative to the working directory. Existing output is replaced only after
rendering succeeds; the input and included templates cannot be used as output
paths.
Output directories must already exist and be writable. Include read errors
identify the referring document and include line; output errors identify the
destination and directory. Run `rdocs --help` for path rules and examples.

For multiple pages, `rdocs build <manifest.yaml>` reads an explicit list of
source/output pairs. Both paths are relative to the manifest; includes remain
relative to each source document. The build protects the manifest, all listed
sources and all included templates, and rejects duplicate sources and outputs.
See [manifest format and failure behavior](docs/format.md#build-manifests).

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or a compatible newer SDK, then run:

```shell
dotnet build RDocs.sln
```

The application targets `net6.0`, `net8.0`, and `net10.0` and has no NuGet package dependencies.
The MSTest project has test-only NuGet dependencies.
RDocs is distributed as a portable framework-dependent application and requires
the corresponding .NET runtime on the user's machine. .NET 6 is out of support
and no longer receives security updates; use a supported runtime when possible. See
[distribution](docs/distribution.md) for the distribution layout and run examples.

## First document

Obtain the published files described in [distribution](docs/distribution.md)
and place them in `rdocs/`. Place the included `templates/HTMLKit` folder in a
separate project folder; the kit is optional and can be replaced by your own
templates. For example, arrange the folders like this:

```text
rdocs/
  RDocs.dll
  ... other published files
  templates/HTMLKit/
my-docs/
  index.rdoc
  templates/HTMLKit/
```

Save this UTF-8 text as `my-docs/index.rdoc`:

```text
%INCLUDE:
  - templates/HTMLKit/starter.rdoc
title: Getting started
summary: A short introduction.
heading: Overview
text: My first RDocs page.
---
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT section WITH heading, text %}
{% IMPORT page_end %}
```

From the folder containing `rdocs` and `my-docs`, run:

```shell
dotnet rdocs/RDocs.dll my-docs/index.rdoc
```

Open `my-docs/index.html` in a browser. Includes resolve relative to the
document, and the default output is written beside it. The generated page
does not need RDocs, HTMLKit, or a network connection to be viewed.
See [HTMLKit](docs/HTMLKit/README.md) for additional components.
The [HTMLKit tutorial](docs/HTMLKit/tutorial.md) walks through a complete
multi-page site. If generation fails, see [troubleshooting](docs/troubleshooting.md).

## Repository example

Generate the complete standalone example page from the repository root with:

```shell
dotnet run --project src/RDocs --framework net10.0 -- examples/example.rdoc -o example.html
```

For a two-page build, run `dotnet run --project src/RDocs --framework net10.0 -- build examples/site.yaml`.
It writes `examples/index.html` and `examples/authoring.html`.
The [sidebar example](examples/sidebar/site.yaml) demonstrates a separate
two-page site with nested navigation.

Run functional unit tests with `dotnet test RDocs.sln`.

## Repository layout

- `src/RDocs/` — parser, renderer, include resolver, and CLI.
- `templates/HTMLKit/` — HTML site template library; other
  template types belong in separate sibling kit folders.
- `examples/` — sample RDocs input and its generated HTML snapshot.
- `docs/` — format and architecture notes plus the HTMLKit reference and tutorial.
- `tests/` — MSTest project for behavioral tests.

See [the format notes](docs/format.md) for the supported YAML subset and
[architecture notes](docs/architecture.md) for the implementation overview.
