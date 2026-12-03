# YAML Data Section

The YAML-formatted data section of an `rdoc` file allows users to define data that modifies the templates using expressions or statements. The YAML section must be a data object (contain key-value mappings). It supports basic YAML syntax and the `IMPORT` directive. 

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
nothing: null
nothing: ~
nothing:  # empty value = null
```

## Template Imports

The `%IMPORT` directive specifies a YAML sequence of paths relative to the current `.rdoc` file. The referenced files are imported and made available to the `CALL` statement, but are not rendered in the template. 

```YAML
%INCLUDE:
  - ../templates/HTMLKit/title_block.rdoc
```