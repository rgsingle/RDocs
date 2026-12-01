# HTMLKit starter inventory

HTMLKit is an optional set of reusable templates for self-contained HTML
documents. The Phase 1 parser and template resolver can read these files,
but imports, interpolation, rendering, and HTML generation are not yet
implemented. The examples below describe intended use, not working output.

| Template | Purpose | Variables |
| --- | --- | --- |
| `page.html` | Complete page with a title block and one text section | `title`, `summary`, `heading`, `text` |
| `page_start.html` | Document head and opening main element for a composed page | `title` |
| `page_end.html` | Closing main element and document | None |
| `styles.html` | Inline styles used by both page shells | None |
| `title_block.html` | Page heading and introductory text | `title`, `summary` |
| `section.html` | Text section with a second-level heading | `heading`, `text` |
| `note.html` | Labeled, complementary note | `label`, `text` |
| `code_block.html` | Labeled, preformatted text or code | `label`, `code` |

`page.html` imports `styles`, `title_block`, and `section`; `page_start.html`
imports `styles`. Include those dependencies alongside the templates you use.
Each file declares a template with `{% DEFINE name %}...{% ENDDEFINE %}`;
imports use that case-sensitive declared name, not the file name. An included
file may contain multiple definitions. The files contain no external
stylesheets, scripts, fonts, or other assets.

## Intended use

Copy the kit into your project or reference its files with paths relative to
the `.rdoc` file that declares them. For example, with this kit at
`templates/HTMLKit` relative to the document:

```text
%INCLUDE:
  - templates/HTMLKit/page.html
  - templates/HTMLKit/styles.html
  - templates/HTMLKit/title_block.html
  - templates/HTMLKit/section.html
title: Getting started
summary: A short introduction.
heading: Overview
text: The first section.
---
{% IMPORT page %}
```

For a page with multiple components, include `page_start.html`,
`styles.html`, `page_end.html`, and the desired component files instead of
`page.html`. Import them in document order:

```text
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT section WITH heading, text %}
{% IMPORT note WITH note_label AS label, note_text AS text %}
{% IMPORT code_block WITH code_label AS label, code %}
{% IMPORT page_end %}
```

The second example is a body fragment; its header must declare the included
files and the referenced values. Include paths are relative to the declaring
`.rdoc` file; absolute paths are rejected. Imports without `WITH` are intended
to receive the full context, while `WITH` passes the listed values and `AS`
renames one. Variable names are case-sensitive. Interpolation is intended to
be HTML-escaped, so component values are text, not raw HTML. Template comments
use `{# ... #}` and are intended to be removed. A composed page should have
one title block and use sections in a logical heading order.
