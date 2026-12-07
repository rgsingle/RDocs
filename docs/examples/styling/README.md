# Default HTML styling example

The supplied default HTML page inlines `style.css`, a dependency-free stylesheet delivered alongside the canonical HTML templates. This example uses the default shell and a representative RDoc document at two output depths.

## Build the example

From the repository root, build the example:

```console
dotnet run --project src\RDocs -- build docs\examples\styling\project.yaml
```

Open `docs\examples\styling\output\styling-sample.html` and `docs\examples\styling\output\guide\styling-sample.html` in a browser.

Each generated page includes `style.css` inline through the default shell's `{{style}}` placeholder. This example selects the canonical template directory explicitly; a custom template directory using `{{style}}` must contain its own `style.css`. A custom shell can omit the placeholder and supply its own styling, including a link to an explicitly managed asset using `{{assetBasePath}}`. Application build and publish outputs include the kit in their `templates` directory.

The stylesheet uses a system font stack, a restrained light palette, a comfortable text measure, and responsive spacing. There are no external fonts, CDNs, scripts, or other dependencies. The preview covers headings, links, inline formatting, a task list with a nested item, a table with left, center, and right alignment, a fenced code block, and a blockquote.

Footnote references and definitions are styled as currently emitted; they are not converted into navigation links. The styles do not assume future navigation or table-of-contents markup.
