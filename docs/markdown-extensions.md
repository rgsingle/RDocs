# RDocs Markdown extensions

RDocs recognizes the following extension when converting evaluated Markdown to HTML. See [core Markdown syntax](markdown-syntax.md) for the supported subset and [template syntax](markdown-template.md) for evaluation before Markdown parsing.

## Procedures

For HTML output, an RDocs procedure uses explicit `:::` lines:

````markdown
:::procedure Create a project
:::step Initialize
Run `RDocs.exe init Example`.

```console
RDocs.exe init Example
```
:::endstep
:::step Build
Run the build and inspect the output.
:::endstep
:::endprocedure
````

Procedure and step titles are optional. A procedure must contain at least one step, and each step must have a title or nonblank body. Steps may contain the supported Markdown subset. Each marker occupies its own line, with at most three leading spaces. Code-fenced and escaped markers, for example `\:::procedure`, are literal. A procedure may appear in a blockquote or list item subject to the parser's existing container restrictions; nested procedures are not supported. Malformed procedures report an error at the opening line of the **evaluated Markdown** when rendering HTML. The standalone parser exposes diagnostics and retains the malformed text.

All steps remain visible. With the global `rdocs.js` asset available and JavaScript enabled, each step except the last has a Next button that moves focus and scrolls to the following step, respecting reduced-motion preferences. Next does not modify the URL or browser history. Without the script, including when a content security policy blocks it, the controls stay hidden and all steps can still be read and scrolled normally. See [HTML customization](html-customization.md) for script, style, and component setup. Generated step IDs can be linked but may change when the document changes. RDocs does not record progress or verify results.

Raw Markdown output retains the evaluated `:::` lines unchanged; other Markdown renderers may display or interpret them differently. RDoc template expressions are evaluated before Markdown parsing, including inside code fences.
