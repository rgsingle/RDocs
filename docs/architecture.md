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

`string Render()` traverses template sections in order, preserving literal text, omitting comments, and evaluating expressions against the merged data. Results are formatted with invariant culture, with null emitted as empty text. Expression failures are reported as source-located `RDocRenderException` instances. Conditionals and loops follow the linked section targets. Loop bindings shadow outer values until the loop ends, and enumerators are disposed. Empty templates return an empty string. INCLUDE resolves paths relative to the containing document and renders the child using its own data and explicitly mapped overrides; circular INCLUDE references are rejected. The CLI's single-file `render` command writes output without replacing an existing destination. The `build` command applies project overrides and selects raw output or Markdown-to-HTML rendering from each declared output extension; it replaces declared destinations and may leave completed outputs in place after a failure.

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
There is no Markdown parsing package, and Markdown parsing is separate from RDoc
template evaluation. Both CLI commands use it when an output is HTML.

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

## Markdown HTML Rendering

`RDocs.Core.Rendering.HTML.MarkdownNodeRenderer.Render(node)` renders one
`MarkdownNode` and its descendants as an HTML fragment. Its constructor requires
a template directory. Each render reads and validates the explicitly named files
needed for those nodes; it neither scans the directory nor uses embedded
fallbacks. Unused files are ignored, and missing or invalid required files report
their paths. The same renderer can be reused concurrently and observes later file
changes. Changes during a render can affect later reads within that render.
For example:

```csharp
var document = new MarkdownParser().Parse("# Hello\n\nA **fragment**.");
var nodes = new MarkdownNodeRenderer(templateDirectory);
string fragment = nodes.Render(document.Blocks[0]);
string page = new MarkdownRenderer(document, templateDirectory).Render();
```

`MarkdownRenderer` owns one parsed document and composes its blocks through a
node renderer into a complete HTML page. The example default shell is
`src/RDocs.Core/Rendering/HTML/Templates/page.html`; it is a page template,
not a node component. It supplies the HTML doctype, `lang="en"`, UTF-8 charset,
viewport, title, main content, and a link to `{{assetBasePath}}rdocs.css`. An
assets-enabled project computes the relative URL prefix for each output page,
encoding directory names as URL segments. Standalone rendering and projects
without assets use an empty prefix. Rendering never copies CSS implicitly; it
must be in the declared asset source or deployed separately. An
explicit constructor title (including an empty string) takes precedence;
otherwise the first heading in document order is flattened to plain text and
trimmed. With no heading or an empty first heading, the title is `Untitled`.
No heading IDs, footnotes, or emoji are resolved by the page renderer.

The required template directory and optional `pageTemplateFilename` select a
trusted UTF-8 page file, defaulting to `page.html`. The filename must be a
single `.html` filename, not a path. Each `Render()` reads and validates the
selected file. Its only placeholders are `{{title}}`
(escaped text) and `{{body}}` (rendered node HTML), both required. The optional
`{{assetBasePath}}` and `{{sidebarNavigation}}` placeholders are supported.
Asset paths are escaped scalar text; sidebar navigation is empty for standalone
rendering or when the project has no sidebar data or its value is null. The
default shell includes both slots; custom shells remain compatible with only
title/body and opt in by adding them.
Placeholder syntax and single-pass substitution follow the component rules
below. A custom shell is responsible for providing its own complete document
structure.

Project builds may define `data.sidebarNavigation` as a sequence of mappings
with nonempty `label` and `url` strings and an optional `children` sequence.
Top-level entries may have one child level; child mappings allow only `label`
and `url`. `RDocProject.Load` validates and copies only those entries into an
immutable page-render context; the original
generic project data mapping remains unchanged and continues to be passed to
RDoc evaluation with existing shallow override and include-scoping semantics.
`MarkdownRenderer` renders that context only when the page shell uses the
sidebar slot. `MarkdownNodeRenderer` still receives only the template directory
and does not acquire project data.

