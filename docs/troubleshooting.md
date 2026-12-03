# Troubleshooting

RDocs reports processing errors on standard error and returns exit code 1;
invalid command usage returns 2. Source locations are included when available.

| Symptom | What to check |
| --- | --- |
| Unsupported or invalid scalar syntax | RDocs accepts a limited YAML subset, not arbitrary YAML. Check spacing, quoting, and the supported scalar rules in the [format reference](format.md#yaml-subset); the same scalar rules apply to manifest paths. |
| Cannot write output | The destination directory must already exist and be writable. For a single document, an explicit relative output path is relative to the working directory; the default is beside the input. Manifest outputs are relative to the manifest. |
| Cannot read an include | Check the reported referring document, include line, and resolved path. Each include is relative to the `.rdoc` file declaring it, including nested includes; absolute paths are not supported. Place the template files in the layout expected by those relative paths. |
| Duplicate template name | Definition names are case-sensitive and must be unique across all included files. Remove the duplicate include or rename one definition and its imports. |
| Build returns 1 but some pages changed | Manifest validation, path collisions, or source/include errors during preflight prevent all writes. After preflight succeeds, rendering or writing can fail for individual pages while later pages still succeed; successful outputs are not rolled back. Check the diagnostics and fix the failing pages before rebuilding. |

These are intentional limitations rather than processing errors: literal body
markup is trusted and preserved, includes are not confined to a project root,
and a build is not transactional. See the [format reference](format.md) for
details.
