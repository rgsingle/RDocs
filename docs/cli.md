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

Rendering is not implemented. A valid render request reports a processing
failure without reading the input or writing the requested output.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help` for render help, or `RDocs.exe help render` for the equivalent help subcommand.

## Diagnostics and Exit Codes

Invalid arguments produce a usage diagnostic; valid render requests report
that rendering is unavailable.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | Rendering is unavailable. |
| `2` | The command line is invalid. |
