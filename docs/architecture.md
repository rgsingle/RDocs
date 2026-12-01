# Architecture sketch

RDocs is planned as a standalone .NET 10 CLI with no application NuGet
dependencies. The current project contains only an empty entry point.

The intended pipeline is to read a document, parse its limited YAML header and
raw-text body, resolve referenced templates, render the result, and write
output. CLI options, component boundaries, data models, template syntax, and
error behavior are intentionally not implemented or finalized.

The static HTML under `templates/HTMLKit/` illustrates possible assets rather
than a working template engine. The example output is a hand-written
illustration, not generated output. Behavioral tests should accompany each
future component as it is implemented; see [tests](../tests/README.md).
