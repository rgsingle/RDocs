# Default HTML styling example

The supplied default HTML page links to `style.css` and `rdocs.js`, delivered alongside the canonical HTML templates. This example uses a fresh project initialized by the CLI and a representative RDoc document at two output depths. It does not bundle the assets or duplicate HTML templates.

## Build the example

After [building the CLI and setting `PATH`](../../../README.md#quick-start), run these commands from the repository root in Command Prompt. Use a new `styling-example` directory (or an existing empty one):

```console
RDocs.exe init styling-example
copy /y docs\examples\styling\content\showcase.rdoc styling-example\content\showcase.rdoc
copy /y docs\examples\styling\project.yaml styling-example\project.yaml
RDocs.exe build styling-example\project.yaml
```

`init` creates `styling-example\assets\style.css`, `styling-example\assets\rdocs.js`, and `styling-example\html-templates` from the built-in kit. The copy commands add the document and replace the newly generated project configuration with this example's two-page configuration. Do not build the checked-in YAML directly without first providing those generated directories.

Open `styling-example\output\styling-sample.html` and `styling-example\output\guide\styling-sample.html` in a browser. Repeat only the build command to rebuild; `init` rejects a nonempty directory.

The project copies both generated assets to `output/assets`. The default shell's `{{assetBasePath}}` placeholder produces `assets/style.css` for the root page and `../assets/style.css` for the nested page, with the same prefixes for `rdocs.js`. Edit `styling-example\assets\style.css` to customize styling or `styling-example\html-templates` to customize HTML components. Project builds do not generate implicit assets. Custom shells may still opt into inline CSS with `{{style}}`.

The stylesheet uses a system font stack, a restrained light palette, a comfortable text measure, and responsive spacing. The local script enables procedure navigation; there are no external fonts or CDNs. The preview covers headings, links, inline formatting, a task list with a nested item, a table with left, center, and right alignment, a fenced code block, a procedure, and a blockquote. Procedure steps remain visible without JavaScript; with the script enabled, Next moves focus to the following step.

## Rendered components

![Rendered headings, inline formatting, checklist, and table](../../assets/html-components-overview.png)

The styling example's headings, lists, and table.

![Rendered code block, procedure steps, and blockquote](../../assets/html-components-procedure.png)

The same page's code, procedure, and blockquote.

Footnote references and definitions are styled as currently emitted; they are not converted into navigation links. Project navigation and per-page contents are optional; see [project configuration](../../project-configuration.md#site-navigation-and-page-contents).

See [HTML customization](../../html-customization.md) for template placeholders, procedure classes, and script setup.
