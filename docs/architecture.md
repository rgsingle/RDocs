# RDocs Parser Architecture

RDocs currently parses document framing, YAML, and template syntax. The library renderer supports expressions, conditionals, loops, and INCLUDE statements.

## Document Pipeline

`RDocDocument` separates YAML from Markdown/template text and preserves their original line endings. Documents are read as UTF-8 without special handling for a leading U+FEFF character; it remains part of the source and does not make a following separator begin at the start of a line. `Header.RawYAML` exposes the original YAML text; `Header.Data` exposes the local, case-sensitive mapping; `Header.EffectiveData` exposes imported values merged with local values. `Header.Imports` exposes the original `%IMPORT` operands, and `Header.ResolvedImports` exposes corresponding absolute paths. Both lists preserve declaration/item order and duplicates. `RDocHeader` retains original directives and source locations internally. Nested YAML data collections retain their existing mutable value types. The former direct `RDocDocument.RawYaml` and `RDocDocument.Data` properties have been removed. `SimpleYamlDeserializer` returns local data and ordered, source-located generic root directives without interpreting their values. `RDocHeader` resolves paths relative to their declaring document, validates the import graph, then loads and merges imported data. `%IMPORT` is the only supported root directive; unknown root directives are rejected with a source-located error. Imported YAML data is recursively merged without parsing imported templates. Later imports override earlier ones and local data wins; merging is shallow. Circular imports are rejected with a source-located diagnostic at the import that closes the cycle. Shared and repeated non-circular imports are allowed. It loads from an absolute path, and callers observe underlying file I/O exceptions. The former constructor accepting supplied source text has been removed.

## Flat Template Sections

`RDocDocument.Template` owns an `RDocTemplate` whose `Text` property contains the raw template text; the former `RDocDocument.RawTemplate` property has been removed. The template also contains an immutable, source-ordered list of raw, expression, comment, and statement syntax sections, located directly in `Parsing/Templates`. Its single-use `Parse` implements delimiter scanning and resolves INCLUDE paths relative to the source file, requiring each target to exist. `Validate` checks statement operands, reserved names, and block structure without parsing expressions, mutating sections, or creating navigation links. Statements have specialized FOR, FOREACH, ENDFOR, IF/ELSEIF, ENDIF, and INCLUDE section types; other statements retain the base statement type.

Standalone statement and comment lines are trimmed during parsing; inline sections retain surrounding literal text and raw sections preserve LF or CRLF. Documents eagerly parse and validate their templates. The renderer scans validated sections for control-flow boundaries and checks loop bindings against merged data, overrides, and enclosing loops before rendering.

## Rendering

`RDocRenderer` is the public rendering entry point. Its constructor accepts an `RDocDocument` and a `ReadOnlyDictionary<string, object?>` of overrides, rejects null arguments, retains the document reference, and shallow-copies override entries using case-sensitive ordinal keys. Its getter-only `Document` and `Overrides` properties expose that configuration; nested override objects remain shared with the caller. `RenderMarkdown()` copies document data and applies overrides, replacing same-named values (including null) and adding new keys without modifying document data.

`string RenderMarkdown()` traverses template sections in order, preserving literal text, omitting comments, and evaluating expressions against the merged data. Results are formatted with invariant culture, with null emitted as empty text. Expression failures are reported as source-located `RDocRenderException` instances. Conditionals and loops scan for their matching boundaries. Loop bindings cannot collide with visible variables and leave scope when the loop ends; enumerators are disposed. Empty templates return an empty string. INCLUDE renders the resolved child using its own data and explicitly mapped overrides; circular INCLUDE references are rejected.

