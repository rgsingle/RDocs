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

Successful rendering atomically replaces an existing output file. Output uses UTF-8 without a BOM and preserves generated line breaks exactly.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help` for render help, or `RDocs.exe help render` for the equivalent help subcommand.

## Diagnostics and Exit Codes

Diagnostics use the original source path followed by one-based line and column values. Underlying expression, import, and rendering exceptions are retained as causes where available.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | A document, template, or rendering operation failed. |
| `2` | The command line is invalid. |
