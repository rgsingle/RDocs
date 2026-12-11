# HTML customization

RDocs renders the [supported Markdown subset](markdown-syntax.md) and [extensions](markdown-extensions.md) using an embedded HTML kit. Run `RDocs.exe init my-project` for a runnable project with editable HTML files in `html-templates` and CSS and JavaScript in the separate `assets` folder. See the [styling example](examples/styling/README.md) and [project configuration](project-configuration.md) for a complete build.

## HTML templates

Custom HTML templates are flat files directly in the supplied directory. Each requested page or fixed-name component uses the supplied file if present, or the matching embedded file otherwise. A supplied directory must exist and be accessible; a needed unreadable or malformed override fails instead of falling back. Unused files are ignored. Directory lookup follows the filesystem's case rules; embedded names are case-sensitive. Templates are **trusted developer HTML**, not sanitized.

The default page shell is `page.html`. A selected page must be a single lowercase `.html` filename, not a path, and must exist in the supplied directory or embedded kit. It requires `{{title}}` (escaped text) and `{{body}}` (rendered node HTML). Optional `{{navigation}}` and `{{toc}}` insert rendered project navigation and page contents; they are required when their respective features are requested for an HTML output. Optional `{{assetBasePath}}` is escaped scalar text. Optional `{{style}}` independently resolves `style.css` from the supplied directory or embedded kit and inserts its contents inside a `<style>` element. An unreadable stylesheet override fails; CSS syntax is not validated. Case-insensitive `</style` sequences in the CSS are escaped to prevent premature element termination. A shell without `{{style}}` does not require `style.css`. A custom shell is responsible for providing its own complete document structure.

Each component is a UTF-8 `<component>.html` file. Unknown placeholders, unclosed placeholders, and stray `}}` in a required file are errors that identify the file. A component absent from both sources fails when needed. Placeholders use the exact form `{{name}}`, and substitution is single-pass. Each component may use only the following placeholders (and may omit any):

| Component file name | Placeholders | Example element |
|---|---|---|
| `paragraph`, `blockquote`, `unordered-list`, `list-item`, `definition-list`, `definition-term`, `definition-description`, `bold`, `italic`, `strikethrough`, `highlight`, `subscript`, `superscript`, `table-row` | `children` | `p`, `blockquote`, `ul`, `li`, `dl`, `dt`, `dd`, `strong`, `em`, `del`, `mark`, `sub`, `sup`, `tr` respectively |
| `heading` | `level`, `idAttribute`, `children` | `h1` through `h6` |
| `ordered-list` | `start`, `children` | `ol` |
| `task-item` | `checkedAttribute`, `children` | `li` with disabled checkbox |
| `thematic-break` | none | `hr` |
| `fenced-code` | `languageAttribute`, `text` | `pre` containing `code` |
| `table` | `head`, `body` | `table` with `thead` and `tbody` |
| `table-header-cell`, `table-cell` | `alignmentAttribute`, `children` | `th`, `td` |
| `footnote-definition` | `label`, `children` | `div` with label |
| `text`, `inline-code`, `emoji` | `text` | literal text, `code`, literal shortcode |
| `link` | `destinationAttribute`, `children` | `a` |
| `image` | `destinationAttribute`, `alt` | `img` |
| `footnote-reference` | `label` | `sup` with literal reference |
| `procedure` | `title`, `children` | wrapper containing an ordered list |
| `procedure-step` | `idAttribute`, `title`, `children`, `next` | list item with an optional Next button |
| `procedure-title`, `procedure-step-title` | `children` | procedure or step title |
| `procedure-next` | `targetId`, `disabledAttribute` | hidden Next button |
| `procedure-input` | `controlId`, `label`, `requiredText`, `control`, `statusId`, `configAttribute` | labeled, validated input and live status |

`children`, `head`, `body`, and `control` are rendered HTML; `text`, `label`, and `alt` are HTML-escaped source data. `level` and `start` are decimal numbers. The `*Attribute` placeholders are complete, escaped attributes including their leading space, or empty when absent. `requiredText` is rendered HTML containing a Required or Optional `<span>`. `controlId` and `statusId` are escaped, unique IDs. `configAttribute` is the complete escaped `data-rdocs-config` JSON attribute, including rule data and the evaluated directive location. Place scalar placeholders in text or quoted attribute contexts, and complete attributes in an element's opening tag. A malicious template can introduce executable markup or misuse placeholder contexts.

