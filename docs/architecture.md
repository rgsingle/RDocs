# RDocs Parser Architecture

RDocs currently parses document framing, YAML, imports, and template syntax.
The library renderer supports expressions, conditionals, and loops; reusable components remain unimplemented.

## Document Pipeline

`RDocDocument` separates YAML from Markdown/template text and preserves their
original line endings. `SimpleYamlDeserializer` returns local data and ordered,
source-located generic root directives without interpreting their values.
`RDocDocument` validates `%IMPORT` directives and eagerly loads separate child
documents relative to the declaring file; their data is not merged and
`%IMPORT` is excluded from runtime data.
`RDocDocument` accepts absolute paths, either loading from disk or parsing
supplied source text. Import path, read, and document failures retain the
declaration or child document source location. Direct path-constructor callers
observe underlying file I/O exceptions.

Import cycles are not detected: eager recursive construction can exhaust the
process stack. Shared imports are not deduplicated.

## Flat Template Sections

`RDocDocument.TemplateSections` is an immutable ordered flat list of typed raw,
expression, statement, comment, and internal branch sections. `TemplateParser`
scans delimiters and statement payloads iteratively, using an explicit block
stack to validate boundaries and link conditional false targets, synthetic
branch jumps, loop terminators, and definition range ends. Nested `Body` and
conditional branch collections are no longer part of the parser API.

Statement sections retain typed operands, expression references, and precise
source locations. The parser rejects malformed operands, duplicate local
definitions and bindings, invalid WITH mappings, and mismatched or missing
block boundaries. It does not evaluate expressions, load INCLUDE targets, or
resolve CALL names. The parser uses the dynamic expression library's string
literal parser to decode quoted statement targets.

Standalone statement and comment lines are trimmed during parsing; inline
sections retain surrounding literal text and raw sections preserve LF or CRLF.
Each parse owns its mutable state, so a `TemplateParser` can be reused
concurrently or after failure. Sections do not retain runtime collaborators.

## Deferred Rendering

`RDocRenderer` is the initial public rendering entry point. Its constructor accepts
an `RDocDocument` and a `ReadOnlyDictionary<string, object?>` of overrides, rejects
null arguments, retains the document reference, and shallow-copies override entries
using case-sensitive ordinal keys. Its getter-only `Document` and `Overrides`
properties expose that configuration; nested override objects remain shared with
the caller. `Render()` copies document data and applies overrides, replacing
same-named values (including null) and adding new keys without modifying document data.

`string Render()` traverses template sections in order, preserving literal text,
omitting comments, and evaluating expressions against the merged data. Results are
formatted with invariant culture, with null emitted as empty text. Expression failures
are reported as source-located `RDocRenderException` instances. Conditionals and loops
follow the linked section targets. Loop bindings shadow outer values until the loop
ends, and enumerators are disposed. Empty templates return an empty string. Reusable
component statements throw `NotImplementedException` rather than returning incomplete
output. The CLI still reports a render request as unavailable without reading the input
or writing output. CALL/INCLUDE reference resolution is not implemented.
