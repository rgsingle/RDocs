# RDocs Parser Architecture

RDocs parsing is divided into document framing, YAML deserialization, import resolution, and lexical template splitting. Rendering remains a later implementation phase.

## Document Pipeline

1. `RDocs.Core.RDocDocument` provides two required construction paths: an absolute file path, or an absolute file path plus intentionally supplied raw text. Both validate the absolute path and route through `Initialize`. `RDocEngine` converts supplied root paths to absolute paths before construction.
2. Text before the separator is retained as the YAML section. Text after the separator is retained as the Markdown/template section with original line endings.
3. `SimpleYamlDeserializer` in `RDocs.Core.Parsing.Yaml` parses the supported YAML subset into `YamlDeserializationResult`. The result exposes local metadata in `Data` and ordered `%IMPORT` declarations as source-located `RDocImport` values; directives are never added to metadata.
4. `TemplateParser` in `RDocs.Core.Parsing.Templates` lexically splits the template into an ordered `RDocDocument.TemplateSections` list of `TemplateSection` instances:
   - `RawTemplateSection` for literal text
   - `ExpressionTemplateSection` for `{{ ... }}` content
   - `StatementTemplateSection` for `{% ... %}` content
   - `CommentTemplateSection` for `{# ... #}` content
5. `RDocDocument` eagerly resolves every `%IMPORT` declaration and uses the path constructor to read the referenced file and store the child `RDocDocument` in the parent's `Imports` list. Each child retains only its own YAML `Data`; construction does not merge imported values.

## Imports

Every relative `%IMPORT` path is resolved against the declaring document's absolute `FilePath`, read immediately, and constructed as a separate child `RDocDocument`. No construction context, active chain, graph memo, data merge, or shared-instance reuse is retained.

Import cycles are therefore not checked during parsing. A cyclic import graph recursively constructs children until stack exhaustion or process termination. Because construction does not terminate, cycle validation cannot be meaningfully deferred to a future renderer.

Import reads and paths are resolved relative to the containing document. Missing files, invalid paths, and malformed child documents retain the `%IMPORT` declaration location or child document location as the source of their diagnostic.

The path-only `RDocDocument` constructor calls `File.ReadAllText` directly. Direct callers therefore observe the underlying I/O exception shape; `RDocEngine.Load` and import construction wrap those file-read failures as source-located `DocumentParseException` values. `RDocEngine.Parse` converts its source name to an absolute path before using the explicit raw-text constructor.

## Template Sections

The section model is recursive, with each section type in its own file under `src/RDocs.Core/Parsing/Templates`. `TemplateParser` owns the active cursor, delimiter scanning, source locations, and call lifecycle, and delegates payload construction to expression, comment, or statement section parsers. `IF`, `FOR`, `FOREACH`, and `DEFINE` statement sections own immutable lists of nested sections, and conditional sections separately retain ordered `ELSEIF` branches and an optional `ELSE` branch. Recursive block parsing intentionally shares the same parser cursor, and blocks are required to balance during parsing. This structure validates template boundaries without interpreting statements, evaluating expressions, preloading includes, or rendering output. A future renderer can consume the ordered nested sections without changing document framing or the YAML pipeline.

Because parsing state lives on the reusable `TemplateParser` instance, `Parse` serializes concurrent calls, rejects same-instance reentry, and clears all call-scoped state in `finally` after both success and failure. Returned sections contain copied values and never retain the parser. This preserves sequential reuse and thread isolation at the cost of serializing callers; future callbacks or parser hooks must not call back into an actively parsing instance, and the parser's lifecycle and orchestration responsibilities are more tightly coupled than with a separate per-call context object.

Every section retains a source location. Expression sections point to the first expression character. Statement sections validate their leading keyword against the documented case-sensitive statement set and expose the keyword location and locate embedded expressions for `IF`, `ELSEIF`, `FOR`, `FOREACH`, and `WITH` constructs so later diagnostics can identify the actual expression rather than the opening delimiter. Missing and mismatched block boundaries are reported at the opening and encountered keywords respectively.

Duplicate `FOR` or `FOREACH` binding names are rejected while lexically validating loop declarations. This includes collisions between destructured variables and the optional `INDEX` variable.

## Deferred Rendering

`RDocEngine.Render` and `RenderPath` deliberately retain the existing unsupported behavior. Template evaluation, control flow, includes, definition calls, data precedence, output escaping/formatting, and renderer graph validation are outside this parser refactor. Import cycles cannot reach a renderer because eager construction does not terminate.
