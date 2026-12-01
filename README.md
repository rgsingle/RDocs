![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

RDocs is planned as a standalone .NET 10 command-line documentation generator.
It will combine a limited YAML header and raw text with referenced HTML
templates.

## Status

This repository is a **structure-only scaffold**. The executable currently does
nothing: command-line handling, document parsing, template rendering, and
output generation are not implemented. The examples and templates illustrate
the intended direction; they cannot yet be processed by RDocs.

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or a compatible newer SDK, then run:

```shell
dotnet build RDocs.sln
```

The application targets `net10.0` and has no NuGet package dependencies.
The MSTest project has test-only NuGet dependencies. Running the executable is
not yet a documentation-generation workflow.

Run tests with `dotnet test RDocs.sln`. There are no behavioral tests yet:
the only application class is an empty entry point.

## Repository layout

- `src/RDocs/` — console application skeleton.
- `templates/HTMLKit/` — illustrative HTML site template library; other
  template types belong in separate sibling kit folders.
- `examples/` — sample RDocs input and a static output illustration.
- `docs/` — format and architecture notes.
- `tests/` — MSTest project for behavioral tests.

See [the format notes](docs/format.md) for the proposed YAML subset and
[architecture notes](docs/architecture.md) for the planned components.