Procedure `title` and `next` are rendered HTML; `targetId` is an escaped step ID for a quoted attribute. Custom procedure components must preserve `data-rdocs-procedure`, `data-rdocs-step`, step IDs, `tabindex="-1"`, and the hidden button's `data-rdocs-next` target for built-in navigation. The script also accepts the earlier `data-rdoc-procedure`, `data-rdoc-step`, and `data-rdoc-next` hooks; default templates include both for existing scripts. If both target attributes are present, their values must agree. For procedures with inputs, custom `procedure-next.html` templates must include `{{disabledAttribute}}` on the button so Next remains disabled when JavaScript is unavailable. The input component must preserve `data-rdocs-input`, `data-rdocs-control`, and `data-rdocs-status`, as well as the control label association and live status output. A custom page or component is responsible for equivalent accessible behavior if it changes that contract.

Place `{{configAttribute}}` on the `data-rdocs-input` wrapper and retain `{{control}}` and an output with `id="{{statusId}}"`, `data-rdocs-status`, `role="status"`, and `aria-live="polite"`. Each control's `aria-describedby` points to its status; the runtime also associates Next with that step's statuses. Labels, generated control/status IDs, and required/optional indicators must remain visible and correctly associated. Malformed metadata reports an error instead of enabling the affected step.

## Styles and global script

The default stylesheet gives procedure steps, titles, buttons, and input controls responsive styles and visible focus indicators. Customize the `.rdoc-procedure`, `.rdoc-procedure-steps`, `.rdoc-procedure-step`, `.rdoc-procedure-title`, `.rdoc-procedure-step-title`, `.rdoc-procedure-next`, `.rdoc-procedure-input`, and `.rdoc-procedure-input-status` classes in the project stylesheet.

See the [rendered styling example](examples/styling/README.md#rendered-components) for screenshots of the built-in HTML components.

Procedure-specific CSS custom properties include `--rdoc-procedure-surface`, `--rdoc-procedure-border`, `--rdoc-procedure-title-color`, `--rdoc-procedure-accent`, `--rdoc-procedure-focus`, `--rdoc-procedure-button-text`, `--rdoc-procedure-button-hover`, `--rdoc-procedure-step-gap`, and `--rdoc-procedure-step-radius`. Override them globally or on an individual procedure.

The default page links to `{{assetBasePath}}style.css` and loads the global `rdocs.js` as a deferred external script. Custom pages opt in with `<script src="{{assetBasePath}}rdocs.js" defer></script>` or may omit it. For compatibility, `{{procedureScript}}` instead inserts that external tag only when procedures occur; use one approach, not both. Existing projects must add the current script and stylesheet to their configured assets and update custom pages if they want interactive inputs and navigation; project builds copy only explicitly declared assets. Absent or CSP-blocked scripts leave Next buttons hidden and all steps visible. Input steps remain non-advanceable without JavaScript. See [procedure behavior](markdown-extensions.md#procedures) and [input syntax and behavior](markdown-extensions.md#interactive-procedure-inputs).

Regex validation runs in disposable Blob workers created by `rdocs.js`; no separate worker asset is needed. A restrictive Content Security Policy must allow `blob:` in `worker-src`. Worker creation failures and timeouts are shown as errors and block affected input steps; there is no synchronous fallback.

Project navigation uses semantic lists and progressive disclosure buttons in `.rdoc-site-nav`; `.rdoc-toc` styles the page contents. The global script enhances menus; `{{procedureScript}}` alone does not load it for a page without a procedure. Without the script, all navigation links remain visible. Custom shells control placement of the two rendered slots and should supply responsive layout styles as needed. Custom heading templates must preserve `{{idAttribute}}` for enabled contents. See [site navigation and page contents](project-configuration.md#site-navigation-and-page-contents) for configuration and upgrading previously exported files.

Standalone rendering with the embedded page publishes both assets beside the output HTML, without overwriting existing files; custom pages do not trigger automatic publication. Project builds copy only explicitly declared assets. With declared assets, `{{assetBasePath}}` is the URL-encoded relative path from each HTML page to the asset destination; without them, or for standalone rendering, it is empty. See [CLI render](cli.md#render) and [project configuration](project-configuration.md) for asset setup and errors.
