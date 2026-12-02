# Examples

`example.rdoc` composes a complete standalone HTML page from the optional
HTMLKit. `example-output.html` is the generated golden output checked by the
MSTest suite. Include paths resolve against the declaring `.rdoc` file, so
the example works when invoked from the repository root; absolute paths are
rejected.

`authoring.rdoc` demonstrates links, navigation, a sequence-driven list, and a table using the
starter bundle. It also includes [footer.html](footer.html), a headerless
non-`.rdoc` definition, and imports it with an escaped caller value. The kit's
[page_end.rdoc](../templates/HTMLKit/page_end.rdoc) illustrates an included
`.rdoc` template with an empty header and no variable declarations; the
example imports it to close the page. Generate it with
`dotnet run --project src/RDocs -- examples/authoring.rdoc -o authoring.html`.
See the [HTMLKit guide](../templates/HTMLKit/README.md#links-lists-tables-and-navigation)
for dependencies, accessibility, and the trusted-markup boundary.

`site.yaml` builds both documents with
`dotnet run --project src/RDocs -- build examples/site.yaml`. It writes
`index.html` and `authoring.html` alongside the manifest. The two pages are
independent; write links relative to the generated output paths when connecting
pages. See [manifest format](../docs/format.md#build-manifests) for the subset,
path rules, collision checks, and partial-failure behavior.
