# Architecture

RDocs is a standalone .NET 10 CLI with no application NuGet dependencies.
The pipeline reads a document, parses its limited YAML-style header and raw
body, resolves included template definitions, tokenizes and renders them, and
writes the result. It renders fully before replacing the output using a
temporary file in the destination directory. It rejects output paths that
would replace the source document or an included template. The CLI reports
processing errors without replacing an existing output. File reads and output
replacement pass through an internal file-system boundary, while path
normalization uses the platform path APIs.

The optional `templates/HTMLKit/` kit uses the supported template syntax.
The example output is a hand-written illustration, not a generated snapshot.
See [tests](../tests/README.md) for behavioral coverage.
