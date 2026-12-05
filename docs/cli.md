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
HTML, and expression values are not escaped. Use `generate` for an HTML site.

## Batch Build

Use `RDocs.exe build project.yaml` to render several `.rdoc` files into one
directory. The YAML project file contains an `outputDirectory` and a non-empty
`documents` sequence; every entry declares an `input` and an `output` file name:

```yaml
outputDirectory: output
data:
  title: "Batch Project Notes"
documents:
  - input: quick-start.rdoc
    output: quick-start.md
```

See [`docs/examples/build-project.yaml`](examples/build-project.yaml) for a
runnable project. Relative input paths and the output directory are resolved
from the project file's directory. Each output must be a file name (not a path)
inside that directory. The output directory is created if needed. Project keys
and entries are validated strictly; inputs must exist and use the `.rdoc`
extension, output names must be unique, and existing destinations are never
overwritten.

Optional `data` is a YAML mapping applied to each listed document after its
imported and local YAML data. Keys are case-sensitive, and matching values are
replaced shallowly, including by null. Project data is scoped to each top-level
document: included documents receive their own data and only values explicitly
passed with `INCLUDE ... WITH`. Omit `data` to apply no overrides. The project
uses the same YAML subset as [document data](yaml-data.md); `data`, when
present, must be a mapping.

All inputs are loaded and rendered before output files are staged, so an input
or render failure publishes no outputs. Files are staged in the destination
directory before publication. A filesystem failure during publication triggers
cleanup of staged and already-published files; any cleanup failure is included
in the diagnostic.

## Generate a site

`RDocs.exe generate <manifest> <source-directory> <template-directory> <output-directory>`
requires all four paths. It evaluates each `.rdoc` document, parses the resulting
Markdown, renders HTML using the configured page and component templates, and
recursively copies assets. Existing declared output files are overwritten;
unrelated output files are left untouched. A failure can leave earlier pages or
assets in place. See the [site configuration guide](site-configuration.md) for
the manifest, a runnable example, and path safety limitations.

## Help

Use `RDocs.exe --help` for root help, `RDocs.exe render --help` for render
help, `RDocs.exe build --help` for build help, and `RDocs.exe generate --help`
for site help. `RDocs.exe help <command>` is equivalent.

## Diagnostics and Exit Codes

Invalid arguments produce a usage diagnostic. Input, parsing, rendering, and
output failures produce a processing diagnostic. Existing destinations are
rejected by `render` and `build`, but replaced by `generate` as described above.

| Exit code | Meaning |
| --- | --- |
| `0` | The command completed successfully. |
| `1` | Project loading, input loading, parsing, rendering, or output writing failed. |
| `2` | The command line is invalid. |

## Known Limitations

YAML `%IMPORT` cycles are not detected; recursive imports can exhaust the
process stack. Counted `FOR` loops have no maximum iteration limit. Keep import
graphs acyclic and loop bounds appropriate for the work being rendered.
