# HTMLKit starter inventory

HTMLKit is an optional set of reusable templates for self-contained HTML
documents. The parser, template resolver, and renderer support the syntax
used by these files.

Follow the [step-by-step site tutorial](../../examples/tutorial/README.md)
to build a multi-page site with the kit.

| Template | Purpose | Variables |
| --- | --- | --- |
| `starter.rdoc` | Bundle of the definitions below, including their dependencies | See individual definitions |
| `page.rdoc` | Complete page with a title block and one text section | `title`, `summary`, `heading`, `text` |
| `page_start.rdoc` | Document head and opening main element for a composed page | `title` |
| `page_end.rdoc` | Closing main element and document | None |
| `styles.rdoc` | Inline styles used by both page shells | None |
| `title_block.rdoc` | Page heading and introductory text | `title`, `summary` |
| `section.rdoc` | Text section with a second-level heading | `heading`, `text` |
| `note.rdoc` | Labeled, complementary note | `label`, `text` |
| `procedure.rdoc` | Ordered instructions, acknowledgment and local verification | `procedure_title`, `steps` |
| `code_block.rdoc` | Labeled, preformatted text or code | `label`, `code` |
| `link.rdoc` | `link` inline link | `href`, `text` |
| `list.rdoc` | List wrappers, `list_item`, `unordered_list`, and `rating_scale` | `list_item`: `text`; `unordered_list`: `items`; `rating_scale`: `label` |
| `navigation.rdoc` | `navigation_start/end` and a collapsible hierarchical `sidebar` | `navigation_start`: `label`; `sidebar`: `label`, `pages` |
| `table.rdoc` | `table_start/end`, `table_row_start/end`, `table_column_header`, `table_row_header`, `table_cell` | `table_start`: `caption`; headers and cells: `text` |

`page.rdoc` imports `styles`, `title_block`, and `section`; `page_start.rdoc`
imports `styles`. Include those dependencies alongside the templates you use.
Each file declares a template with `{% DEFINE name %}...{% ENDDEFINE %}`;
imports use that case-sensitive declared name, not the file name. An included
file may contain multiple definitions. The files contain no external
stylesheets, scripts, fonts, or other assets.
For example, `page_end.rdoc` has an empty header and declares no variables.
The [authoring example](../../examples/authoring.rdoc) also includes a
headerless [HTML template](../../examples/footer.html), demonstrating that
`.html` definitions can coexist with `.rdoc` templates.

`starter.rdoc` includes the component documents; it loads the full
kit even when only one component is used. It is an alternative to including
those individual files, not an additional dependency: including the bundle
and any of those files together causes a duplicate-definition error. Custom
templates with distinct names can still be included alongside the bundle.

## Use

Copy the kit into your project or reference its files with paths relative to
the `.rdoc` file that declares them. For example, with this kit at
`templates/HTMLKit` relative to the document:

