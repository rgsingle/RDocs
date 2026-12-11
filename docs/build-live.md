# Develop a static site with `build-live`

Use `build-live` with an **existing RDocs project** to rebuild your site while you edit. The command writes files locally; it does not start a web server or automatically refresh a browser.

## Example project layout

For example, an existing project might look like this. The `output` tree appears after a successful build:

```text
site/
  project.yaml
  content/
    index.rdoc
    about.rdoc
    static/
      rdocs.js
      style.css
  html-templates/
  output/
    index.html
    about/
      index.html
    assets/
      rdocs.js
      style.css
```

Its `project.yaml` could declare the following inputs and destinations:

```yaml
sourceDirectory: content
templateDirectory: html-templates
outputDirectory: output
documents:
  - input: index.rdoc
    output: index.html
  - input: about.rdoc
    output: about/index.html
assets:
  source: static
  destination: assets
```

The existing `html-templates` directory may contain HTML overrides or be empty; missing files use the built-in kit. The declared asset folder supplies `style.css` and `rdocs.js` for the default page shell. Omit `templateDirectory` to use only built-in templates. See [project configuration](project-configuration.md) for path and template rules.

## Build and edit

In Windows Command Prompt, with `RDocs.exe` on `PATH`, change to the existing `site` directory and run:

```console
RDocs.exe build-live project.yaml
```

The initial build creates or replaces the declared output files and the command stays running. Open `output\index.html` in a browser. Edit and save `content\index.rdoc`, then refresh the same page in the browser after the CLI reports publication. Changes to other declared documents, their imports or includes, HTML overrides, assets, and the project configuration are also detected; affected outputs are rebuilt. Configuration changes cause a full project rebuild.

The command checks file contents approximately every 300 ms; larger projects can take longer. It does not provide a server, browser reload, or an editor interface. Press **Ctrl+C** in the command window to stop it.

Changes to project navigation or per-output contents configuration trigger a full project rebuild. A document or included source change rebuilds its dependent outputs, including their contents lists. Navigation targets are resolved from the full set of declared outputs even when only one page is rebuilt. Cross-page fragment existence is not checked.

## See and fix an error

If an HTML document fails to build, its intended output is replaced with an error page showing the diagnostic. Refresh the **same URL** to see it; there is no separate error-page URL. For example, selecting a page template named `missing.html` when it is unavailable produces this page:

![Build error page reporting that the embedded missing.html page template was not found](../assets/build-live-error.png)

Correct the cause—for this example, select an available page template or supply the missing override—and save. The running command retries and replaces the error page with the successfully rendered HTML at the same path; refresh the browser again. If the error page cannot be written safely, the CLI reports the write failure and continues retrying. A failed raw/Markdown output retains its previous file. A project configuration error that prevents determining output destinations cannot produce an error page.

Live builds overwrite declared file destinations, even when they contain files from earlier builds. Unrelated files are preserved. Obsolete files are removed only when this running session published them and they remain unchanged; unknown prior-run files, modified files, and files in a former output root are preserved. Asset file-to-directory changes also require session-owned, unmodified blockers. Publication is per file, not an atomic whole-site update. For full diagnostics, options, safety restrictions, and recovery details, see the [CLI guide](cli.md#continuous-build).
