# Proposed document format

This summarizes the initial format contract, which may evolve. The header
parser is implemented; the renderer is not.
An RDocs document is intended to contain a YAML-style header followed by a
line containing `---` and a raw-text body. The header in the example uses the
reserved `%INCLUDE:` directive and a `title` context variable; the body
demonstrates a `{# ... #}` template comment and
`{% IMPORT title_block WITH title, summary %}`, adapted from the supplied
example for the HTMLKit title block. Template comment removal, imports,
escaping, and render-time error reporting are not implemented.

## Template inclusion

The proposed `%INCLUDE:` directive specifies a YAML block sequence of
template-file paths:

```yaml
%INCLUDE:
  - ../templates/HTMLKit/title_block.html
```

This reserved RDocs directive is distinct from ordinary context variables
such as `title`. Its syntax is YAML-directive-style, but it is an RDocs
extension, not a standard YAML directive or a valid ordinary YAML mapping key.
Each template path resolves relative to its declaring `.rdoc` file; absolute
paths are rejected. There is no project-root boundary or CLI root option.
The resolver reads included files as UTF-8 and registers their named
definitions. Names are case-sensitive and independent of file names; duplicate
names and unreadable files are errors.

## Template definitions

Each included file must contain one or more definitions:

```text
{% DEFINE greeting %}Hello, {{ name }}{% ENDDEFINE %}
{% DEFINE farewell %}Goodbye, {{ name }}{% ENDDEFINE %}
```

`{% IMPORT greeting %}` refers to the declared name, not the file name. A
definition name is one nonempty, whitespace-free token excluding `{`, `}`, and
`%`. Definitions cannot nest, and names must be unique across all included
files. Outside definitions, only whitespace and template comments are allowed.
Malformed or unclosed definition tags are errors. Bodies are retained as
written; imports, interpolation, and rendering remain unimplemented.

## Import arguments

The proposed import syntax passes variables to a partial using
`WITH source [AS alias], ...`. Variable names are case-sensitive. `AS`
renames a source variable for use inside the partial; without `AS`, the
original name is preserved. For example:

```text
{% IMPORT template_name WITH name1 AS name, title %}
```

In the partial, `name1` is available as `name`, while `title` remains
`title`. Import parsing and rendering are not implemented.

## Intended YAML subset

The parser uses only the .NET base class library and does not support full
YAML. The supported subset is:

- A top-level mapping whose values are scalar strings or simple block
  sequences of scalar strings. `title` is a scalar string.
- Block sequence items on their own lines, indented by two spaces and
  introduced by `-` and one space.
- Simple unquoted keys and values, or double-quoted string values without
  escape sequences.
- Scalar values follow the key's colon and exactly one space; tabs are not
  accepted for header indentation.
- Blank lines and lines beginning with `#` as comments.
- A `---` line terminating the RDocs header.

Nested mappings, nested or flow sequences, multiline scalars, tags, anchors,
aliases, implicit typing, and other YAML features are outside this initial subset.
Metadata keys match `[A-Za-z_][A-Za-z0-9_-]*` and must be unique. Header
sequences must contain at least one item; an empty scalar must be quoted.
Comments occupy whole lines. Quoted strings do not support escapes, and
unsupported scalar syntax is rejected. Input is strict UTF-8 with an optional
BOM. The first exact `---` line is required, and the body after it is
preserved unchanged.
Format errors report the source path and a one-based line and column when
available.

The `%INCLUDE:` extension above uses the same two-space block-sequence form.
See [the example](../examples/example.rdoc).
