# YAML Data Section

The optional YAML-formatted data section of an `rdoc` file allows users to define data that modifies the templates using expressions or statements. When present, the YAML section must be a data object (contain key-value mappings). It supports YAML scalar conversion, including timestamps, and accepts hexadecimal, octal, and other YAML-supported numeric formats.

Duplicate keys within the same document are invalid and produce a parsing exception. Variable and mapping-key names are case-sensitive. Timestamps with an explicit offset are represented as `DateTimeOffset`; timestamps without an offset are represented as `DateTime`. Renderer overrides replace same-named document values.

Top-level YAML keys cannot be C# reserved or contextual keywords, or registered expression type names such as `Math`; these comparisons are case-sensitive. Keys referenced directly in expressions must also be valid expression identifiers, such as `title` or `document_title`. Nested mapping keys are unrestricted by the reserved-name rule and can be accessed with dictionary indexing, for example `person["display-name"]`.

`ProcedureTemplate` is also a registered helper type and cannot be a top-level data key. Empty sequences can be written as `[]` (or `[ ]`); quoted `'[]'` remains a string. Nonempty flow-style collections are not supported; use the block sequence syntax below.

## Basic YAML Syntax

Basic YAML syntax is supported, including nested objects:

```YAML
# Simple mapping (key: value)
person:
  name: John
  age: 30
  city: New York
  hobbies:
  - reading
  - coding
  - hiking
```

String literals can be represented in a variety of ways:

```YAML
# String literals

# Plain strings
title: Hello World

# Single quoted (literal, no escaping)
message: 'It''s a nice day'

# Double quoted (allows escaping)
path: "C:\\Windows\\System32"

# Multi-line literal (preserves newlines)
poem: |
  Roses are red
  Violets are blue
  YAML is great
  And so are you

# Multi-line folded (joins lines)
description: >
  This is a long paragraph
  that will be folded into
  a single line with spaces.
```

Literal block scalars (`|`) preserve line breaks. Folded scalars (`>`) replace line breaks between adjacent non-empty lines with spaces and preserve blank-line counts. The default chomping mode keeps one trailing line break, `-` strips trailing line breaks, and `+` keeps them all.

Numeric values and booleans can be represented as follows:

```YAML
# Integer
count: 42

# Float
price: 19.99

# Scientific notation
avogadro: 6.022e23

# Hexadecimal
hex: 0x1A

# Octal
octal: 0o12

# Boolean values
enabled: true
disabled: false

# Null values
nothingNull: null
nothingTilde: ~
nothingEmpty:  # empty value = null
```

## Data Imports

Use one or more `%IMPORT` directives before all root YAML data entries to load data from `.rdoc` files. Each directive must contain a non-empty sequence of non-empty relative paths. Paths are resolved relative to the declaring document.

```YAML
%IMPORT:
  - shared.rdoc
  - defaults.rdoc
title: Local title
```

Imports are processed in declaration and list order, including nested imports. Later imports replace earlier values with the same case-sensitive key; local data replaces all imported values, and renderer overrides take final precedence. Merging is shallow: whole values, including mappings and nulls, are replaced. Only imported YAML data is loaded; imported templates are neither parsed nor rendered. `%IMPORT` is the only supported root directive; other root directives are rejected. Missing files, invalid data, absolute paths, late imports, and circular imports produce source-located errors. Each document's import graph is checked before normal loading; repeated imports and shared dependencies are allowed when they do not form a cycle. The validation traversal is iterative, but normal data loading remains recursive and very deep import chains can exhaust the stack.

`%IMPORT` only merges YAML data; it does not render the imported document's template. To render another document as part of the output, use the template `INCLUDE` statement instead (see [reusable template components](markdown-template.md#reusable-template-components)).

## YAML-driven procedures

The built-in `content/_includes/procedure.rdoc` template maps YAML procedure data to the interactive Markdown procedure syntax. New projects receive this editable template through `RDocs.exe init`; existing projects can copy it from a newly initialized project. The accepted structure is a mapping with `title` and `steps`; every step has `title`, `body`, and `inputs`. Inputs have a `type` and `label`, with optional `name` and `required` plus type-specific validation fields. `required` defaults to true. Use an empty sequence (`inputs: []`) when a step has no inputs.

```yaml
procedure:
  title: "Inspect equipment"
  steps:
    - title: "Check"
      body: "Confirm the guard and measure voltage."
      inputs:
        - type: checkbox
          label: "Guard is fitted"
        - type: number
          label: "Voltage"
          validate: "value >= 10 && value <= 15"
    - title: "Finish"
      body: "Record the completed inspection."
      inputs: []
```

Include it in the document template with `{% INCLUDE "_includes/procedure.rdoc" WITH procedure AS procedureData %}`. See [interactive procedure inputs](markdown-extensions.md#interactive-procedure-inputs) for string and file regex rules, behavior, privacy, and the complete four-control example.