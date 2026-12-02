# Distribution

RDocs is distributed as a portable, framework-dependent .NET 10 application.
The published files do not include the .NET runtime; users need the .NET 10
runtime installed, but do not need the SDK. No runtime identifier is required,
so the published `RDocs.dll` can run on any supported operating system with
that runtime.

Publish from the repository root with the checked-in profile:

```shell
dotnet publish src/RDocs/RDocs.csproj --property:PublishProfile=FrameworkDependent
```

The output is written to
`src/RDocs/bin/Release/net10.0/publish/`. Distribute the contents of that
directory, then invoke the CLI through `dotnet`:

```shell
dotnet RDocs.dll --help
dotnet RDocs.dll path/to/document.rdoc --output path/to/output.html
```

The published directory includes the optional HTMLKit under
`templates/HTMLKit/` alongside the generator. Copy the kit into a document
project if desired; the generator does not require the kit. Documents and
their included templates remain separate inputs, and `%INCLUDE` paths resolve
relative to each declaring `.rdoc` file. For a first document using the
published files, follow the [quick start](../README.md#first-document).

The repository example can be run from a checkout with the published CLI:

```shell
dotnet src/RDocs/bin/Release/net10.0/publish/RDocs.dll examples/example.rdoc -o example.html
```
