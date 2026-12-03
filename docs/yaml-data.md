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

Imports are merged in declaration order, including `%IMPORT` directives from transitively imported documents. Later imports override data and definitions supplied by earlier imports. Data and `DEFINE` blocks in the importing file override imported entries. Nested data mappings use whole-mapping replacement rather than recursive merging. Repeating a `DEFINE` name within one document is a parsing error; definitions from an earlier imported document may be overridden by a later imported or importing document.

A file is loaded once within an import graph. Import cycles produce parsing exceptions. Multiple `%IMPORT` directives are appended in source order. Relative paths may navigate outside the importing file's directory. Missing imports, invalid imported documents, and other import-resolution failures produce parsing exceptions before rendering begins.