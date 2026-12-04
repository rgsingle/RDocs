# RDocs Parser Architecture

RDocs parsing is divided into document framing, YAML deserialization, import resolution, and lexical template splitting. Rendering remains a later implementation phase.

## Document Pipeline

1. `RDocs.Core.RDocDocument` stores the source path and unmodified text, then locates the first line beginning with `---` in `SeparatorLocation`. Source-located `%IMPORT` declarations are represented separately by `RDocImport`.
2. Text before the separator is retained as the YAML section. Text after the separator is retained as the Markdown/template section with original line endings.
3. `SimpleYamlDeserializer` in `RDocs.Core.Parsing.Yaml` parses the supported YAML subset into `YamlDeserializationResult`. The result exposes metadata in `Data` and ordered `%IMPORT` declarations in `Imports`; directives are never added to metadata.
4. `TemplateParser` in `RDocs.Core.Parsing.Templates` lexically splits the template into an ordered `RDocDocument.TemplateSections` list of `TemplateSection` instances:
   - `RawTemplateSection` for literal text
   - `ExpressionTemplateSection` for `{{ ... }}` content
   - `StatementTemplateSection` for `{% ... %}` content
   - `CommentTemplateSection` for `{# ... #}` content
5. `RDocImportGraphLoader` resolves `%IMPORT` declarations and overlays YAML data in declaration order.

## Template Sections

The section model is intentionally flat, with each section type in its own file under `src/RDocs.Core/Parsing/Templates`. `TemplateParser` does not build control-flow trees, interpret statements, evaluate expressions, preload includes, or render output. A future renderer can consume the ordered sections without changing the document framing or YAML pipeline.

Every section retains a source location. Expression sections point to the first expression character. Statement sections expose the keyword location and locate embedded expressions for `IF`, `ELSEIF`, `FOR`, `FOREACH`, and `WITH` constructs so later diagnostics can identify the actual expression rather than the opening delimiter.

Duplicate `FOR` or `FOREACH` binding names are rejected while lexically validating loop declarations. This includes collisions between destructured variables and the optional `INDEX` variable.

## Deferred Rendering

`RDocEngine.Render` and `RenderPath` deliberately retain the existing unsupported behavior. Template evaluation, control flow, includes, definition calls, output escaping/formatting, and rendering graph validation are outside this parser refactor.
