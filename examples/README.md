# Examples

`example.rdoc` composes a complete standalone HTML page from the optional
HTMLKit. `example-output.html` is the generated golden output checked by the
MSTest suite. Include paths resolve against the declaring `.rdoc` file, so
the example works when invoked from the repository root; absolute paths are
rejected.

`authoring.rdoc` demonstrates links, navigation, lists, and a table using the
starter bundle. Generate it with
`dotnet run --project src/RDocs -- examples/authoring.rdoc -o authoring.html`.
See the [HTMLKit guide](../templates/HTMLKit/README.md#links-lists-tables-and-navigation)
for dependencies, accessibility, and the trusted-markup boundary.
