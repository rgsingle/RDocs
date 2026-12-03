# Markdown Template Section

The Markdown-formatted template section of an `.rdoc` file supports multiple non-standard template syntax. Along with basic and extended Markdown syntax described [here](https://www.markdownguide.org/cheat-sheet/), the templates support the following:

- `{{ ... }}` for Expressions to print to the template output
- `{% ... %}` for Statements
- `{# ... #}` for Comments not included in the template output

## Expressions

Expressions are parsed using C#-style basic dynamic expressions. Literals, arithmetic, logic, comparisons, and other operators are supported. For some built-in C# primitive types, member accessing is allowed. This allows usage of the `.ToString` and other member functions. 

Parenthetical expressions are evaluated before non-grouped expressions. Place expressions within parenthesis to change evaluation order. In `a * (b + c)`, `b + c` is evaluated before the multiplication.

### Literals

The simplest form of expressions are literals. Literals are representations for values such as strings and numbers. The following literals exist:

`"Hello World"`
Everything between two double quotes is a string. Strings are useful whenever you need text in the template (e.g. as arguments to function calls and filters, or just to extend or include a template).

`'A'`
Everything between two single quotes is a C#-style `char` literal and must contain exactly one character.

`42`
Integers are whole numbers without a decimal part.

`42.23` / `42.1e2`
Floating point numbers can be written using a ‘.’ as a decimal mark. They can also be written in scientific notation with an upper or lower case ‘e’ to indicate the exponent part.

`true` / `false`
Boolean values

### Arithmetic

Arithmetic operators include `+`, `-`, `*`, `/`, `%`, `<<`, and `>>`.

The `&`, `|`, and `^` operators perform C#-style bitwise AND, OR, and exclusive OR for compatible integral operands. They support logical AND, OR, and exclusive OR respectively when applied to boolean operands.

### Logic & Comparisons

Comparison operators, such as `==`, `!=`, `>`, `<`, `>=`, and `<=` are supported. After evaluation, these operators return `true` or `false`.

Logical operators, such as `and` (aliased `&&`), `or` (aliased `||`), and `not` (aliased `!`) are supported. The keywords `and`, `or`, and `not` are case-sensitive and must be written in lowercase.


### Other Operators

`()`
Allows calling certain C# primitive type's member functions. Example: `textString.ToUpper()` calls the `String.ToUpper()` member function.

`.`/`[]`
Allows accessing certain types (including arrays and dictionaries) member attributes/objects. Array elements are accessed using `[index]`, while dictionary members are accessed using `.memberName` or `["memberName"]`.

## Statements

Statements include various control structures and other template-specific language. All statements are case-sensitive

Basic programming control structures are supported to control the overall flow and dynamic inclusion of template elements, including `IF`/`ELSEIF`/`ELSE`/`ENDIF` conditionals and `FOR`/`FOREACH`/`ENDFOR` statements. 

Template-specific control structures allow definition and re-use of template components using the `INCLUDE`, `DEFINE`/`ENDDEFINE`, and `CALL` statements.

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

The  `FOR` statement repeats the body of the statement a defined number of iterations (zero-based range). 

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

The `FOREACH` statement repeats the body of the statement for every element in an array/dictionary. It allows an optional `INDEX` variable assignment to access the current index of the array/dictionary element.

Example:
```
{% FOREACH chapter IN chapters INDEX chapterNumber %}- {{ chapterNumber + 1 }}. {{ chapter["title"] }}
{% ENDFOR %}
```

# Reusable Template Components

The `INCLUDE` statement renders another template and outputs the result into the current template. It optionally accepts `WITH source [AS target]` mappings separated by commas. If `WITH` is not specified, the current context is passed unmodified. The path is relative to the template containing the statement.

```
{% INCLUDE "header.rdoc" WITH title AS documentTitle %}
Body goes here.
{% INCLUDE "footer.rdoc" %}
```

The `DEFINE` statement declares a template body through `ENDDEFINE`. The `CALL` statement invokes it, optionally accepting `WITH source [AS target]` mappings separated by commas to pass context to the subcomponent. If `WITH` is not specified, the current context is passed unmodified. The path is relative to the template containing the statement.

```
{% DEFINE "greet" %}
Hello {{ name }}!
{% ENDDEFINE %}

{% CALL "greet" WITH user["name"] AS name %}
```
