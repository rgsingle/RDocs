# Distribution

RDocs is distributed as a portable, framework-dependent application targeting
.NET 6, 8, or 10. The published files do not include the .NET runtime; users
need the runtime corresponding to the chosen target installed, but do not need
the SDK. No runtime identifier is required, so the published `RDocs.dll` can
run on any supported operating system with that runtime.

.NET 6 reached end of support on November 12, 2024 and no longer receives
security updates. Prefer a supported runtime; see the [.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core).

Obtain a published distribution for `net6.0`, `net8.0`, or `net10.0` and
place all its files together, preserving their directory structure:

```text
rdocs/
  RDocs.dll
  ... other published files
  templates/
    HTMLKit/
      starter.rdoc
      ... other kit files
```

From `rdocs/`, invoke the CLI through `dotnet`:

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

For an example run from a source checkout, see the
[repository example](../README.md#repository-example).
