# Document format

This summarizes the initial format contract, which may evolve.
An RDocs document contains a YAML-style header followed by a
line containing `---` and a raw-text body. The header in the example uses the
reserved `%INCLUDE:` directive and a `title` context variable; the body
demonstrates a `{# ... #}` template comment and
`{% IMPORT title_block WITH title, summary %}`, adapted from the supplied
example for the HTMLKit title block.

## Template inclusion

The `%INCLUDE:` directive specifies a YAML block sequence of
template-file paths:

```yaml
%INCLUDE:
  - ../templates/HTMLKit/title_block.rdoc
```

This reserved RDocs directive is distinct from ordinary context variables
such as `title`. Its syntax is YAML-directive-style, but it is an RDocs
extension, not a standard YAML directive or a valid ordinary YAML mapping key.
Each template path resolves relative to its declaring `.rdoc` file; absolute
paths are rejected. There is no project-root boundary or CLI root option.
The resolver reads included `.rdoc` files as normal UTF-8 documents, including
their header and body, and registers the named definitions in their bodies.
Their own includes resolve relative to the included document, recursively.
An include-only document may have an empty body; include cycles are errors.
Legacy `.html` definition files remain supported. Extensions are
case-insensitive. Names are case-sensitive and independent of file names;
duplicate names and unreadable files are errors.

RDocs documents and included templates are trusted inputs. Parent-relative
includes are allowed and are not confined to the project directory. Literal
body markup is emitted unchanged, so do not render untrusted `.rdoc` content
into pages served to other users.

## Template definitions

Each included document's body contains one or more definitions (or may be
empty when it includes other documents):

```text
name: friend
---
{% DEFINE greeting %}Hello, {{ name }}{% ENDDEFINE %}
{% DEFINE farewell %}Goodbye, {{ name }}{% ENDDEFINE %}
```

`{% IMPORT greeting %}` refers to the declared name, not the file name. A
definition name is one nonempty, whitespace-free token excluding `{`, `}`, and
`%`. Definitions cannot nest, and names must be unique across all included
files. Outside definitions, only whitespace and template comments are allowed.
Malformed or unclosed definition tags are errors. Bodies are retained as
written and processed when rendered.

## Import arguments

The import syntax passes variables to a partial using
`WITH source [AS alias], ...`. Variable names are case-sensitive. `AS`
renames a source variable for use inside the partial; without `AS`, the
original name is preserved. For example:

```text
{% IMPORT template_name WITH name1 AS name, title %}
```

In the partial, `name1` is available as `name`, while `title` remains
`title`. Each definition starts with its declaring document's metadata as
defaults. Imports without `WITH` overlay the full caller context; `WITH`
overlays only the named values, including aliases, so unselected caller values
remain inaccessible unless the template declares its own default for them.
Each nested import applies its own declaring document's defaults first, then
its immediate caller's selected context. Defaults may be scalars or sequences
and follow the normal header validation rules. Missing `WITH` sources are
errors even when a default exists. Duplicate aliases, missing values or templates, and unproductive import cycles
are errors. Repeated non-cyclic imports are allowed.

A source may also be an object field, with an explicit simple alias:
`{% IMPORT sidebar_nodes WITH node.children AS pages %}`. A dotted source
without `AS` is invalid. The field can be scalar or sequence-valued.

Recursive imports are permitted only with `WITH`, and only when at least one
selected argument is a sequence strictly nested inside a context value of the
previous active invocation of that same template, and is not itself a value
in that invocation's context. Passing the same sequence again, or omitting
`WITH`, is an import cycle error. This rule also applies to indirect recursion.
Use a condition to stop at leaves:

```text
{% DEFINE sidebar_nodes %}
{% FOREACH node IN pages %}
  <li>{{ node.title }}
  {% IF node.children %}<ul>{% IMPORT sidebar_nodes WITH node.children AS pages %}</ul>{% ENDIF %}
  </li>
{% ENDFOREACH %}
{% ENDDEFINE %}
```

