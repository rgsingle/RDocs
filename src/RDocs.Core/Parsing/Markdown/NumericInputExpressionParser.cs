using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RDocs.Core.Parsing.Markdown
{
    /// <summary>Compiles the bounded numeric procedure-input expression language to data.</summary>
    internal sealed class NumericInputExpressionParser
    {
        private readonly string _source;
        private readonly MarkdownSpan _sourceSpan;
        private int _position;
        private Token _current;
        private int _nodeCount;
        private int _depth;

        /// <summary>Creates a parser for one validated-length expression.</summary>
        private NumericInputExpressionParser(string source, MarkdownSpan sourceSpan)
        {
            _source = source;
            _sourceSpan = sourceSpan;
            _current = ReadToken();
        }

        /// <summary>Parses and serializes a boolean-valued expression without executable code.</summary>
        internal static string ParseJson(string source, MarkdownSpan sourceSpan)
        {
            var parser = new NumericInputExpressionParser(source, sourceSpan);
            RuleNode root = parser.ParseExpression(0);
            if (root.ValueType != RuleValueType.Boolean)
                throw parser.Error("Numeric validation expression must produce a boolean.");
            if (parser._current.Kind != TokenKind.End)
                throw parser.Error($"Unexpected token '{parser._current.Text}' in numeric validation expression.");
            return JsonSerializer.Serialize(root, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
        }

        /// <summary>Parses a precedence-climbing expression.</summary>
        private RuleNode ParseExpression(int minimumPrecedence)
        {
            if (++_depth > 32) throw Error("Numeric expression nesting exceeds 32 levels.");
            RuleNode left;
            if (_current.Kind == TokenKind.Operator && _current.Text is "!" or "+" or "-")
            {
                string op = _current.Text;
                Advance();
                RuleNode operand = ParseExpression(7);
                RuleValueType expected = op == "!" ? RuleValueType.Boolean : RuleValueType.Number;
                if (operand.ValueType != expected)
                    throw Error($"Unary '{op}' requires a {expected.ToString().ToLowerInvariant()} operand.");
                left = Create(op == "!" ? "not" : "unary", expected, op, null, operand, null);
            }
            else if (_current.Kind == TokenKind.LeftParen)
            {
                Advance();
                left = ParseExpression(0);
                if (_current.Kind != TokenKind.RightParen)
                    throw Error("Expected ')' in numeric validation expression.");
                Advance();
            }
            else if (_current.Kind == TokenKind.Number)
            {
                double value = _current.Number;
                Advance();
                left = Create("number", RuleValueType.Number, null, value, null, null);
            }
            else if (_current.Kind == TokenKind.Identifier && _current.Text == "value")
            {
                Advance();
                left = Create("value", RuleValueType.Number, null, null, null, null);
            }
            else if (_current.Kind == TokenKind.Identifier && _current.Text is "true" or "false")
            {
                bool value = _current.Text == "true";
                Advance();
                left = Create("boolean", RuleValueType.Boolean, value ? "true" : "false", null, null, null);
            }
            else
                throw Error("Expected a numeric literal, 'value', boolean literal, or parenthesized expression.");

            while (_current.Kind == TokenKind.Operator && Precedence(_current.Text) is int precedence &&
                precedence >= minimumPrecedence)
            {
                string op = _current.Text;
                Advance();
                RuleNode right = ParseExpression(precedence + 1);
                left = CreateBinary(op, left, right);
            }
            _depth--;
            return left;
        }

        /// <summary>Creates a type-checked binary operation.</summary>
        private RuleNode CreateBinary(string op, RuleNode left, RuleNode right)
        {
            RuleValueType result;
            if (op is "&&" or "||")
            {
                RequireType(left, RuleValueType.Boolean, op);
                RequireType(right, RuleValueType.Boolean, op);
                result = RuleValueType.Boolean;
            }
            else if (op is "==" or "!=")
            {
                if (left.ValueType != right.ValueType)
                    throw Error($"Operands of '{op}' must have the same type.");
                result = RuleValueType.Boolean;
            }
            else if (op is "<" or "<=" or ">" or ">=")
            {
                RequireType(left, RuleValueType.Number, op);
                RequireType(right, RuleValueType.Number, op);
                result = RuleValueType.Boolean;
            }
            else
            {
                RequireType(left, RuleValueType.Number, op);
                RequireType(right, RuleValueType.Number, op);
                result = RuleValueType.Number;
            }
            return Create("binary", result, op, null, left, right);
        }

        /// <summary>Checks an operand's statically inferred type.</summary>
        private void RequireType(RuleNode node, RuleValueType type, string op)
        {
            if (node.ValueType != type)
                throw Error($"Operator '{op}' requires {type.ToString().ToLowerInvariant()} operands.");
        }

        /// <summary>Creates a rule node and enforces a small static expression size limit.</summary>
        private RuleNode Create(string kind, RuleValueType type, string? op, double? value, RuleNode? left, RuleNode? right)
        {
            if (++_nodeCount > 128) throw Error("Numeric expression exceeds the 128-operation limit.");
            int depth = 1 + Math.Max(left?.Depth ?? 0, right?.Depth ?? 0);
            if (depth > 32) throw Error("Numeric expression tree exceeds 32 levels.");
            return new RuleNode(kind, op, value, left, right, type, depth);
        }

        /// <summary>Returns the precedence of one binary operator.</summary>
        private static int Precedence(string op) => op switch
        {
            "||" => 1,
            "&&" => 2,
            "==" or "!=" => 3,
            "<" or "<=" or ">" or ">=" => 4,
            "+" or "-" => 5,
            "*" or "/" or "%" => 6,
            _ => -1
        };

        /// <summary>Advances to the next token.</summary>
        private void Advance() => _current = ReadToken();

        /// <summary>Reads one bounded expression token.</summary>
        private Token ReadToken()
        {
            while (_position < _source.Length && char.IsWhiteSpace(_source[_position])) _position++;
            if (_position == _source.Length) return new Token(TokenKind.End, string.Empty, 0);
            int start = _position;
            char current = _source[_position];
            if (current == '(') { _position++; return new Token(TokenKind.LeftParen, "(", 0); }
            if (current == ')') { _position++; return new Token(TokenKind.RightParen, ")", 0); }
            if (char.IsAsciiLetter(current))
            {
                _position++;
                while (_position < _source.Length && char.IsAsciiLetter(_source[_position])) _position++;
                return new Token(TokenKind.Identifier, _source.Substring(start, _position - start), 0);
            }
            if (char.IsAsciiDigit(current) || current == '.' && _position + 1 < _source.Length && char.IsAsciiDigit(_source[_position + 1]))
            {
                _position = FindNumberEnd(_source, _position);
                string text = _source.Substring(start, _position - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ||
                    !double.IsFinite(number))
                    throw Error("Numeric literal must be a finite decimal number.");
                return new Token(TokenKind.Number, text, number);
            }
            string[] operators = { "&&", "||", "==", "!=", "<=", ">=" };
            foreach (string op in operators)
                if (_source.AsSpan(_position).StartsWith(op.AsSpan(), StringComparison.Ordinal))
                {
                    _position += op.Length;
                    return new Token(TokenKind.Operator, op, 0);
                }
            if (current is '!' or '+' or '-' or '*' or '/' or '%' or '<' or '>')
            {
                _position++;
                return new Token(TokenKind.Operator, current.ToString(), 0);
            }
            throw Error($"Unsupported character '{current}' in numeric validation expression.");
        }

        /// <summary>Finds the end of one decimal or scientific-notation literal.</summary>
        private static int FindNumberEnd(string source, int start)
        {
            int position = start;
            bool digits = false;
            while (position < source.Length && char.IsAsciiDigit(source[position])) { position++; digits = true; }
            if (position < source.Length && source[position] == '.')
            {
                position++;
                while (position < source.Length && char.IsAsciiDigit(source[position])) { position++; digits = true; }
            }
            if (!digits) return start;
            if (position < source.Length && source[position] is 'e' or 'E')
            {
                position++;
                if (position < source.Length && source[position] is '+' or '-') position++;
                int exponentStart = position;
                while (position < source.Length && char.IsAsciiDigit(source[position])) position++;
                if (exponentStart == position) return position;
            }
            return position;
        }

        /// <summary>Creates a source-located expression parsing error.</summary>
        private ProcedureInputParseException Error(string message) =>
            new(message, _sourceSpan);

        /// <summary>Identifies token categories used by the bounded grammar.</summary>
        private enum TokenKind { End, Number, Identifier, Operator, LeftParen, RightParen }

        /// <summary>Stores one lexical token and its numeric interpretation.</summary>
        private readonly record struct Token(TokenKind Kind, string Text, double Number);

        /// <summary>Identifies the statically inferred type of one expression node.</summary>
        private enum RuleValueType { Number, Boolean }

        /// <summary>Stores a serializable operation tree without executable code.</summary>
        private sealed record RuleNode(
            string Kind,
            string? Operator,
            double? Value,
            RuleNode? Left,
            RuleNode? Right,
            [property: JsonIgnore] RuleValueType ValueType,
            [property: JsonIgnore] int Depth);
    }
}
