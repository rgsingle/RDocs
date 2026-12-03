# HTMLKit

HTMLKit is an optional set of reusable templates for self-contained HTML
documents. Start with one include of `starter.rdoc`, frame the body with
`page_start` and `page_end`, then import one template for each logical content
element. The core bundle uses no external assets.

Follow the [tutorial](tutorial.md) to create a two-page site. For the complete
component gallery, see [showcase.rdoc](showcase.rdoc).

## Core templates

All component files are direct children of `templates/HTMLKit`. `starter.rdoc`
includes the entire core bundle, including `styles.rdoc` and the internal
`_sidebar_nodes` helper. Do not include the bundle together with any of its
individual component files; duplicate definitions fail. `styles` and
`_sidebar_nodes` are implementation details, not user-facing imports.

| Definition | Inputs | Purpose |
| --- | --- | --- |
| `page_start` | `title` | Opens the HTML document and main element, and imports `styles`. |
| `page_end` | — | Closes the main element and document. |
| `title_block` | `title`, `summary` | Main heading and introduction. |
| `section` | `heading`, `text`, optional `id` | Second-level heading and paragraph, optionally a fragment target. |
| `note` | `label`, `text` | Labeled complementary aside. |
| `code_block` | `label`, `code` | Labeled, escaped preformatted text. |
| `link` | `href`, `text` | One inline link. |
| `unordered_list` | `items` | One complete unordered list from a scalar sequence. |
| `ordered_list` | `items` | One complete ordered list from a scalar sequence. |
| `navigation` | `label`, `links` | One labeled navigation landmark with a sequence of links. |
| `sidebar` | `label`, `pages` | Hierarchical site navigation with native disclosure controls. |
| `table` | `caption`, `columns`, `rows` | A complete captioned table with column and row headers. |

