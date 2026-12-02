# HTMLKit starter inventory

HTMLKit is an optional set of reusable templates for self-contained HTML
documents. The parser, template resolver, and renderer support the syntax
used by these files.

| Template | Purpose | Variables |
| --- | --- | --- |
| `starter.html` | Bundle of the definitions below, including their dependencies | See individual definitions |
| `page.html` | Complete page with a title block and one text section | `title`, `summary`, `heading`, `text` |
| `page_start.html` | Document head and opening main element for a composed page | `title` |
| `page_end.html` | Closing main element and document | None |
| `styles.html` | Inline styles used by both page shells | None |
| `title_block.html` | Page heading and introductory text | `title`, `summary` |
| `section.html` | Text section with a second-level heading | `heading`, `text` |
| `note.html` | Labeled, complementary note | `label`, `text` |
| `code_block.html` | Labeled, preformatted text or code | `label`, `code` |
| `link.html` | `link` inline link | `href`, `text` |
| `list.html` | `unordered_list_start/end`, `ordered_list_start/end`, `list_item` | `list_item`: `text` |
| `navigation.html` | `navigation_start/end` around a list of links | `navigation_start`: `label` |
| `table.html` | `table_start/end`, `table_row_start/end`, `table_column_header`, `table_row_header`, `table_cell` | `table_start`: `caption`; headers and cells: `text` |

`page.html` imports `styles`, `title_block`, and `section`; `page_start.html`
imports `styles`. Include those dependencies alongside the templates you use.
Each file declares a template with `{% DEFINE name %}...{% ENDDEFINE %}`;
imports use that case-sensitive declared name, not the file name. An included
file may contain multiple definitions. The files contain no external
stylesheets, scripts, fonts, or other assets.

`starter.html` contains all definitions in the table; it loads the full
kit even when only one component is used. It is an alternative to including
those individual files, not an additional dependency: including the bundle
and any of those files together causes a duplicate-definition error. Custom
templates with distinct names can still be included alongside the bundle.
When changing a component, update its matching definition in the bundle too.

## Use

Copy the kit into your project or reference its files with paths relative to
the `.rdoc` file that declares them. For example, with this kit at
`templates/HTMLKit` relative to the document:

```text
%INCLUDE:
  - templates/HTMLKit/starter.html
title: Getting started
summary: A short introduction.
heading: Overview
text: The first section.
---
{% IMPORT page %}
```

For a page with multiple components, the same bundle supports repeated
sections. This complete document uses aliases to supply different values:

```text
%INCLUDE:
  - templates/HTMLKit/starter.html
title: Getting started
summary: A short introduction.
first_heading: Overview
first_text: The first section.
second_heading: Next steps
second_text: The second section.
note_label: Note
note_text: A useful reminder.
code_label: Command
code: rdocs index.rdoc
---
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT section WITH first_heading AS heading, first_text AS text %}
{% IMPORT note WITH note_label AS label, note_text AS text %}
{% IMPORT section WITH second_heading AS heading, second_text AS text %}
{% IMPORT code_block WITH code_label AS label, code %}
{% IMPORT page_end %}
```

To load only selected components, omit `starter.html` and include the
individual files and their dependencies listed above instead. The second
example composes a complete page from the opening/closing shell and components.
Include paths are relative to the declaring
`.rdoc` file; absolute paths are rejected. Imports without `WITH` receive the
full context, while `WITH` passes the listed values and `AS` renames one.
Variable names are case-sensitive. Interpolation is HTML-escaped, so component
values are text, not raw HTML. Template comments use `{# ... #}` and are
removed. A composed page should have one title block and use sections in a
logical heading order.

## Links, lists, tables, and navigation

[The authoring example](../../examples/authoring.rdoc) is a complete page
using the starter bundle. Run it from the repository root with
`dotnet run --project src/RDocs -- examples/authoring.rdoc -o authoring.html`.
The opening and closing components are paired explicitly: place list items
inside a list, table cells inside rows, and rows inside a table. Navigation
opens a labeled `nav` and an unordered list; write trusted `<li>` wrappers
around imported links as in the example. `list_item` accepts text, not nested
markup. Use literal trusted HTML for more complex items, tables, or inline
prose, with imports where escaped metadata is needed.

The link, list, navigation, and table files have no template dependencies.
To reproduce the complete example without the bundle, include
`page_start.html`, `styles.html`, `page_end.html`, `title_block.html`, `link.html`, `navigation.html`,
`list.html`, and `table.html`; `page_start` requires `styles`. Do not include
the bundle alongside any of these files.

Use descriptive link text, a meaningful distinct navigation label, a caption
that describes each table, and logical heading levels. Column and row headers
use `scope="col"` and `scope="row"`; complex tables may need custom HTML and
additional accessibility markup. The kit does not validate HTML nesting,
URLs, or link destinations. HTML escaping prevents attribute breakout but
does **not** make an unsafe URL scheme safe: supply trusted, appropriate URLs
(for example relative paths, fragments, or HTTPS), not `javascript:` URLs.
Verify relative links against the output page's location.

Interpolated metadata is always escaped, including in links and cells; it
cannot insert HTML. Literal markup in the body and templates is emitted as
authored, so use it only from trusted sources. There is no raw-interpolation
switch. The header remains a limited YAML-style subset, not full YAML; see
the [format notes](../../docs/format.md).
