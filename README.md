![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

RDocs is planned as a standalone .NET 10 command-line documentation generator.
It will combine a YAML-style header and raw text with referenced HTML
templates. The proposed header includes a reserved `%INCLUDE:` extension.

## Status

Phase 1 reads documents, parses headers, and resolves included templates. The
CLI validates these inputs but reports a processing error without writing
output because rendering and HTML generation are not implemented. Examples
and templates illustrate the intended direction, not generated output.

The CLI accepts `rdocs <input.rdoc> [-o|--output <path>] [--help]`. It returns
0 for help, 2 for invalid usage, and 1 for processing errors or the currently
unavailable rendering step. Once rendering exists, the default output is a
sibling `.html` file; an explicit relative output path is relative to the
working directory, and existing output will be overwritten.

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or a compatible newer SDK, then run:

```shell
dotnet build RDocs.sln
```

The application targets `net10.0` and has no NuGet package dependencies.
The MSTest project has test-only NuGet dependencies. Running the executable is
not yet a documentation-generation workflow.

Run functional unit tests with `dotnet test RDocs.sln`.

## Repository layout

- `src/RDocs/` — document reader, include resolver, and CLI shell.
- `templates/HTMLKit/` — illustrative HTML site template library; other
  template types belong in separate sibling kit folders.
- `examples/` — sample RDocs input and a static output illustration.
- `docs/` — format and architecture notes.
- `tests/` — MSTest project for behavioral tests.

See [the format notes](docs/format.md) for the proposed YAML subset and
[architecture notes](docs/architecture.md) for the planned components.
