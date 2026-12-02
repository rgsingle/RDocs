# Examples

`example.rdoc` composes a complete standalone HTML page from the optional
HTMLKit. `example-output.html` is the generated golden output checked by the
MSTest suite. Include paths resolve against the declaring `.rdoc` file, so
the example works when invoked from the repository root; absolute paths are
rejected.
