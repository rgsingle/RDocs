# RDocs Parser Architecture

RDocs currently parses document framing, YAML, and template syntax. The library renderer supports expressions, conditionals, loops, and INCLUDE statements.

## Document Pipeline

![Diagram connecting YAML and a Markdown template with evaluated Markdown, HTML and CSS, and RDocs.](assets/rdocs-architecture.png)

*Conceptual overview of the RDocs document pipeline.*

`RDocDocument` separates YAML from Markdown/template text and preserves their original line endings. Documents are read as UTF-8 without special handling for a leading U+FEFF character; it remains part of the source and does not make a following separator begin at the start of a line. `Header.RawYAML` exposes the original YAML text; `Header.Data` exposes the local, case-sensitive mapping; `Header.EffectiveData` exposes imported values merged with local values. `Header.Imports` exposes the original `%IMPORT` operands, and `Header.ResolvedImports` exposes corresponding absolute paths. Both lists preserve declaration/item order and duplicates. `RDocHeader` retains original directives and source locations internally. Nested YAML data collections retain their existing mutable value types. `SimpleYamlDeserializer` returns local data and ordered, source-located generic root directives without interpreting their values. `RDocHeader` resolves paths relative to their declaring document, validates the import graph, then loads and merges imported data. `%IMPORT` is the only supported root directive; unknown root directives are rejected with a source-located error. Imported YAML data is recursively merged without parsing imported templates. Later imports override earlier ones and local data wins; merging is shallow. Circular imports are rejected with a source-located diagnostic at the import that closes the cycle. Shared and repeated non-circular imports are allowed. It loads from an absolute path, and callers observe underlying file I/O exceptions.

## Flat Template Sections

`RDocDocument.Template` owns an `RDocTemplate` whose `Text` property contains the raw template text. The template also contains an immutable, source-ordered list of raw, expression, comment, and statement syntax sections, located directly in `Parsing/Templates`. Its single-use `Parse` implements delimiter scanning and resolves INCLUDE paths relative to the source file, requiring each target to exist. `Validate` checks statement operands, reserved names, and block structure without parsing expressions, mutating sections, or creating navigation links. Statements have specialized FOR, FOREACH, ENDFOR, IF/ELSEIF, ENDIF, and INCLUDE section types; other statements retain the base statement type.

Standalone statement and comment lines are trimmed during parsing; inline sections retain surrounding literal text and raw sections preserve LF or CRLF. Documents eagerly parse and validate their templates. The renderer scans validated sections for control-flow boundaries and checks loop bindings against merged data, overrides, and enclosing loops before rendering.

## Rendering

`RDocRenderer` is the public rendering entry point. Its constructor accepts an `RDocDocument` and a `ReadOnlyDictionary<string, object?>` of overrides, rejects null arguments, retains the document reference, and shallow-copies override entries using case-sensitive ordinal keys. Its getter-only `Document` and `Overrides` properties expose that configuration; nested override objects remain shared with the caller. `RenderMarkdown()` copies document data and applies overrides, replacing same-named values (including null) and adding new keys without modifying document data.

`string RenderMarkdown()` traverses template sections in order, preserving literal text, omitting comments, and evaluating expressions against the merged data. Results are formatted with invariant culture, with null emitted as empty text. Expression failures are reported as source-located `RDocRenderException` instances. Conditionals and loops scan for their matching boundaries. Loop bindings cannot collide with visible variables and leave scope when the loop ends; enumerators are disposed. Empty templates return an empty string. INCLUDE renders the resolved child using its own data and explicitly mapped overrides; circular INCLUDE references are rejected.

`RenderHTML(templateDirectory, template, assetBasePath)` first calls `RenderMarkdown()`, then parses the resulting text as Markdown and renders it as a complete HTML page. A null template directory selects the kit embedded in Core; an explicit directory supplies per-file overrides of that kit. The page template defaults to `page.html`, and the asset prefix defaults to an empty string. The CLI and project select HTML only for a case-insensitive `.html` output extension; other destinations receive raw text. The CLI's single-file `render` command writes output without replacing an existing destination. The `build` command applies project overrides and replaces declared destinations; it may leave completed outputs in place after a failure.

The CLI optionally normalizes line endings after rendering and before writing each output document, including literal code blocks. Without the option, existing renderer output is preserved. The conversion does not affect assets, source files, or templates.

Counted `FOR` loops have no maximum iteration limit.

## Markdown Parsing

