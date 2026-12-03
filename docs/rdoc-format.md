# .rdoc File Format
`.rdoc` files are the source files for all template processing. They combine an optional YAML-formatted data section with a Markdown-formatted template section. The sections are separated by the first line that begins with `---`.

```RDoc
%YAML
data: "Is defined here"
---
# Markdown template
Defines the document template
```

The `%YAML` text above is illustrative YAML/directive syntax, not a required `.rdoc` marker. When the YAML section is omitted, a line beginning with `---` must be the first line of the file. After the separator, every subsequent `---` line belongs to the Markdown template and is rendered as literal Markdown.

Section documentation:
- [YAML-formatted data](yaml-data.md)
- [Markdown-formatted template](markdown-template.md)