# .rdoc File Format
`.rdoc` files are the source files for all template processing. They combine an optional YAML-formatted data section with a Markdown-formatted template section. The sections are separated by the first line that begins with `---`.

```rdoc
data: "Is defined here"
---
# Markdown template
{{ data }}
```

Rendering produces:

```markdown
# Markdown template
Is defined here
```

No `%YAML` marker is used. When the YAML section is omitted, a line beginning with `---` must be the first line of the file. After the separator, every subsequent `---` line belongs to the Markdown template and is rendered as literal Markdown.

Section documentation:
- [YAML-formatted data](yaml-data.md)
- [Markdown-formatted template](markdown-template.md)
- [Core Markdown syntax](markdown-syntax.md), [RDocs extensions](markdown-extensions.md), and [HTML customization](html-customization.md)