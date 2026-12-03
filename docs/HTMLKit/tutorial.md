# Build a site with HTMLKit

This walkthrough creates a two-page, offline field guide. Each `stage-N.rdoc`
is a complete source file you can place in your project and run. The
screenshots are of pages generated from these sources.

## Set up a project

Obtain the published RDocs files as described in [distribution](../distribution.md)
and install the corresponding .NET runtime. Place them and the checked-in
tutorial sources in a project folder with this layout:

```text
field-guide-project/
  RDocs.dll and the other published application files
  templates/HTMLKit/    (all published kit .rdoc files)
  docs/HTMLKit/
    stage-1.rdoc
    stage-2.rdoc
    stage-3.rdoc
    stage-4.rdoc
    guide.rdoc
    site.yaml
```

The examples' `../../templates/HTMLKit/...` includes work unchanged in this
layout, including the optional `procedure.rdoc` in `guide.rdoc`. Includes
resolve relative to each `.rdoc` file. Run the following commands from
`field-guide-project`; generated HTML is self-contained and works offline.

## 1. Start with one composable page

Generate [stage 1](stage-1.rdoc):

```shell
dotnet RDocs.dll docs/HTMLKit/stage-1.rdoc
```

The page uses `page_start`, `title_block`, `section`, and `page_end`. The
starter bundle provides the inline styles and all core components; there is no
special one-page `page` component.

![First field guide page](stage-1.png)

## 2. Add a note and code block

The next version adds a labeled [note](README.md#core-templates) and an escaped
code block:

```shell
dotnet RDocs.dll docs/HTMLKit/stage-2.rdoc
```

Every component gets one import, with `WITH` selecting the header values and
`AS` renaming them when needed.

![Field guide with a note and code block](stage-2.png)

## 3. Use data-driven lists, navigation, and tables

Stage 3 uses a single `navigation` import, one complete import per list, and a
single `table` import:

```shell
dotnet RDocs.dll docs/HTMLKit/stage-3.rdoc
```

The Overview link points to the stock section's explicit `section_id`. List
items, navigation links, table columns, and table rows are sequences in
the header. Each table row contains a row-header value and a `cells` sequence
whose length is one fewer than `columns`. See the [component reference](README.md#lists-navigation-and-tables)
for the exact schemas and limitations.

![Field guide with navigation, lists, and a data-driven table](stage-3.png)

## 4. Build a multi-page site

The final home page and the inspection guide share a hierarchical sidebar.
`site.yaml` maps `stage-4.rdoc` to `index.html` and `guide.rdoc` to
`guide.html`. Build both pages:

```shell
dotnet RDocs.dll build docs/HTMLKit/site.yaml
```

Open `docs/HTMLKit/index.html`. The sidebar links to both pages and expands
subpage groups with keyboard-operable native disclosure controls. Links are
relative to the generated HTML output, and both outputs share the same
directory in this manifest. The layout uses CSS `:has()` and requires a
supporting browser.

![Final field guide home page with hierarchical sidebar](stage-4.png)

![Field guide at a narrow viewport with the sidebar collapsed](stage-4-mobile.png)

The inspection page demonstrates the optional interactive procedure. It is
explicitly included in `guide.rdoc`, because `starter.rdoc` no longer includes
it. Try **Next**, check the acknowledgment, then verify `READY`. For the last
step, create a UTF-8 text file containing `STATUS=READY` and select it.
Verification requires JavaScript and Web Workers, stays local to the browser,
and does not prove safety or authenticity.

![Inspection guide with the optional procedure and sidebar](guide.png)

HTML interpolation is escaped, but literal body markup and URLs are trusted
input. Use safe URLs and verify links after changing output locations. See the
[HTMLKit reference](README.md) for all components and the
[format reference](../format.md) for syntax.