`RDocs.Core.Parsing.Markdown.MarkdownParser.Parse(string)` parses independently into an RDocs-owned, read-only `MarkdownDocument` containing `MarkdownNode` blocks and nested inline nodes. `Kind` identifies the syntax; `Value`, `Info`, `Level`, and `IsChecked` expose the applicable content and metadata. Table cells carry their alignment in `Info`, and the first table row is the header. `Span` is a half-open character range with a zero-based offset and length and one-based line and column, measured in UTF-16 code units in the original source. Container spans can include original quote or list prefixes. Each parse has independent state and the parser can be reused concurrently. There is no Markdown parsing package, and Markdown parsing is separate from RDoc template evaluation. Both CLI commands use it when an output is HTML.

See [core Markdown syntax](markdown-syntax.md) for the supported subset and its limits, and [RDocs extensions](markdown-extensions.md) for procedure syntax, diagnostics, and behavior.

Registered extension directives use stack-based container parsing. A `MarkdownExtensionContainerNode` exposes its name and opening and closing spans; `MarkdownProcedureNode` specializes it while retaining the existing procedure kind and children. Malformed containers produce diagnostics and parsing resumes at a later root directive. Unregistered directives remain ordinary Markdown.

## Markdown HTML Rendering

`RDocs.Core.Rendering.HTML.MarkdownNodeRenderer.Render(node)` renders one `MarkdownNode` and its descendants as an HTML fragment. Its constructor requires a template directory, which must exist and be valid and accessible. Each render reads and validates the named files needed for those nodes. A present override is used; an absent file falls back to the matching embedded component. An unreadable or malformed needed override fails instead of falling back. Unused files are ignored. The same renderer can be reused concurrently and observes later file changes. Changes during a render can affect later reads within that render. For example:

```csharp
var document = new MarkdownParser().Parse("# Hello\n\nA **fragment**.");
var nodes = new MarkdownNodeRenderer(templateDirectory);
string fragment = nodes.Render(document.Blocks[0]);
string page = new MarkdownRenderer(document, templateDirectory).Render();
```

`MarkdownRenderer` owns one parsed document and composes its blocks through a node renderer into a complete HTML page. The example default shell is `src/RDocs.Core/Rendering/HTML/Templates/page.html`; it is a page template, not a node component. It supplies the HTML doctype, `lang="en"`, UTF-8 charset, viewport, title, main content, optional navigation and contents slots, and links to `{{assetBasePath}}style.css` and `{{assetBasePath}}rdocs.js`. An assets-enabled project computes the relative URL prefix for each output page, encoding directory names as URL segments. Standalone rendering and projects without assets use an empty prefix. The renderer does not publish files. The single-file CLI publishes both assets beside the HTML only when using the embedded page, skipping each existing file; project builds copy explicitly declared assets. `init` separates HTML components into `html-templates` and CSS and JavaScript into root `assets`, configuring the latter for copying. An explicit constructor title (including an empty string) takes precedence; otherwise the first heading in document order is flattened to plain text and trimmed. With no heading or an empty first heading, the title is `Untitled`. Footnotes and emoji are not resolved by the page renderer.

An extension component registry dispatches named extension nodes to their HTML component renderers. Procedure titles, steps, and controls each use overridable templates; the external script uses stable `data-rdoc-*` attributes rather than embedding JavaScript in markup.

The optional `pageTemplateFilename` selects a trusted UTF-8 page file, defaulting to `page.html`. Each `Render()` reads and validates the selected file. See [HTML customization](html-customization.md) for page and component placeholders, override rules, styles, and script setup.

Generated step IDs are unique against explicit and TOC-generated heading IDs within a page, but can change after edits; separately rendered fragments need independent ID coordination.

Rendering escapes source text, code and attributes, including raw HTML. Destinations with whitespace, control characters, or backslashes are rejected; relative and protocol-relative URLs are accepted, as are HTTP and HTTPS URLs, and `mailto:` links (not images). Other explicit schemes are rejected and the corresponding `href` or `src` is omitted. This policy does not validate remote content. Image alternative text is flattened from inline nodes. The first table row is the header and cell alignment uses `align`; body cell counts are not normalized. Explicit heading IDs are retained; project HTML outputs with a table of contents additionally generate IDs for included headings and reject duplicate explicit IDs. Fence info becomes a `language-` class without interpreting a language registry. Footnote references and definitions remain labeled but unlinked, with no lookup, duplicate checking, numbering, or global resolution. Emoji shortcodes remain literal. No link titles or metadata absent from the parser are inferred.
