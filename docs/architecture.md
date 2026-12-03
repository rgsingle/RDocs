# RDocs Parser Architecture

RDocs processing is divided into framing, data deserialization, template parsing, graph resolution, and rendering. `RDocEngine` owns the public load, parse, and render entry points; each operation creates immutable document/program state and render-local scope state.

## Document Pipeline

1. `RDocDocument` stores the source path and unmodified text, then locates the first line beginning with `---`.
2. Text before the separator is retained as the YAML section. Text after the separator is retained as the Markdown/template section with its original line endings and BOM behavior.
3. `SimpleYamlDeserializer` parses the YAML subset into a `YamlDeserializationResult`. The result exposes metadata in `Data` and ordered `%IMPORT` declarations in `IncludeDirectives`; directives are never added to metadata.
4. `TemplateParser` lexes the template into an ordered `TemplateProgram`. Literal text becomes `RawTemplateSection`, output expressions become `ExpressionTemplateSection`, and control-flow/include/component constructs become `StatementTemplateSection`. Template comments do not become sections.
5. `RDocImportGraphLoader` resolves `%IMPORT` declarations, applies ordered data overrides, merges named definitions, and rejects path, cycle, and read failures with source-located diagnostics.
6. `RDocRenderer` validates all static template includes before rendering, then consumes the prepared section program. It evaluates expressions in render-local scopes and resolves loops, includes, and calls without reparsing the template body.

## Template Programs

All parsed sections share the abstract `TemplateSection` base and retain locations relative to the original RDocs text. Statements own nested section lists for control-flow bodies; conditional alternatives retain ordered `TemplateBranch` objects. `TemplateProgram` also indexes definitions by case-sensitive name.

Standalone statement and comment lines remove the statement/comment line and one adjacent newline. Inline tokens remove only their delimiters or comment text. Source offsets and line/column values continue to point into the original file for parser and renderer diagnostics.

## Resolution and Rendering

YAML `%IMPORT` data and definitions are merged into the root document before rendering. A template `INCLUDE` is parsed as a separate document graph at the include statement and receives either the caller scope over its own data or a fresh scope created from `WITH` mappings.

Render graphs reject include and component-call cycles and enforce a maximum active include/call depth of 64. Missing files, malformed documents, invalid references, expression failures, and loop binding errors retain the relevant template or YAML source location.

Generated output is invariant-culture, non-escaped Markdown/HTML. The CLI writes UTF-8 without a BOM and atomically replaces the requested output path.
