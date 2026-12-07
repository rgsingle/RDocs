# Default HTML styling example

The supplied default HTML page links `rdocs.css`, a dependency-free stylesheet delivered alongside the canonical HTML templates. This example uses the default shell and a representative RDoc document at two output depths.

## Build the example

From the repository root in PowerShell:

```powershell
New-Item -ItemType Directory -Force docs\examples\styling\content\static | Out-Null
if (Test-Path docs\examples\styling\content\static\rdocs.css) { throw "rdocs.css already exists; inspect it before proceeding" }
Copy-Item src\RDocs.Core\Rendering\HTML\Templates\rdocs.css docs\examples\styling\content\static\rdocs.css
dotnet run --project src\RDocs -- build docs\examples\styling\project.yaml
if ($LASTEXITCODE -ne 0) { throw "Styling example build failed" }
Start-Process docs\examples\styling\output\styling-sample.html
Start-Process docs\examples\styling\output\guide\styling-sample.html
```

The project copies the staged stylesheet to `output\assets\rdocs.css`; generated pages link it relative to their own locations. `{{assetBasePath}}` is available to custom page shells for other assets too. For custom template directories, when no project assets are declared or when using standalone `render`, the prefix is empty and `rdocs.css` must be placed beside each HTML page. Built-in templates publish their stylesheet automatically with conflict checks. Application build and publish outputs include it in their `templates` directory. A missing stylesheet leaves the page readable with browser defaults; a custom page shell can omit or replace the link.

The stylesheet uses a system font stack, a restrained light palette, a comfortable text measure, and responsive spacing. There are no external fonts, CDNs, scripts, or other dependencies. The preview covers headings, links, inline formatting, a task list with a nested item, a table with left, center, and right alignment, a fenced code block, and a blockquote.

Footnote references and definitions are styled as currently emitted; they are not converted into navigation links. The styles do not assume future navigation or table-of-contents markup.
