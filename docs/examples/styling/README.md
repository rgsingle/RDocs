# Default HTML styling example

The supplied default HTML page links to `style.css`, a dependency-free stylesheet delivered alongside the canonical HTML templates. This example uses a fresh project initialized by the CLI and a representative RDoc document at two output depths. It does not bundle CSS or duplicate HTML templates.

## Build the example

After [building the CLI and setting `PATH`](../../../README.md#quick-start), run these commands from the repository root in Command Prompt. Use a new `styling-example` directory (or an existing empty one):

```console
RDocs.exe init styling-example
copy /y docs\examples\styling\content\showcase.rdoc styling-example\content\showcase.rdoc
copy /y docs\examples\styling\project.yaml styling-example\project.yaml
RDocs.exe build styling-example\project.yaml
```

`init` creates `styling-example\assets\style.css` and `styling-example\html-templates` from the built-in kit. The copy commands add the document and replace the newly generated project configuration with this example's two-page configuration. Do not build the checked-in YAML directly without first providing those generated directories.

Open `styling-example\output\styling-sample.html` and `styling-example\output\guide\styling-sample.html` in a browser. Repeat only the build command to rebuild; `init` rejects a nonempty directory.

The project copies its generated `assets/style.css` to `output/assets/style.css`. The default shell's `{{assetBasePath}}` placeholder produces `assets/style.css` for the root page and `../assets/style.css` for the nested page. Edit `styling-example\assets\style.css` to customize styling or `styling-example\html-templates` to customize HTML components. Project builds do not generate implicit stylesheets. Custom shells may still opt into inline CSS with `{{style}}`. Application build and publish outputs also include the full kit in their `templates` directory.

The stylesheet uses a system font stack, a restrained light palette, a comfortable text measure, and responsive spacing. There are no external fonts, CDNs, scripts, or other dependencies. The preview covers headings, links, inline formatting, a task list with a nested item, a table with left, center, and right alignment, a fenced code block, and a blockquote.

Footnote references and definitions are styled as currently emitted; they are not converted into navigation links. The styles do not assume future navigation or table-of-contents markup.
