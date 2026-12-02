![RDocs banner: Simple source. Structured documents.](assets/banner.png)

# RDocs

<img src="assets/icon.png" alt="RDocs project icon" width="96">

RDocs is a standalone .NET 10 command-line documentation generator. It combines
a YAML-style header and raw text with referenced HTML templates. The header
includes a reserved `%INCLUDE:` extension.

## Status

RDocs parses documents and named template definitions, renders imports and
HTML-escaped scalar values, and writes the result as UTF-8 without a BOM.
It implements a limited YAML subset, not full YAML.
Treat source documents and included templates as trusted input: body markup
is preserved, and relative includes are not confined to a project directory.

The CLI accepts `rdocs <input.rdoc> [-o|--output <path>] [--help]`. It returns
0 for success or help, 2 for invalid usage, and 1 for processing errors. The
default output is a sibling `.html` file; an explicit relative output path is
relative to the working directory. Existing output is replaced only after
rendering succeeds; the input and included templates cannot be used as output
paths.

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
or a compatible newer SDK, then run:

```shell
dotnet build RDocs.sln
```

The application targets `net10.0` and has no NuGet package dependencies.
The MSTest project has test-only NuGet dependencies.
RDocs is distributed as a portable framework-dependent application and
requires the .NET 10 runtime on the user's machine. See
[distribution](docs/distribution.md) for the publish command and run examples.

Generate the complete standalone example page from the repository root with:

```shell
dotnet run --project src/RDocs -- examples/example.rdoc -o example.html
```

Run functional unit tests with `dotnet test RDocs.sln`.

## Repository layout

- `src/RDocs/` — parser, renderer, include resolver, and CLI.
- `templates/HTMLKit/` — HTML site template library; other
  template types belong in separate sibling kit folders.
- `examples/` — sample RDocs input and its generated HTML snapshot.
- `docs/` — format and architecture notes.
- `tests/` — MSTest project for behavioral tests.

See [the format notes](docs/format.md) for the supported YAML subset and
[architecture notes](docs/architecture.md) for the implementation overview.
