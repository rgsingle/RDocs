# Architecture sketch

RDocs is a standalone .NET 10 CLI with no application NuGet dependencies.
Phase 1 provides a document reader, typed metadata, include resolver, and CLI
shell.

The intended pipeline is to read a document, parse its limited YAML-style
header (including the reserved `%INCLUDE:` extension) and raw-text body,
resolve referenced templates, render the result, and write output. Rendering
and output generation are not implemented. Valid input currently ends in an
explicit processing error without creating or overwriting output.

The templates under `templates/HTMLKit/` illustrate the intended template
syntax rather than a working template engine. The example output is a
hand-written illustration, not generated output. Behavioral tests should
accompany each future component as it is implemented; see
[tests](../tests/README.md).
