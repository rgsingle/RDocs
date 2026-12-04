# YAML Data Section

The optional YAML-formatted data section of an `rdoc` file allows users to define data that modifies the templates using expressions or statements. When present, the YAML section must be a data object (contain key-value mappings). It supports YAML scalar conversion, including timestamps, and accepts hexadecimal, octal, and other YAML-supported numeric formats. It also supports the `IMPORT` directive.

Duplicate keys within the same document are invalid and produce a parsing exception. Variable and mapping-key names are case-sensitive. Timestamps with an explicit offset are represented as `DateTimeOffset`; timestamps without an offset are represented as `DateTime`. Intentional overrides across documents follow the import precedence rules below.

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

## Template Imports

The `%IMPORT` directive specifies a YAML sequence of paths relative to the current `.rdoc` file. Imported files contribute both YAML data and named `DEFINE` blocks. They are parsed but are not rendered directly.

```YAML
%IMPORT:
  - ../templates/HTMLKit/title_block.rdoc
```

Each `%IMPORT` is parsed eagerly into a child document. Child YAML data and
definitions remain local to that child; merge precedence and definition
resolution are deferred to rendering, which is not yet implemented.
The YAML deserializer exposes ordered, source-located root directives as generic
values; document construction validates and loads imports, excluding `%IMPORT`
from document data.

Each import occurrence is loaded separately; shared dependencies are not deduplicated. Multiple `%IMPORT` directives are appended in source order, and relative paths may navigate outside the importing file's directory. Missing imports, invalid imported documents, and other import-resolution failures produce parsing exceptions during construction. Import cycles recurse without cycle detection and can exhaust the process stack before rendering begins; the parser cannot meaningfully defer that validation to a renderer.