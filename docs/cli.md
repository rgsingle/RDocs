# Command-Line Interface

## Render

The `render` command requires one input `.rdoc` path and one output path:

```console
RDocs.exe render example.rdoc --output out.md
```

The output path can be supplied positionally or with `--output` (`-o`):

```console
RDocs.exe render example.rdoc out.md
RDocs.exe render example.rdoc -o out.md
```

The original two-path form remains supported for compatibility:

```console
RDocs.exe example.rdoc out.md
```

The command loads and parses the input document, renders its template, and
writes the result as UTF-8 without a byte-order mark. Existing output files are
never overwritten. Rendering completes before output is written, and output is
published only after the temporary file has been fully written; input, parse,
render, and output failures return a processing failure.

The rendered template is written as-is: Markdown stays Markdown, HTML stays
HTML, and expression values are not escaped. The CLI does not convert Markdown
into HTML or generate a standalone site.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help` for render help, or `RDocs.exe help render` for the equivalent help subcommand.

## Diagnostics and Exit Codes

Invalid arguments produce a usage diagnostic. Input, parsing, rendering, and
output failures produce a processing diagnostic; an existing destination is
reported as a failure and is left unchanged.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | Input loading, parsing, rendering, or output writing failed. |
| `2` | The command line is invalid. |

## Known Limitations

YAML `%IMPORT` cycles are not detected; recursive imports can exhaust the
process stack. Counted `FOR` loops have no maximum iteration limit. Keep import
graphs acyclic and loop bounds appropriate for the work being rendered.
