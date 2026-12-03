# Markdown Template Section

The Markdown-formatted template section of an `.rdoc` file supports multiple non-standard template syntax. Along with basic and extended Markdown syntax described [here](https://www.markdownguide.org/cheat-sheet/), the templates support the following:

- `{{ ... }}` for Expressions to print to the template output
- `{% ... %}` for Statements
- `{# ... #}` for Comments not included in the template output

Template syntax remains active inside Markdown code blocks. Delimiters are not escapable as literal template text; use an expression whose result is the desired delimiter text, such as `{{ "{{" }}`, when it must appear in the output. Unterminated delimiters produce parsing exceptions.

## Expressions

Expressions are parsed using C#-style basic dynamic expressions. Literals, arithmetic, logic, comparisons, and other operators are supported. For some built-in C# primitive types, member accessing is allowed. This allows usage of the `.ToString` and other member functions. 

Parenthetical expressions are evaluated before non-grouped expressions. Place expressions within parenthesis to change evaluation order. In `a * (b + c)`, `b + c` is evaluated before the multiplication.

### Literals

The simplest form of expressions are literals. Literals are representations for values such as strings and numbers. The following literals exist:

`"Hello World"`
Everything between two double quotes is a string. Strings support C#-style common and Unicode escape sequences. Strings are useful whenever you need text in the template (e.g. as arguments to function calls and filters, or just to extend or include a template).

`'A'`
Everything between two single quotes is a C#-style `char` literal, supports C#-style escapes, and must contain exactly one character.

`42`
Integers are whole numbers without a decimal part. Decimal, hexadecimal, binary, and C# integer suffix forms are supported according to the expression parser's numeric rules.

`42.23` / `42.1e2`
Floating point numbers can be written using a `.` as a decimal mark. They can also be written in scientific notation with an upper or lower case `e`. C#-style floating-point and decimal suffix forms are supported.

`true` / `false`
Boolean values

### Arithmetic

Arithmetic operators include `+`, `-`, `*`, `/`, `%`, `<<`, and `>>`.

The `&`, `|`, and `^` operators perform C#-style bitwise AND, OR, and exclusive OR for compatible integral operands. They support logical AND, OR, and exclusive OR respectively when applied to boolean operands. Operators follow C# precedence and associativity. Integer arithmetic is checked and throws a render-time expression error when overflow occurs.

### Logic & Comparisons

Comparison operators, such as `==`, `!=`, `>`, `<`, `>=`, and `<=` are supported. After evaluation, these operators return `true` or `false`.

Logical operators, such as `and` (aliased `&&`), `or` (aliased `||`), and `not` (aliased `!`) are supported. The keywords `and`, `or`, and `not` are case-sensitive and must be written in lowercase. `and` and `or`, like `&&` and `||`, use normal C# short-circuit evaluation.


### Other Operators

`()`
Allows calling certain C# primitive type's member functions. Example: `textString.ToUpper()` calls the `String.ToUpper()` member function.

`.`/`[]`
Allows access only to members declared by RDocs' explicit safe-type/member allowlist. Array elements are accessed using `[index]`, and dictionaries are accessed using `["memberName"]`. Nondeterministic and side-effecting operations, including time construction, random values, filesystem access, and process access, are not exposed. Unsupported member or method access produces an expression parsing error.

## Statements

Statements include various control structures and other template-specific language. All statements are case-sensitive

Basic programming control structures are supported to control the overall flow and dynamic inclusion of template elements, including `IF`/`ELSEIF`/`ELSE`/`ENDIF` conditionals and `FOR`/`FOREACH`/`ENDFOR` statements.

Template-specific control structures allow definition and re-use of template components using the `INCLUDE`, `DEFINE`/`ENDDEFINE`, and `CALL` statements. `DEFINE` creates a named component that is invoked by `CALL`. A `CALL` argument must be a string literal matching that definition's name.

# Conditionals

The `IF` statement is basic conditional compilation. The `ELSEIF` and `ELSE` statements are optional. The text after the `IF` and `ELSEIF` statements is evaluated as an expression that must result in a boolean type.

```
{% IF released %}
Document is released!
{% ELSEIF draft %}
Document is a draft!
{% ELSE %}
Document state unknown!
{% ENDIF %}
```

# Loops

The `FOR` statement repeats the body of the statement a defined number of iterations using a zero-based range. The upper-bound expression must evaluate to a non-negative integer. A bound of zero renders no iterations, and no configured maximum iteration limit is applied.

Example:
```
{% FOR step IN stepCount %}- Step {{ step + 1 }}
{% ENDFOR %}
```

With `stepCount` set to 3, produces the following Markdown:
```
- Step 1
- Step 2
- Step 3
```

The `FOREACH` statement repeats the body for every element in a C# `IEnumerable` value. It allows an optional `INDEX` variable assignment after the variable list to access the zero-based iteration index. A single variable receives the complete element; for dictionary iteration, that is a `KeyValuePair`. Multiple comma-separated variable names destructure `KeyValuePair` or `System.ValueTuple` elements in member order. A mismatch between variable count and tuple/member count produces a source-located error.

Example:
```
{% FOREACH chapter IN chapters INDEX chapterNumber %}- {{ chapterNumber + 1 }}. {{ chapter["title"] }}
{% ENDFOR %}

{% FOREACH key, value IN chapters %}{{ key }}: {{ value }}
{% ENDFOR %}
```

# Reusable Template Components

The `INCLUDE` statement renders another `.rdoc` file and outputs its template into the current template. It optionally accepts `WITH source [AS target]` mappings separated by commas. With `WITH`, it creates a fresh context containing only the mapped values; without `WITH`, it supplies the current context. Included YAML data and definitions are scoped to the included render and are not merged into the caller. The path is relative to the template containing the statement and may navigate outside that directory. Missing includes and include parse failures are reported while parsing the complete render graph.

```
{% INCLUDE "header.rdoc" WITH title AS documentTitle %}
Body goes here.
{% INCLUDE "footer.rdoc" %}
```

The `DEFINE` statement declares a named template body through `ENDDEFINE`. The `CALL` statement invokes it with a string literal matching that definition name. It optionally accepts `WITH source [AS target]` mappings separated by commas.

When `WITH` is supplied, `CALL` creates a fresh context containing only the explicitly named mappings. When `WITH` is omitted, the current context is supplied. `DEFINE` names are case-sensitive. Repeating a name within one document is a parsing error; a local or later imported definition can override a definition from an earlier import. A missing referenced definition produces a parsing exception.

```
{% DEFINE "greet" %}
Hello {{ name }}!
{% ENDDEFINE %}

{% CALL "greet" WITH user["name"] AS name %}
```

## Rendering Behavior

Variable names are case-sensitive. A missing variable produces a source-located error. A `null` expression result renders as an empty string. Values are formatted with invariant culture, and expression results are emitted as raw Markdown/HTML without escaping.

Standalone statement lines have their statement text and one adjacent newline removed from the output. Inline statements do not trim surrounding text. Standalone or block comments remove one adjacent newline; inline comments remove only the comment itself. All other literal whitespace is preserved.