Invoke it with `{% IMPORT sidebar_nodes WITH pages %}`. Every import, recursive
or otherwise, counts toward a maximum of 64 simultaneously active imports.
Evaluation also permits at most 256 combined nested block and import calls.
Exceeding either limit is a source-located error, not truncated output.

`{{ name }}` interpolates a scalar string using HTML escaping. List-valued
metadata can be passed through imports but cannot be interpolated. Literal
body markup is preserved, and `{# ... #}` comments are removed. Comments
cannot nest, and unterminated comments or directives are errors.
See the [HTMLKit authoring example](../examples/authoring.rdoc) for composing
links, lists, navigation, and tables without treating metadata as markup.

## Conditional and loop statements

Statements are case-sensitive and can nest inside each other and imported
templates. Each conditional selects the first true branch:

```text
{% IF primary %}Primary
{% ELSEIF secondary %}Secondary
{% ELSE %}Neither
{% ENDIF %}
```

Conditions are a single case-sensitive variable name, not an expression.
A missing variable, empty scalar or empty sequence is false; a nonempty
scalar or sequence is true. In particular, the strings `false` and `0` are
true. There are no comparisons, negation, boolean operators or literals.
Only the selected branch is evaluated.

```text
{% FOR number IN 1..4 %}{{ number }} {% ENDFOR %}
{% FOREACH item IN items %}<li>{{ item }}</li>{% ENDFOREACH %}
```

`FOR` takes literal 32-bit decimal bounds (optionally prefixed with `-`) and counts upwards from
the first bound, inclusive, to the second, exclusive. If the first bound is
greater than or equal to the second, the loop is empty. `FOREACH` requires a
sequence variable, visits its items in order, and does nothing for an
empty sequence. Missing or scalar sources are errors. Headers cannot currently
declare empty sequences, but callers of the rendering API can supply them.

Each iteration binds its item in a fresh local scope; it shadows an
existing variable of the same name without changing the enclosing scope.
Nested loops and imports see that binding, and `WITH` still restricts imported
context. Values are escaped during interpolation as usual. Syntax is checked
even in unselected branches. Unmatched, misplaced or unclosed block markers,
invalid operands, out-of-range bounds and invalid loop sources report the
source location. Template blocks may nest at most 128 levels, and a render
may execute at most 100,000 loop iterations in total, including nested loops
and imports. Literal markup and included files remain trusted input.

Sequences may instead contain objects with scalar or sequence fields. In an object
loop, use `{{ item.field }}` or `{% IF item.field %}`; missing fields are false
in conditions and errors when interpolated. Use
`{% FOREACH child IN item.children %}` to iterate a sequence field.
Field references consist of a variable and one field; bind each nested object
in a loop to access its fields. Fields and bound items may be passed with `WITH`.
An object loop binding is true in a condition, even if its fields are empty.
`{% IFDEFINED item.field %}...{% ENDIF %}` tests whether the field exists,
including when its value is empty. `IFDEFINED` also works with ordinary
variables and supports `ELSEIF` and `ELSE` branches like `IF`.

## YAML subset

The parser uses only the .NET base class library and does not support full
YAML. The supported subset is:

- A top-level mapping whose values are scalar strings or block sequences of
  scalar strings or objects. Object fields may themselves be block sequences.
- Block sequence items on their own lines, indented by two spaces and
  introduced by `-` and one space.
- Simple unquoted keys and values, or double-quoted string values with the
  escape sequences described below.
- Scalar values follow the key's colon and exactly one space; tabs are not
  accepted for header indentation.
- Blank lines and lines beginning with `#` as comments.
- A `---` line terminating the RDocs header.

An object sequence uses `  - key: value` for its first field and
`    key: value` for subsequent fields. A field may instead end at the colon
and contain a sequence indented two further spaces. A first field ending in a
colon is treated as a scalar item unless followed by such a sequence. The same rules
apply at each level, up to 64 nested sequence levels including the top-level
sequence. Fields must be unique; scalar and object items cannot be mixed in one
sequence. For example:

