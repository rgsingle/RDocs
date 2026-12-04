# RDocs Parser Architecture

RDocs currently parses document framing, YAML, and template syntax. The library renderer supports expressions, conditionals, loops, and INCLUDE statements.

## Document Pipeline

`RDocDocument` separates YAML from Markdown/template text and preserves their
original line endings. `SimpleYamlDeserializer` returns local data and ordered,
source-located generic root directives without interpreting their values.
`RDocDocument` resolves ordered `%IMPORT` directives before local data, recursively
merging imported YAML data without parsing imported templates. Later imports override
earlier ones and local data wins; merging is shallow. Circular imports are not detected;
users must avoid them or recursive loading can exhaust the process stack. Other
directives are retained as data. It accepts absolute paths, either loading from disk or
parsing supplied source text. Direct path-constructor callers observe underlying file I/O exceptions.

## Flat Template Sections

`RDocDocument.TemplateSections` is an immutable ordered flat list of typed raw,
expression, statement, comment, and internal branch sections. `TemplateParser`
scans delimiters and statement payloads iteratively, using an explicit block
stack to validate boundaries and link conditional false targets, synthetic
branch jumps, and loop terminators. Nested `Body` and conditional branch
collections are not part of the parser API.

Statement sections retain typed operands, expression references, and precise
source locations. The parser rejects malformed operands, duplicate loop bindings,
invalid WITH mappings, and mismatched or missing block boundaries. It does not
evaluate expressions or load INCLUDE targets. The parser uses the dynamic expression
library's string literal parser to decode quoted statement targets.

Standalone statement and comment lines are trimmed during parsing; inline
sections retain surrounding literal text and raw sections preserve LF or CRLF.
Each parse owns its mutable state, so a `TemplateParser` can be reused
concurrently or after failure. Sections do not retain runtime collaborators.

## Rendering

`RDocRenderer` is the public rendering entry point. Its constructor accepts
an `RDocDocument` and a `ReadOnlyDictionary<string, object?>` of overrides, rejects
null arguments, retains the document reference, and shallow-copies override entries
using case-sensitive ordinal keys. Its getter-only `Document` and `Overrides`
properties expose that configuration; nested override objects remain shared with
the caller. `Render()` copies document data and applies overrides, replacing
same-named values (including null) and adding new keys without modifying document data.

`string Render()` traverses template sections in order, preserving literal text, omitting comments, and evaluating expressions against the merged data. Results are formatted with invariant culture, with null emitted as empty text. Expression failures are reported as source-located `RDocRenderException` instances. Conditionals and loops follow the linked section targets. Loop bindings shadow outer values until the loop ends, and enumerators are disposed. Empty templates return an empty string. INCLUDE resolves paths relative to the containing document and renders the child using its own data and explicitly mapped overrides; circular INCLUDE references are rejected. The CLI loads and renders an `.rdoc` file, then writes the output without replacing an existing destination.

YAML `%IMPORT` cycles are not detected, and recursive loading can exhaust the
process stack. Counted `FOR` loops have no maximum iteration limit.
