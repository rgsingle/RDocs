# Markdown Template Section

The Markdown-formatted template section of an `.rdoc` file supports the following RDoc template syntax. Template evaluation produces text; for HTML output, a separate Markdown parser handles only the [documented subset](architecture.md#markdown-parsing), not all Markdown Guide or CommonMark syntax. Non-HTML outputs retain the evaluated text without Markdown conversion.

The library renderer emits literal text and expression results, omits comments, and executes conditionals, loops, and INCLUDE statements. The CLI render command loads an `.rdoc` file and never replaces an existing destination. For a `.html` output, the rendered result is parsed as Markdown and rendered with HTML templates; other extensions receive the raw rendered result.

- `{{ ... }}` for Expressions to print to the template output
- `{% ... %}` for Statements
- `{# ... #}` for Comments not included in the template output

Template syntax remains active inside Markdown code blocks. Delimiters are not escapable as literal template text; use an expression whose result is the desired delimiter text, such as `{{ "{{" }}`, when it must appear in the output. Unterminated delimiters produce parsing exceptions.

## Procedures

For HTML output, an RDocs procedure uses explicit `:::` lines:

````markdown
:::procedure Create a project
:::step Initialize
Run `RDocs.exe init Example`.

```console
RDocs.exe init Example
```
:::endstep
:::step Build
Run the build and inspect the output.
:::endstep
:::endprocedure
````

Procedure and step titles are optional. A procedure must contain at least one step, and each step must have a title or nonblank body. Steps may contain the supported Markdown subset. Each marker occupies its own line, with at most three leading spaces. Code-fenced and escaped markers, for example `\:::procedure`, are literal. A procedure may appear in a blockquote or list item subject to the parser's existing container restrictions; nested procedures are not supported. Malformed procedures report an error at the opening line of the **evaluated Markdown** when rendering HTML. The standalone parser exposes diagnostics and retains the malformed text.

All steps remain visible. With the global `rdocs.js` asset available and JavaScript enabled, each step except the last has a Next button that moves focus and scrolls to the following step, respecting reduced-motion preferences. Next does not modify the URL or browser history. Without the script, including when a content security policy blocks it, the controls stay hidden and all steps can still be read and scrolled normally. See the [asset setup](cli.md#render) for standalone and project output. Generated step IDs can be linked but may change when the document changes. RDocs does not record progress or verify results.

The default stylesheet gives procedure steps, titles, and buttons responsive styles and a visible focus indicator. Customize the `.rdoc-procedure`, `.rdoc-procedure-steps`, `.rdoc-procedure-step`, `.rdoc-procedure-title`, `.rdoc-procedure-step-title`, and `.rdoc-procedure-next` classes in the project stylesheet.

Raw Markdown output retains the evaluated `:::` lines unchanged; other Markdown renderers may display or interpret them differently. RDoc template expressions are evaluated before Markdown parsing, including inside code fences.

## Expressions

Expressions are parsed using C#-style basic dynamic expressions. Literals, arithmetic, logic, comparisons, and other operators are supported. For some built-in C# primitive types, member accessing is allowed. This allows usage of the `.ToString` and other member functions. 

Parenthetical expressions are evaluated before non-grouped expressions. Place expressions within parenthesis to change evaluation order. In `a * (b + c)`, `b + c` is evaluated before the multiplication.

### Literals

The simplest form of expressions are literals. Literals are representations for values such as strings and numbers. The following literals exist:

`"Hello World"` Everything between two double quotes is a string. Strings support C#-style common and Unicode escape sequences, including variable-width hexadecimal escapes such as `"\x41Z"` (`AZ`) and eight-digit escapes such as `"\U0001F600"`. An explicit decimal suffix (`m` or `M`) must fit in the `decimal` range; an out-of-range value is invalid rather than being treated as a `double`. Strings are useful whenever you need text in the template (e.g. as arguments to function calls and filters, or just to extend or include a template).

`'A'` Everything between two single quotes is a C#-style `char` literal, supports C#-style escapes, and must contain exactly one UTF-16 code unit. Supplementary Unicode characters require a string rather than a `char`.

`42` Integers are whole numbers without a decimal part. Decimal, hexadecimal, binary, and C# integer suffix forms are supported according to the expression parser's numeric rules. Unsigned long suffixes can be written as `UL` or `LU` in either case, for example `42UL` or `0x2Alu`.

`42.23` / `42.1e2` Floating point numbers can be written using a `.` as a decimal mark. They can also be written in scientific notation with an upper or lower case `e`. C#-style floating-point and decimal suffix forms are supported.

`true` / `false` Boolean values

### Arithmetic

Arithmetic operators include `+`, `-`, `*`, `/`, `%`, `<<`, and `>>`.

The `&`, `|`, and `^` operators perform C#-style bitwise AND, OR, and exclusive OR for compatible integral operands, including C# signed/unsigned promotion (for example, `-1 | 0U` produces a `long`). They support logical AND, OR, and exclusive OR respectively when applied to boolean operands. Their precedence, highest to lowest, is `&`, `^`, then `|`; operators at the same level associate left to right. Integer arithmetic is checked and throws a render-time expression error when overflow occurs.

### Logic & Comparisons

Comparison operators, such as `==`, `!=`, `>`, `<`, `>=`, and `<=` are supported. After evaluation, these operators return `true` or `false`.

Logical operators, such as `and` (aliased `&&`), `or` (aliased `||`), and `not` (aliased `!`) are supported. The keywords `and`, `or`, and `not` are case-sensitive and must be written in lowercase. `and` and `or`, like `&&` and `||`, use normal C# short-circuit evaluation.


### Other Operators

`()` Allows calling certain C# primitive type's member functions. Example: `textString.ToUpper()` calls the `String.ToUpper()` member function.

`.`/`[]` Allows access only to members declared by RDocs' explicit safe-type/member allowlist. Array elements are accessed using `[index]`, and dictionaries are accessed using `["memberName"]`. When a built-in collection lookup returns `object`, subsequent supported operations use the looked-up value's runtime type while remaining subject to the same member allowlist. Nondeterministic and side-effecting operations, including time construction, random values, filesystem access, and process access, are not exposed. Unsupported member or method access produces an expression parsing error.

## Statements

Statements include various control structures and other template-specific language. All statements are case-sensitive

Basic programming control structures are supported to control the overall flow and dynamic inclusion of template elements, including `IF`/`ELSEIF`/`ELSE`/`ENDIF` conditionals and `FOR`/`FOREACH`/`ENDFOR` statements.

The `INCLUDE` statement reuses another document with optional data mappings.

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

The `FOR` statement repeats the body of the statement a defined number of iterations using a zero-based range. Its loop variable is the zero-based iteration index, from zero up to but excluding the upper bound. The upper-bound expression must evaluate to a non-negative integer. A bound of zero renders no iterations, and no configured maximum iteration limit is applied.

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

The `FOREACH` statement repeats the body for every element in a C# `IEnumerable` value. An optional `INDEX` clause after the source expression binds a separate variable to the zero-based iteration index. A single element variable receives the complete element; for dictionary iteration, that is a `KeyValuePair`. Multiple comma-separated variable names destructure `KeyValuePair` or `System.ValueTuple` elements in member order. A mismatch between variable count and tuple/member count produces a source-located error.

Loop bounds and sources are evaluated once on entry. Loop bindings cannot use C# reserved or contextual keywords, registered expression type names, or names already visible from data, overrides, or enclosing loops. Names are case-sensitive; bindings leave scope when their loop ends. Enumerators are disposed when the loop completes or rendering fails.

Example:
```
{% FOREACH chapter IN chapters INDEX chapterNumber %}- {{ chapterNumber + 1 }}. {{ chapter["title"] }}
{% ENDFOR %}

{% FOREACH key, entry IN chapters %}{{ key }}: {{ entry }}
{% ENDFOR %}
```

# Reusable Template Components

The `INCLUDE` statement renders another `.rdoc` file, using a non-empty C#-style quoted path relative to the containing document. The target must exist when the containing template is parsed, even in a skipped branch. String escapes, including variable-width `\x` hexadecimal escapes, are decoded in the target just as they are in expression strings. It optionally accepts comma-separated `WITH source [AS target]` mappings. Each source expression is evaluated in the caller's current scope, including loop bindings, and passed as an override to the included document under the target name. Targets cannot be C# reserved or contextual keywords or registered expression type names. Without `AS`, the source must be an identifier and is used as the target name. Included documents otherwise use their own data and imports; caller variables are not implicitly inherited. Mapped values override included data, including with null, even when the target is visible in the caller. Circular INCLUDE references are rejected, while repeated non-circular includes are allowed. Unlike YAML `%IMPORT`, `INCLUDE` renders the target template into the current output; `%IMPORT` only merges YAML data and does not render the imported template.

```
{% INCLUDE "header.rdoc" WITH title AS documentTitle %}
Body goes here.
{% INCLUDE "footer.rdoc" %}
```

## Rendering Behavior

Variable names are case-sensitive. A missing variable produces a source-located error. A `null` expression result renders as an empty string. Values are formatted with invariant culture, and expression results are emitted as raw Markdown/HTML without escaping.

Standalone statement/comment lines remove the indentation, delimiter span, trailing line whitespace, and following newline. CRLF is consumed as one newline. At EOF, the delimiter's standalone line is removed without consuming the prior content line's newline. Inline statements preserve surrounding whitespace; inline comments remove only the comment span. Multiline comments remove their complete delimiter span and the following adjacent newline when the opening and closing lines otherwise contain only indentation/trailing spaces. All other literal whitespace and line endings are preserved.