`RenderHTML(templateDirectory, template, assetBasePath)` first calls `RenderMarkdown()`, then parses the resulting text as Markdown and renders it as a complete HTML page. A null template directory selects the kit embedded in Core; an explicit directory supplies per-file overrides of that kit. The page template defaults to `page.html`, and the asset prefix defaults to an empty string. The CLI and project select HTML only for a case-insensitive `.html` output extension; other destinations receive raw text. The CLI's single-file `render` command writes output without replacing an existing destination. The `build` command applies project overrides and replaces declared destinations; it may leave completed outputs in place after a failure. The former public `RDocOutputRenderer` and `RDocRenderer.Render()` APIs have been removed; callers should construct an `RDocRenderer` and select the desired render method.

The CLI optionally normalizes line endings after rendering and before writing each output document, including literal code blocks. Without the option, existing renderer output is preserved. The conversion does not affect assets, source files, or templates.

Counted `FOR` loops have no maximum iteration limit.

## Markdown Parsing

`RDocs.Core.Parsing.Markdown.MarkdownParser.Parse(string)` parses independently into an RDocs-owned, read-only `MarkdownDocument` containing `MarkdownNode` blocks and nested inline nodes. `Kind` identifies the syntax; `Value`, `Info`, `Level`, and `IsChecked` expose the applicable content and metadata. Table cells carry their alignment in `Info`, and the first table row is the header. `Span` is a half-open character range with a zero-based offset and length and one-based line and column, measured in UTF-16 code units in the original source. Container spans can include original quote or list prefixes. Each parse has independent state and the parser can be reused concurrently. There is no Markdown parsing package, and Markdown parsing is separate from RDoc template evaluation. Both CLI commands use it when an output is HTML.

This is a **subset, not CommonMark or full Markdown Guide compliance**:

- ATX headings require a space after one to six `#` characters. A trailing `{#id}` is recognized for ASCII letters, digits, underscores, and hyphens; heading IDs are not generated. Setext headings are not supported.
- Consecutive `>` lines form a blockquote. Lists use `-`, `+`, `*`, or up to nine digits followed by `.` or `)` and whitespace; nested blocks require spaces equal to the parent marker's full prefix. Blank lines end a list. Task markers `[ ]` and `[x]`/`[X]` followed by a space are recognized at the beginning of an item. Lazy continuation and tab indentation are not supported.
- Thematic breaks use three or more matching `*`, `-`, or `_` characters with optional spaces. Fences use at least three backticks or tildes; the closing fence must use the same character at least as many times. Fenced contents are literal, and an unclosed fence runs to the end of its container. Indented code blocks are not supported.
- Pipe tables require a header and a separator with at least three dashes per column. Separator colons provide left, right, or center alignment; escaped pipes are supported. Body rows retain their actual cell count, including extra or missing cells, rather than being padded or truncated.
- Footnotes use `[^label]` and single-line `[^label]: text` definitions, with ASCII alphanumeric, underscore, or hyphen labels. References are syntactic: no definition lookup, resolution, or duplicate checking is performed. Definition lists consist of one term line followed by one or more single-line `: description` lines.
- Inline syntax supports `**`/`__` bold, `*`/`_` italic, matching backtick runs for code, `[text](target)` links, `![alt](target)` images, `~~` strike, `==` highlight, `~` subscript, and `^` superscript. Delimiters must have nonempty content. Backslash escapes ASCII punctuation. `:shortcode:` is represented as an emoji node without checking a registry or converting it; smileys are not recognized.

Inline matching is intentionally simple: it does not implement CommonMark's delimiter-flanking rules, nested brackets or parentheses in link destinations, link titles, reference links, entity decoding, automatic links, or raw HTML parsing. Unsupported markup remains text. Unmatched delimiters remain text; malformed table separators do not start a table. Quotes, lists, and inline constructs stop nesting after 64 levels and treat the remaining content as literal text. Nodes retain source syntax rather than rendering it.

## Markdown HTML Rendering

