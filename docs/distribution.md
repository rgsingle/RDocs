# Distribution

RDocs is distributed as a portable, framework-dependent application targeting
.NET 6, 8, or 10. The published files do not include the .NET runtime; users
need the runtime corresponding to the chosen target installed, but do not need
the SDK. No runtime identifier is required, so the published `RDocs.dll` can
run on any supported operating system with that runtime.

.NET 6 reached end of support on November 12, 2024 and no longer receives
security updates. Prefer a supported runtime; see the [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core).

Publish from the repository root with the checked-in profile:

```shell
dotnet publish src/RDocs/RDocs.csproj --property:PublishProfile=FrameworkDependent --framework net10.0
```

Choose `--framework net6.0`, `--framework net8.0`, or `--framework net10.0`
when publishing from the command line.

The output is written to
`src/RDocs/bin/Release/<framework>/publish/`. Distribute the contents of
that directory, then invoke the CLI through `dotnet`:

```shell
dotnet RDocs.dll --help
dotnet RDocs.dll path/to/document.rdoc --output path/to/output.html
```

The published directory includes the optional HTMLKit as flat `.rdoc` files
under `templates/HTMLKit/`, including the optional `procedure.rdoc`. It does
not include documentation or screenshot assets; those remain in
`docs/HTMLKit/` in the repository. Copy the kit into a document project if
desired; the generator does not require it. Documents and their included
templates remain separate inputs, and `%INCLUDE` paths resolve relative to
each declaring `.rdoc` file. For a first document using the published files,
follow the [quick start](../README.md#first-document).

The repository example can be run from a checkout with the published CLI:

```shell
dotnet src/RDocs/bin/Release/net10.0/publish/RDocs.dll examples/example.rdoc -o example.html
```