`starter.rdoc` deliberately does not include `procedure.rdoc`. The optional
interactive `procedure` component remains at `templates/HTMLKit/procedure.rdoc`;
include it explicitly alongside the starter only in documents that use it.
See [Optional procedure](#optional-procedure).

## Compose a page

The checked-in documentation examples live under `docs/HTMLKit`, so their
include paths point back to the repository's template directory:

```text
%INCLUDE:
  - ../../templates/HTMLKit/starter.rdoc
title: Getting started
summary: A short introduction.
heading: Overview
text: The first section.
---
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT section WITH heading, text %}
{% IMPORT page_end %}
```

Includes resolve relative to the file that declares them, not the current
working directory. The [tutorial](tutorial.md) shows a project layout that
keeps the examples' include paths valid without rewriting them.
The shell pair is intentional: it frames arbitrary authored content because
the current template language has no content-slot mechanism.

Each included document may declare defaults; caller values override them.
Variable and definition names are case-sensitive. `WITH source AS alias`
selects and renames a value; imports without `WITH` receive the full context.
Interpolated metadata is HTML-escaped and is text, not raw HTML. Literal
markup in document bodies and templates is trusted input.

## Lists, navigation, and tables

Lists use one import per complete list. Header sequences must be nonempty and
contain scalar strings:

```text
tasks:
  - Read the guide
  - Inspect the instrument
---
{% IMPORT ordered_list WITH tasks AS items %}
```

When `items` is missing or empty and is not explicitly selected with a missing
`WITH` argument, both list definitions emit `No items.`. Explicitly selecting
a missing required value still fails.

Flat navigation also uses a single import. Its `links` sequence contains
objects with scalar `title` and `href` fields:

```text
nav_label: On this page
section_id: overview
heading: Overview
text: Start here.
nav_links:
  - title: Overview
    href: "#overview"
---
{% IMPORT navigation WITH nav_label AS label, nav_links AS links %}
{% IMPORT section WITH heading, text, section_id AS id %}
```

Give each navigation landmark a distinct, meaningful label and use descriptive
link titles. `href` values are trusted and resolve relative to the generated
HTML, not the source file. The section's optional `id` is HTML-escaped; when
omitted or empty, no `id` attribute is emitted. Choose a unique, nonempty ID
without whitespace and use the matching fragment in the link. Include `id` in
the `WITH` list only when the source value is present; explicitly selecting
a missing value is an error. IDs are not generated or validated.

A table is one import with a caption, at least two column headings, and rows.
Each row has a scalar `header` and a `cells` sequence containing exactly one
fewer value than the column headings. Use `- ""` for an intentionally empty
cell. The first column is the row-header column:

```text
status_caption: Sample status meanings
status_columns:
  - Status
  - Meaning
status_rows:
  - header: READY
    cells:
      - Ready for inspection
  - header: WAIT
    cells:
      - Awaiting inspection
---
{% IMPORT table WITH status_caption AS caption, status_columns AS columns, status_rows AS rows %}
```

The output includes a `caption`, column headers with `scope="col"` and row
headers with `scope="row"`. Current rendering does not validate column count,
cell types, nonempty values, or accessibility; author to the schema above.
Ragged rows are rendered as supplied, not padded or truncated. For complex
spans, multi-level headers, or tables without row headers, use trusted HTML or
a custom template rather than forcing the simple table schema.

## Hierarchical sidebar

Import `sidebar` once inside a page shell. Its `pages` sequence contains
objects with scalar `title` and `href` fields and optional `children` sequences
of the same shape:

```text
sidebar_label: Field guide pages
pages:
  - title: Home
    href: index.html
  - title: Inspection
    href: guide.html
    children:
      - title: Procedure
        href: guide.html#procedure
---
{% IMPORT sidebar WITH sidebar_label AS label, pages %}
```

Links are relative to the generated HTML output location. The sidebar uses
native `<details>` disclosure controls, so expansion works by keyboard without
JavaScript. Its responsive layout uses CSS `:has()` and therefore requires a
browser that supports that selector. A direct sidebar import supports up to 63
page levels; enclosing imports reduce that limit. The recursive
`_sidebar_nodes` definition is reserved for kit implementation and should not
be imported directly.

The [repository sidebar example](../../examples/sidebar/site.yaml) builds
offline with `dotnet run --project src/RDocs --framework net10.0 -- build examples/sidebar/site.yaml`.
It writes `index.html` and `guide.html` next to the manifest.

## Optional procedure

The specialized `procedure` template is not part of `starter.rdoc`. A document
using it must explicitly include both files (once each):

```text
%INCLUDE:
  - ../../templates/HTMLKit/starter.rdoc
  - ../../templates/HTMLKit/procedure.rdoc
```

`procedure` takes `procedure_title` and a nonempty `steps` sequence. Each step
is a flat object with `type` and `text`. Supported types are `text`
(instruction), `check` (acknowledgment only), `input` (entered text), and `file`
(a local UTF-8 text file). The `input` and `file` steps require a nonempty
JavaScript regular-expression `pattern`; use `^` and `$` for a full-value
match. Their optional `fail-pattern` is a second expression that fails a
matching value. Invalid patterns, failed reads, invalid UTF-8, and inputs over
1 MiB are reported as errors. Verification times out after one second.

The component requires JavaScript and browser Web Workers. Checks stay local
to the browser and do not prove safety, authorization, measurement accuracy,
or file authenticity. Regex patterns are trusted author input; a timeout is a
mitigation, not a guarantee. Keep real procedures independently reviewed.
Generate the [procedure example](procedure-example.rdoc) from the repository
root with:

```shell
dotnet run --project src/RDocs --framework net10.0 -- docs/HTMLKit/procedure-example.rdoc -o procedure.html
```

## Breaking changes

This simplified kit intentionally breaks documents written for the former
component API. There is no compatibility shim or automatic migration.

| Old API | Replacement |
| --- | --- |
| `page` | Use `page_start`, `title_block`, `section`, and `page_end` as needed. |
| List start/end wrappers and `list_item` | One `unordered_list` or `ordered_list` import with `items`. |
| `navigation_start` / `navigation_end` and imported links | One `navigation` import with `label` and `links`. |
| Table start/end, row, header, and cell imports | One `table` import with `caption`, `columns`, and `rows`. |
| `rating_scale` | Supply an explicit list or trusted custom HTML. |
| Direct `sidebar_nodes` import | Use `sidebar`; `_sidebar_nodes` is an implementation helper. |
| Procedure assumed to be in the starter | Explicitly include `templates/HTMLKit/procedure.rdoc` alongside the starter. |

Complex table layouts require custom HTML or templates. Interpolation escapes
HTML syntax but does not validate URLs or make a URL scheme safe. Provide
trusted, appropriate URLs such as relative paths, fragments, or HTTPS, never
untrusted `javascript:` values. See the [format notes](../format.md) for the
supported header and template syntax.

## Gallery

The showcase is a runnable checked-in document with repository-relative
includes. Generate it from the repository root with:

```shell
dotnet run --project src/RDocs --framework net10.0 -- docs/HTMLKit/showcase.rdoc -o showcase.html
```

The images below are generated from the showcase or the examples named in
their captions.

### Page shell and content

![Composed page shell](page.png)

![Title block](title.png)

![Section](section.png)

![Labeled note](note.png)

![Labeled code block](code.png)

### Links, lists, and navigation

![Link and labeled navigation](navigation-link.png)

![Complete unordered and ordered lists](lists.png)

### Table

![Captioned table with column and row headers](table.png)

### Sidebar

![Sidebar with nested pages expanded](sidebar-expanded.png)

![Sidebar collapsed](sidebar-collapsed.png)

### Optional procedure

![Procedure instruction step](procedure.png)

![Procedure acknowledgment step](procedure-check.png)

![Procedure entered-value verification](procedure-input.png)

![Procedure local text-file verification](procedure-file.png)