```text
%INCLUDE:
  - templates/HTMLKit/starter.rdoc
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
  - templates/HTMLKit/starter.rdoc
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

To load only selected components, omit `starter.rdoc` and include the
individual files and their dependencies listed above instead. The second
example composes a complete page from the opening/closing shell and components.
Include paths are relative to the declaring
`.rdoc` file; absolute paths are rejected. Imports without `WITH` receive the
full context, while `WITH` passes the listed values and `AS` renames one.
Included documents may declare header defaults; caller values override them.
Variable names are case-sensitive. Interpolation is HTML-escaped, so component
values are text, not raw HTML. Template comments use `{# ... #}` and are
removed. A composed page should have one title block and use sections in a
logical heading order.

## Links, lists, tables, and navigation

`unordered_list` uses `IF` and `FOREACH` to render a sequence of escaped
`items`, or a "No items." paragraph when it is missing or empty. `rating_scale`
uses `FOR` to display an ordered five-point scale with an accessible `label`;
it is a static reference, not an interactive rating control. Both definitions
are available in `list.rdoc` and the starter bundle. The
[control-flow reference](../../docs/format.md#conditional-and-loop-statements)
describes scope, limits and supported syntax.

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
`page_start.rdoc`, `styles.rdoc`, `page_end.rdoc`, `title_block.rdoc`, `link.rdoc`, `navigation.rdoc`,
`list.rdoc`, and `table.rdoc`; `page_start` requires `styles`. Do not include
the bundle alongside any of these files.

### Collapsible sidebar

Import `sidebar` from `navigation.rdoc` (or the starter bundle) inside a page
shell. Its `label` names the navigation landmark and its `pages` sequence
contains objects with a `title`, an `href`, and an optional `children`
sequence using the same structure:

```yaml
nav_label: Documentation
pages:
  - title: Home
    href: index.html
  - title: Guide
    href: guide.html
    children:
      - title: Getting started
        href: guide.html#getting-started
        children:
          - title: Next steps
            href: guide.html#next-steps
```

```text
{% IMPORT sidebar WITH nav_label AS label, pages %}
```

Every page title is a link, including parents; the adjacent disclosure
control expands its children independently. The full-height left pane starts
open and subpage groups start closed. The hamburger control collapses the
pane to a small button; native disclosure controls support keyboard activation
and expose their state without JavaScript. The pane scrolls independently of
the document, and its toggle remains visible as the pane scrolls. On narrow
screens the open pane overlays the document; collapse it to see the content
underneath. The layout uses CSS `:has()` and requires a browser that supports
it. Use a unique label if a page has multiple
navigation landmarks. A directly imported sidebar supports up to 63 page
levels; additional enclosing imports reduce that limit. Exceeding the renderer's
import limit fails the build rather than dropping deeper pages. See the
[format limits](../../docs/format.md#import-arguments).

Links are emitted as supplied and resolve relative to the **output HTML
page**, not the source or manifest. Adjust them for each output directory;
provide trusted URLs as described above. Use the same `pages` data in each
source page, or define a wrapper template with `pages` as its default and
import the sidebar from that wrapper.
The complete [two-page example](../../examples/sidebar/site.yaml) can be
built with `dotnet run --project src/RDocs -- build examples/sidebar/site.yaml`.
It works offline; open `examples/sidebar/index.html`.

![Sidebar with nested pages expanded](screenshots/sidebar-expanded.png)

![Sidebar collapsed](screenshots/sidebar-collapsed.png)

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

## Component reference

The snippets below are document-body imports. Their variables must be defined
in the metadata header; see the complete, runnable
[showcase](showcase.rdoc) for the values used in the screenshots. Generate it
from the repository root with:

```shell
dotnet run --project src/RDocs -- templates/HTMLKit/showcase.rdoc -o showcase.html
```

The screenshots show the generated showcase rendered in a browser with the
kit's inline CSS. Both the showcase and the
[repository example](../../examples/example.rdoc) work offline after
generation.

### Starter bundle and page shells

Include `starter.rdoc` to use every definition, or include only the individual
files and their dependencies. `page` produces a complete document containing
one title block and one section:

```text
{% IMPORT page WITH title, summary, heading, text %}
```

For a custom composition, use `page_start` and `page_end` as a pair, with
components or trusted literal markup between them:

```text
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT section WITH heading, text %}
{% IMPORT page_end %}
```

Both shells import `styles`, which emits the inline stylesheet in the document
head. Include `styles.rdoc` with an individual shell, or import `styles`
inside the `<head>` of a custom HTML shell. Its rules style ordinary links,
buttons, text and file inputs, lists, navigation and tables as well as
`rdoc-*` components. Shared colors, spacing and focus treatments keep the
components consistent. Buttons use a logo-inspired dark blue, larger rounded
targets, and distinct hover, keyboard-focus and disabled states; adjust the
stylesheet if your custom markup needs different styling. The screenshot
shows the composed shell, not the shorter `page` preset.

![A composed HTMLKit page with the inline stylesheet](screenshots/page.png)

### Title block

`title_block` emits the page's main heading and introduction. Use one per
page, inside the page shell.

```text
{% IMPORT title_block WITH title, summary %}
```

![Title block with heading and introduction](screenshots/title.png)

### Section

`section` renders a second-level heading and text. Repeat it with aliases for
multiple sections.

```text
{% IMPORT section WITH heading, text %}
```

![Section with heading and text](screenshots/section.png)

### Note

`note` renders a labeled complementary aside. Provide a useful, concise
`label`; it is also the aside's accessible name.

```text
{% IMPORT note WITH note_label AS label, note_text AS text %}
```

![Labeled note](screenshots/note.png)

### Engineering procedure

`procedure` takes `procedure_title` and a nonempty `steps` array of flat
objects. Every object needs `type` and `text`. Types are `text` (instruction),
`check` (a user-marked acknowledgment, not a verification), `input` (entered
text), and `file` (a locally selected UTF-8 text file). The latter two require
a nonempty `pattern` using JavaScript regular expression syntax. Matching uses
`RegExp.test`, so use `^` and `$` when the entire value must match. Unknown
types, missing or invalid patterns, failed reads, invalid UTF-8, and inputs
over 1 MiB are reported as errors. Verification times out after one second.
For `input` and `file`, the optional nonempty `fail-pattern` is a second
JavaScript regex: if it matches, the step fails even when `pattern` matches.
If it does not match, `pattern` must still match for the step to pass. Invalid
or empty `fail-pattern` values are errors, even if `pattern` would not match.

Only one step is shown at a time. Use **Next** to advance: instructions can
advance immediately, acknowledgment steps require the checkbox, and input and
file steps require a successful **Verify**. Changing an input clears its
verification. The final **Next** shows a completion message; there is no
backward navigation or saved progress. JavaScript is required for progression.

The [complete example](procedure-example.rdoc) can be generated with
`dotnet run --project src/RDocs --framework net10.0 -- templates/HTMLKit/procedure-example.rdoc -o procedure.html`.
It works offline; files and values stay in the browser, and results are not
stored. JavaScript is required, and verification reports an error if browser
Web Workers cannot run. Patterns are trusted
author input and may be computationally expensive; the timeout is a mitigation,
not a guarantee. A regex match checks only the entered text, not the accuracy
of a measurement, the authenticity of a file, or engineering/personnel safety.
Use appropriate independent procedures and review acceptance criteria.

```text
%INCLUDE:
  - templates/HTMLKit/starter.rdoc
title: Example procedure
summary: An illustrative local checklist.
procedure_title: Inspect the instrument
steps:
  - type: text
    text: Read the instrument instructions before starting.
  - type: check
    text: Record that the setup has been inspected.
  - type: input
    text: Enter the displayed status.
    pattern: ^READY$
    fail-pattern: FAULT
  - type: file
    text: Select a UTF-8 report containing the expected status.
    pattern: ^STATUS=READY[\r\n]*$
    fail-pattern: FAULT
---
{% IMPORT page_start WITH title %}
{% IMPORT title_block WITH title, summary %}
{% IMPORT procedure WITH procedure_title, steps %}
{% IMPORT page_end %}
```

**Text instruction**

![Text instruction with a Next button, step 1 of 4](screenshots/procedure.png)

**Acknowledgment**

![Acknowledgment step with a checked completion box and Next button, step 2 of 4](screenshots/procedure-check.png)

**Entered-value verification**

![Entered value READY with a passing pattern match and Next button, step 3 of 4](screenshots/procedure-input.png)

**Local text-file verification**

![Selected ready.txt file with a passing pattern match and Next button, step 4 of 4](screenshots/procedure-file.png)

### Code block

`code_block` renders escaped code in a horizontally scrollable preformatted
block, with a visible label.

```text
{% IMPORT code_block WITH code_label AS label, command AS code %}
```

![Labeled code block](screenshots/code.png)

### Link

`link` emits an anchor. Supply descriptive `text` and a trusted `href`, as
HTML escaping does not validate URL schemes.

```text
{% IMPORT link WITH link_href AS href, link_text AS text %}
```

![Link inside the styled navigation](screenshots/navigation-link.png)

### Navigation

`navigation_start` and `navigation_end` enclose a labeled navigation list.
Use literal list-item wrappers around link imports:

```text
{% IMPORT navigation_start WITH nav_label AS label %}
<li>{% IMPORT link WITH link_href AS href, link_text AS text %}</li>
{% IMPORT navigation_end %}
```

![Labeled navigation with a link](screenshots/navigation-link.png)

### Lists

Use the matching unordered or ordered start/end pair around `list_item`
imports. Each item's `text` is escaped.

```text
{% IMPORT unordered_list_start %}
{% IMPORT list_item WITH first_item AS text %}
{% IMPORT unordered_list_end %}
{% IMPORT ordered_list_start %}
{% IMPORT list_item WITH second_item AS text %}
{% IMPORT ordered_list_end %}
```

For a complete sequence-driven list or a five-point reference scale:

```text
{% IMPORT unordered_list WITH items %}
{% IMPORT rating_scale WITH label %}
```

![Unordered and ordered lists](screenshots/lists.png)

### Table

`table_start` and `table_end` surround rows; each row uses
`table_row_start` and `table_row_end`. Use column and row headers to identify
the data cells, and provide a descriptive caption.

```text
{% IMPORT table_start WITH caption %}
{% IMPORT table_row_start %}
{% IMPORT table_column_header WITH column_one AS text %}
{% IMPORT table_column_header WITH column_two AS text %}
{% IMPORT table_row_end %}
{% IMPORT table_row_start %}
{% IMPORT table_row_header WITH row_label AS text %}
{% IMPORT table_cell WITH cell_text AS text %}
{% IMPORT table_row_end %}
{% IMPORT table_end %}
```

![Captioned table with column and row headers](screenshots/table.png)
