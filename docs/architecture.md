# RDocs Parser Architecture

RDocs currently parses document framing, YAML, and template syntax. The library renderer supports expressions, conditionals, loops, and INCLUDE statements.

## Document Pipeline

`RDocDocument` separates YAML from Markdown/template text and preserves their
original line endings. `SimpleYamlDeserializer` returns local data and ordered,
source-located generic root directives without interpreting their values.
`RDocDocument` resolves ordered `%IMPORT` directives before local data, recursively
merging imported YAML data without parsing imported templates. Later imports override
earlier ones and local data wins; merging is shallow. Circular imports are not detected;
users must avoid them or recursive loading can exhaust the process stack. Other
directives are retained as data. It accepts absolute paths, either loading from disk or
parsing supplied source text. Direct path-constructor callers observe underlying file I/O exceptions.

## Flat Template Sections

`RDocDocument.TemplateSections` is an immutable ordered flat list of typed raw,
expression, statement, comment, and internal branch sections. `TemplateParser`
scans delimiters and statement payloads iteratively, using an explicit block
stack to validate boundaries and link conditional false targets, synthetic
branch jumps, and loop terminators. Nested `Body` and conditional branch
collections are not part of the parser API.

Statement sections retain typed operands, expression references, and precise
source locations. The parser rejects malformed operands, duplicate loop bindings,
invalid WITH mappings, and mismatched or missing block boundaries. It does not
evaluate expressions or load INCLUDE targets. The parser uses the dynamic expression
library's string literal parser to decode quoted statement targets.

Standalone statement and comment lines are trimmed during parsing; inline
sections retain surrounding literal text and raw sections preserve LF or CRLF.
Each parse owns its mutable state, so a `TemplateParser` can be reused
concurrently or after failure. Sections do not retain runtime collaborators.

## Rendering

`RDocRenderer` is the public rendering entry point. Its constructor accepts
an `RDocDocument` and a `ReadOnlyDictionary<string, object?>` of overrides, rejects
null arguments, retains the document reference, and shallow-copies override entries
using case-sensitive ordinal keys. Its getter-only `Document` and `Overrides`
properties expose that configuration; nested override objects remain shared with
the caller. `Render()` copies document data and applies overrides, replacing
same-named values (including null) and adding new keys without modifying document data.

`string Render()` traverses template sections in order, preserving literal text, omitting comments, and evaluating expressions against the merged data. Results are formatted with invariant culture, with null emitted as empty text. Expression failures are reported as source-located `RDocRenderException` instances. Conditionals and loops follow the linked section targets. Loop bindings shadow outer values until the loop ends, and enumerators are disposed. Empty templates return an empty string. INCLUDE resolves paths relative to the containing document and renders the child using its own data and explicitly mapped overrides; circular INCLUDE references are rejected. The CLI loads and renders an `.rdoc` file, then writes the output without replacing an existing destination.

YAML `%IMPORT` cycles are not detected, and recursive loading can exhaust the
process stack. Counted `FOR` loops have no maximum iteration limit.

## Markdown Parsing

`RDocs.Core.Parsing.Markdown.MarkdownParser.Parse(string)` parses independently
into an RDocs-owned, read-only `MarkdownDocument` containing `MarkdownNode`
blocks and nested inline nodes. `Kind` identifies the syntax; `Value`, `Info`,
`Level`, and `IsChecked` expose the applicable content and metadata. Table
cells carry their alignment in `Info`, and the first table row is the header.
`Span` is a half-open character range with a zero-based offset and length and
one-based line and column, measured in UTF-16 code units in the original
source. Container spans can include original quote or list prefixes. Each
parse has independent state and the parser can be reused concurrently.
There is no Markdown parsing package, HTML generation, or integration into
document rendering or the CLI.

This is a **subset, not CommonMark or full Markdown Guide compliance**:

- ATX headings require a space after one to six `#` characters. A trailing
  `{#id}` is recognized for ASCII letters, digits, underscores, and hyphens;
  heading IDs are not generated. Setext headings are not supported.
- Consecutive `>` lines form a blockquote. Lists use `-`, `+`, `*`, or up to
  nine digits followed by `.` or `)` and whitespace; nested blocks require
  spaces equal to the parent marker's full prefix. Blank lines end a list.
  Task markers `[ ]` and `[x]`/`[X]` followed by a space are recognized at
  the beginning of an item. Lazy continuation and tab indentation are not
  supported.
- Thematic breaks use three or more matching `*`, `-`, or `_` characters
  with optional spaces. Fences use at least three backticks or tildes; the
  closing fence must use the same character at least as many times. Fenced
  contents are literal, and an unclosed fence runs to the end of its container.
  Indented code blocks are not supported.
- Pipe tables require a header and a separator with at least three dashes per
  column. Separator colons provide left, right, or center alignment; escaped
  pipes are supported. Body rows retain their actual cell count, including
  extra or missing cells, rather than being padded or truncated.
- Footnotes use `[^label]` and single-line `[^label]: text` definitions, with
  ASCII alphanumeric, underscore, or hyphen labels. References are syntactic:
  no definition lookup, resolution, or duplicate checking is performed.
  Definition lists consist of one term line followed by one or more
  single-line `: description` lines.
- Inline syntax supports `**`/`__` bold, `*`/`_` italic, matching backtick
  runs for code, `[text](target)` links, `![alt](target)` images, `~~` strike,
  `==` highlight, `~` subscript, and `^` superscript. Delimiters must have
  nonempty content. Backslash escapes ASCII punctuation. `:shortcode:` is
  represented as an emoji node without checking a registry or converting it;
  smileys are not recognized.

Inline matching is intentionally simple: it does not implement CommonMark's
delimiter-flanking rules, nested brackets or parentheses in link destinations,
link titles, reference links, entity decoding, automatic links, or raw HTML
parsing. Unsupported markup remains text. Unmatched delimiters remain text;
malformed table separators do not start a table. Quotes, lists, and inline
constructs stop nesting after 64 levels and treat the remaining content as
literal text. Nodes retain source syntax rather than rendering it.