```yaml
steps:
  - type: input
    text: Enter status
    pattern: ^READY$
  - type: text
    text: Continue
pages:
  - title: Guide
    href: guide.html
    children:
      - title: Setup
        href: setup.html
        children:
          - title: Advanced
            href: advanced.html
```

Nested mappings outside sequence items, flow sequences, multiline scalars, tags, anchors,
aliases, implicit typing, and other YAML features are outside this initial subset.
Metadata keys match `[A-Za-z_][A-Za-z0-9_-]*` and must be unique. Header
sequences must contain at least one item; an empty scalar must be quoted.
Comments occupy whole lines. In double-quoted strings, `\"` represents a
double quote and `\\` represents one backslash. These are the only supported
escapes: other escapes, a trailing backslash, unescaped internal quotes, and
missing closing quotes are errors. For example, `title: "She said \"go\": now"`
decodes to `She said "go": now`, and `pattern: "C:\\temp"` decodes to
`C:\temp`. Plain scalar restrictions are unchanged; quote prose containing
quotes or a colon followed by whitespace. The same rules apply to sequence
items, object fields, includes, and manifest paths. Unsupported scalar syntax
is rejected. Input is strict UTF-8 with an optional
BOM. The first exact `---` line is required, and the body after it is
preserved unchanged.
Format errors report the source path and a one-based line and column when
available.

## CLI and output

The CLI accepts `rdocs <input.rdoc> [-o|--output <path>] [--help]`. Without
an output option, the generated file is a sibling of the input with a `.html`
extension. Explicit relative output paths are resolved from the process working
directory. Successful output is UTF-8 without a BOM and replaces an existing
file. The output directory must already exist and be writable. Missing or
unreadable includes report the referring document and include line, resolved
template path, and underlying error. Output write errors identify the output
path and directory. The input document and included templates cannot be used
as output targets. Rendering completes before output replacement; failed generation
leaves any existing output unchanged and does not leave a partial output file.
Exit codes are 0 for success or help, 1 for processing errors, and 2 for
invalid command usage. Diagnostics go to standard error and help goes to
standard output.
The `%INCLUDE:` extension above uses the same two-space block-sequence form.
See [the example](../examples/example.rdoc) and
[troubleshooting](troubleshooting.md).

## Build manifests

`rdocs build site.yaml` generates a set of pages using the same per-document
pipeline and named templates. A manifest is strict UTF-8 with an optional BOM:

```yaml
documents:
  - source: docs/index.rdoc
    output: site/index.html
  - source: docs/guide.rdoc
    output: site/guide.html
```

This BCL-only YAML subset consists of exactly one `documents:` key and a
nonempty sequence. Each item must have `source` followed by `output`, using
the exact indentation shown. Values are nonempty unquoted or double-quoted
strings using the scalar rules above, including the two supported escapes.
Comments occupy whole lines, blank lines are allowed, and tabs in indentation,
other keys, inline comments, anchors, tags, flow syntax and other YAML features
are rejected. Each path is relative to the manifest directory, regardless of
the working directory; absolute and drive-qualified paths are rejected.
Parent-relative paths are allowed, so manifests are trusted input and there is
no project-root boundary. Each output is explicit; its directory must already
exist and be writable. Links between generated pages must be authored relative
to their output locations. Includes still resolve relative to each source.

Before writing, RDocs rejects duplicate sources, duplicate outputs, and any
output matching the manifest, any source, or any included template, including
existing symbolic-link aliases. Path comparisons are case-insensitive on
Windows and macOS and case-sensitive elsewhere. It reads and resolves every
source and include before writing anything: a manifest, collision, source, or
include error aborts the whole batch. After that preflight, pages are rendered
in order; rendering or output errors are reported per source, leave that page's
existing output unchanged, and do not stop later pages. Successful pages are
not rolled back. A build returns 1 if any page fails, or 0 if all succeed;
invalid command usage returns 2. Existing outputs may be replaced on success.
Like single-document generation, this is not a transaction and assumes files
are not concurrently modified during a build.