The menu uses the fixed UTF-8 files `sidebar-navigation.html` (required
placeholder `{{items}}`) and `sidebar-navigation-item.html` (required
placeholders `{{hrefAttribute}}`, `{{label}}`, and `{{children}}`). The wrapper
uses semantic `<nav aria-label="Site navigation"><ul>...</ul></nav>` markup and
items use native anchors in list items, with child lists nested one level.
Labels are HTML-escaped as text;
URLs are HTML-escaped as attributes and use the same destination-scheme and
character safety policy as Markdown links. URLs are user-authored and emitted
as supplied; nested page destinations do not trigger rewriting. These two
components are loaded directly from the configured directory at render time
only when a nonempty sidebar list and shell slot require them. There is no
discovery, fallback, or caching; required missing or invalid templates report
their paths, and unused files are ignored.

Each required component is a UTF-8 `<component>.html` file directly in the
directory. The renderer requests the fixed filenames below; filename matching
follows the filesystem's case rules. Unknown placeholders, unclosed
placeholders, and stray `}}` in a required file are errors that identify the
file. Other files are ignored. A missing component fails only when needed.
Placeholders use the exact form `{{name}}`, and substitution is single-pass.
Each component may use only the following placeholders (and may omit any):

| Component file name | Placeholders | Example element |
|---|---|---|
| `paragraph`, `blockquote`, `unordered-list`, `list-item`, `definition-list`, `definition-term`, `definition-description`, `bold`, `italic`, `strikethrough`, `highlight`, `subscript`, `superscript`, `table-row` | `children` | `p`, `blockquote`, `ul`, `li`, `dl`, `dt`, `dd`, `strong`, `em`, `del`, `mark`, `sub`, `sup`, `tr` respectively |
| `heading` | `level`, `idAttribute`, `children` | `h1` through `h6` |
| `ordered-list` | `start`, `children` | `ol` |
| `task-item` | `checkedAttribute`, `children` | `li` with disabled checkbox |
| `thematic-break` | none | `hr` |
| `fenced-code` | `languageAttribute`, `text` | `pre` containing `code` |
| `table` | `head`, `body` | `table` with `thead` and `tbody` |
| `table-header-cell`, `table-cell` | `alignmentAttribute`, `children` | `th`, `td` |
| `footnote-definition` | `label`, `children` | `div` with label |
| `text`, `inline-code`, `emoji` | `text` | literal text, `code`, literal shortcode |
| `link` | `destinationAttribute`, `children` | `a` |
| `image` | `destinationAttribute`, `alt` | `img` |
| `footnote-reference` | `label` | `sup` with literal reference |

`children`, `head`, and `body` are rendered HTML; `text`, `label`, and `alt`
are HTML-escaped source data. `level` and `start` are decimal numbers. The
`*Attribute` placeholders are complete, escaped attributes including their
leading space, or empty when absent. Place scalar placeholders in text or
quoted attribute contexts, and complete attributes in an element's opening tag.
Templates are **trusted developer HTML**, not sanitized; a malicious template
can introduce executable markup or misuse placeholder contexts.

Rendering escapes source text, code and attributes, including raw HTML.
Destinations with whitespace, control characters, or backslashes are rejected;
relative and protocol-relative URLs are accepted, as are HTTP and HTTPS URLs,
and `mailto:` links (not images). Other explicit schemes are rejected and the
corresponding `href` or `src` is omitted. This policy does not validate remote
content. Image alternative text is flattened from inline nodes. The first table
row is the header and cell alignment uses `align`; body cell counts are not
normalized. Explicit heading IDs are retained without generating slugs; fence
info becomes a `language-` class without interpreting a language registry.
Footnote references and definitions remain labeled but unlinked, with no lookup,
duplicate checking, numbering, or global resolution. Emoji shortcodes remain
literal. No link titles or metadata absent from the parser are inferred.