`RDocs.Core.Rendering.HTML.MarkdownNodeRenderer.Render(node)` renders one `MarkdownNode` and its descendants as an HTML fragment. Its constructor requires a template directory, which must exist and be valid and accessible. Each render reads and validates the named files needed for those nodes. A present override is used; an absent file falls back to the matching embedded component. An unreadable or malformed needed override fails instead of falling back. Unused files are ignored. The same renderer can be reused concurrently and observes later file changes. Changes during a render can affect later reads within that render. For example:

```csharp
var document = new MarkdownParser().Parse("# Hello\n\nA **fragment**.");
var nodes = new MarkdownNodeRenderer(templateDirectory);
string fragment = nodes.Render(document.Blocks[0]);
string page = new MarkdownRenderer(document, templateDirectory).Render();
```

`MarkdownRenderer` owns one parsed document and composes its blocks through a node renderer into a complete HTML page. The example default shell is `src/RDocs.Core/Rendering/HTML/Templates/page.html`; it is a page template, not a node component. It supplies the HTML doctype, `lang="en"`, UTF-8 charset, viewport, title, main content, and `{{style}}` for inline styling. An assets-enabled project computes the relative URL prefix for each output page, encoding directory names as URL segments. Standalone rendering and projects without assets use an empty prefix. The renderer does not publish files. An explicit constructor title (including an empty string) takes precedence; otherwise the first heading in document order is flattened to plain text and trimmed. With no heading or an empty first heading, the title is `Untitled`. No heading IDs, footnotes, or emoji are resolved by the page renderer.

The optional `pageTemplateFilename` selects a trusted UTF-8 page file, defaulting to `page.html`. The filename must be a single lowercase `.html` filename, not a path. Each `Render()` reads and validates the selected file, preferring the supplied directory and falling back to the embedded file only if absent. A page absent from both sources fails; an unreadable or malformed override fails without fallback. Required placeholders are `{{title}}` (escaped text) and `{{body}}` (rendered node HTML); optional `{{assetBasePath}}` is escaped scalar text. Optional `{{style}}` independently resolves `style.css` from the supplied directory or embedded kit and inserts its contents; place it inside a `<style>` element. An unreadable stylesheet override fails; CSS syntax is not validated. Case-insensitive `</style` sequences in the CSS are escaped to prevent premature element termination. A shell without `{{style}}` does not require `style.css`. Placeholder syntax and single-pass substitution follow the component rules below. A custom shell is responsible for providing its own complete document structure.

Each required component is a UTF-8 `<component>.html` file in the override directory or embedded kit. The renderer requests the fixed filenames below; directory lookup follows the filesystem's case rules and embedded names are case-sensitive. Unknown placeholders, unclosed placeholders, and stray `}}` in a required file are errors that identify the file. Other files are ignored. A component absent from both sources fails when needed. Placeholders use the exact form `{{name}}`, and substitution is single-pass. Each component may use only the following placeholders (and may omit any):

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

`children`, `head`, and `body` are rendered HTML; `text`, `label`, and `alt` are HTML-escaped source data. `level` and `start` are decimal numbers. The `*Attribute` placeholders are complete, escaped attributes including their leading space, or empty when absent. Place scalar placeholders in text or quoted attribute contexts, and complete attributes in an element's opening tag. Templates are **trusted developer HTML**, not sanitized; a malicious template can introduce executable markup or misuse placeholder contexts.

Rendering escapes source text, code and attributes, including raw HTML. Destinations with whitespace, control characters, or backslashes are rejected; relative and protocol-relative URLs are accepted, as are HTTP and HTTPS URLs, and `mailto:` links (not images). Other explicit schemes are rejected and the corresponding `href` or `src` is omitted. This policy does not validate remote content. Image alternative text is flattened from inline nodes. The first table row is the header and cell alignment uses `align`; body cell counts are not normalized. Explicit heading IDs are retained without generating slugs; fence info becomes a `language-` class without interpreting a language registry. Footnote references and definitions remain labeled but unlinked, with no lookup, duplicate checking, numbering, or global resolution. Emoji shortcodes remain literal. No link titles or metadata absent from the parser are inferred.
