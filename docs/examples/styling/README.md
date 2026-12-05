# Default HTML styling example

The supplied default HTML page links `rdocs.css`, a dependency-free stylesheet
delivered alongside the canonical HTML templates. This example uses the default
shell and a representative RDoc document.

## Build the example

From the repository root in PowerShell:

```powershell
dotnet run --project src\RDocs -- build docs\examples\styling\project.yaml
if ($LASTEXITCODE -ne 0) { throw "Styling example build failed" }
Copy-Item src\RDocs.Core\Rendering\HTML\Templates\rdocs.css docs\examples\styling\output\rdocs.css
Start-Process docs\examples\styling\output\styling-sample.html
```

The renderer writes HTML but **does not copy the stylesheet automatically**.
The relative link resolves to `rdocs.css` beside each generated HTML file; copy
it to each output page's directory, including nested directories, or arrange
asset deployment separately. The application build and publish outputs include
the stylesheet in their `templates` directory. A missing stylesheet leaves the
page readable with browser defaults. Use a custom page template to omit or
replace the stylesheet link.

The stylesheet uses a system font stack, a restrained light palette, a
comfortable text measure, and responsive spacing. There are no external fonts,
CDNs, scripts, or other dependencies. The preview covers headings, links,
inline formatting, a task list with a nested item, a table with left, center,
and right alignment, a fenced code block, and a blockquote.

Footnote references and definitions are styled as currently emitted; they are
not converted into navigation links. The styles do not assume future navigation
or table-of-contents markup.
