# .rdoc File Format
`.rdoc` files are the source files for all template processing. They combine a YAML-formatted data section with a Markdown-formatted template section, separated by a `---` separator.

```
%YAML
data: "Is defined here"
---
# Markdown template
Defines the document template
```

Section documentation:
- [YAML-formatted data](yaml-data.md)
- [Markdown-formatted template](markdown-template.md)