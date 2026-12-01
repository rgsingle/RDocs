# Proposed document format

This is a design sketch, not an implemented or finalized specification.
An RDocs document is intended to contain a YAML header followed by a line
containing `---` and a raw-text body. The header in the example uses `include`
and `title`; the body demonstrates a `{# ... #}` template comment and
`{% IMPORT title_block WITH title %}`, as in the supplied example. The
semantics of template comments and references, import resolution, escaping, and
error reporting remain to be designed and are not implemented.

## Intended YAML subset

The future parser is intended to use only the .NET base class library. It will
not claim full YAML support. The initial proposed subset is:

- A top-level mapping whose values are scalar strings or simple block
  sequences of scalar strings, as used by `title` and `include` respectively.
- Block sequence items on their own indented lines, introduced by `-`.
- Simple unquoted keys and values, or double-quoted string values without
  escape sequences.
- Blank lines and lines beginning with `#` as comments.
- A `---` line terminating the header.

Nested mappings, nested or flow sequences, multiline scalars, tags, anchors,
aliases, implicit typing, and other YAML features are outside this initial subset.
Exact whitespace, quoting, and validation rules remain to be specified before
implementation. No YAML parsing is present in the current scaffold.

See [the example](../examples/example.rdoc). Its include path is relative to
the repository root for illustration, not a promise of how paths will be
resolved.
