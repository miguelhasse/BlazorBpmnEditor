using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// The built-in, side-effect-free expression evaluator.
/// </summary>
/// <remarks>
/// <para>
/// Understands a deliberately small, deterministic language that covers most simulation
/// conditions: variable references with dotted property paths, string, number, boolean and null
/// literals, the comparisons <c>== != = &lt; &lt;= &gt; &gt;=</c>, and <c>&amp;&amp; || !</c> or
/// <c>and or not</c> with parentheses. The JUEL wrappers <c>${…}</c> and <c>#{…}</c> and the FEEL
/// prefix <c>=</c> are stripped first.
/// </para>
/// <para>
/// Anything else — function calls, arithmetic, an undefined variable, a comparison between
/// incompatible values — yields <see cref="SimulationExpressionResult.Unknown"/> so the engine asks
/// for a decision instead of guessing. Nothing is ever compiled or executed.
/// </para>
/// </remarks>
public sealed class BasicSimulationExpressionEvaluator : ISimulationExpressionEvaluator
{
    /// <summary>The shared instance.</summary>
    public static BasicSimulationExpressionEvaluator Instance { get; } = new();

    /// <inheritdoc />
    public SimulationExpressionResult Evaluate(SimulationExpressionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var text = Unwrap(context.Expression);
        if (text.Length == 0)
        {
            return SimulationExpressionResult.Unknown("The expression is empty.");
        }

        try
        {
            var parser = new Parser(Tokenize(text), context.Variables);
            var value = parser.ParseExpression();
            parser.ExpectEnd();
            return SimulationExpressionResult.Known(value.ToJson());
        }
        catch (FormatException exception)
        {
            return SimulationExpressionResult.Unknown(exception.Message);
        }
    }

    private static string Unwrap(string expression)
    {
        var text = expression.Trim();
        if (text.Length >= 3 && (text.StartsWith("${", StringComparison.Ordinal) || text.StartsWith("#{", StringComparison.Ordinal))
            && text.EndsWith('}'))
        {
            return text[2..^1].Trim();
        }

        return text.StartsWith('=') ? text[1..].Trim() : text;
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        var index = 0;
        while (index < text.Length)
        {
            var current = text[index];
            if (char.IsWhiteSpace(current))
            {
                index++;
                continue;
            }

            if (current is '\'' or '"')
            {
                var builder = new StringBuilder();
                var end = index + 1;
                while (end < text.Length && text[end] != current)
                {
                    if (text[end] == '\\' && end + 1 < text.Length)
                    {
                        end++;
                    }

                    builder.Append(text[end]);
                    end++;
                }

                if (end >= text.Length)
                {
                    throw new FormatException("Unterminated string literal.");
                }

                tokens.Add(new Token(TokenKind.String, builder.ToString()));
                index = end + 1;
                continue;
            }

            if (char.IsAsciiDigit(current) || (current == '-' && index + 1 < text.Length && char.IsAsciiDigit(text[index + 1])
                && (tokens.Count == 0 || tokens[^1].Kind is TokenKind.Operator or TokenKind.Open)))
            {
                var end = index + 1;
                while (end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] == '.'))
                {
                    end++;
                }

                tokens.Add(new Token(TokenKind.Number, text[index..end]));
                index = end;
                continue;
            }

            if (char.IsLetter(current) || current == '_')
            {
                var end = index + 1;
                while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '_' or '.'))
                {
                    end++;
                }

                tokens.Add(new Token(TokenKind.Identifier, text[index..end]));
                index = end;
                continue;
            }

            if (current == '(')
            {
                tokens.Add(new Token(TokenKind.Open, "("));
                index++;
                continue;
            }

            if (current == ')')
            {
                tokens.Add(new Token(TokenKind.Close, ")"));
                index++;
                continue;
            }

            var two = index + 1 < text.Length ? text.Substring(index, 2) : string.Empty;
            if (two is "==" or "!=" or "<=" or ">=" or "&&" or "||")
            {
                tokens.Add(new Token(TokenKind.Operator, two));
                index += 2;
                continue;
            }

            if (current is '<' or '>' or '=' or '!')
            {
                tokens.Add(new Token(TokenKind.Operator, current.ToString()));
                index++;
                continue;
            }

            throw new FormatException($"Unsupported character '{current}'.");
        }

        return tokens;
    }

    private enum TokenKind
    {
        Identifier,
        Number,
        String,
        Operator,
        Open,
        Close,
    }

    private readonly record struct Token(TokenKind Kind, string Text);

    private sealed class Parser(List<Token> tokens, IReadOnlyDictionary<string, JsonElement> variables)
    {
        private int _position;

        public void ExpectEnd()
        {
            if (_position != tokens.Count)
            {
                throw new FormatException($"Unexpected '{tokens[_position].Text}'.");
            }
        }

        public Value ParseExpression()
        {
            var left = ParseAnd();
            while (Accept("||") || AcceptWord("or"))
            {
                var right = ParseAnd();
                left = Value.FromBool(left.AsBool() || right.AsBool());
            }

            return left;
        }

        private Value ParseAnd()
        {
            var left = ParseNot();
            while (Accept("&&") || AcceptWord("and"))
            {
                var right = ParseNot();
                left = Value.FromBool(left.AsBool() && right.AsBool());
            }

            return left;
        }

        private Value ParseNot()
        {
            if (Accept("!") || AcceptWord("not"))
            {
                return Value.FromBool(!ParseNot().AsBool());
            }

            return ParseComparison();
        }

        private Value ParseComparison()
        {
            var left = ParseOperand();
            if (_position < tokens.Count && tokens[_position].Kind == TokenKind.Operator
                && tokens[_position].Text is "==" or "!=" or "=" or "<" or "<=" or ">" or ">=")
            {
                var op = tokens[_position++].Text;
                var right = ParseOperand();
                return Value.FromBool(Value.Compare(left, op, right));
            }

            return left;
        }

        private Value ParseOperand()
        {
            if (_position >= tokens.Count)
            {
                throw new FormatException("Unexpected end of expression.");
            }

            var token = tokens[_position++];
            switch (token.Kind)
            {
                case TokenKind.Open:
                    var inner = ParseExpression();
                    if (!Accept(")"))
                    {
                        throw new FormatException("Missing ')'.");
                    }

                    return inner;
                case TokenKind.String:
                    return Value.FromString(token.Text);
                case TokenKind.Number:
                    return double.TryParse(token.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                        ? Value.FromNumber(number)
                        : throw new FormatException($"Invalid number '{token.Text}'.");
                case TokenKind.Identifier:
                    return token.Text switch
                    {
                        "true" => Value.FromBool(true),
                        "false" => Value.FromBool(false),
                        "null" => Value.Null,
                        _ => Resolve(token.Text),
                    };
                default:
                    throw new FormatException($"Unexpected '{token.Text}'.");
            }
        }

        private Value Resolve(string path)
        {
            var segments = path.Split('.');
            if (!variables.TryGetValue(segments[0], out var element))
            {
                throw new FormatException($"Variable '{segments[0]}' is not defined.");
            }

            foreach (var segment in segments.AsSpan(1))
            {
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element))
                {
                    throw new FormatException($"Property '{segment}' of '{path}' is not defined.");
                }
            }

            return Value.FromJson(element);
        }

        private bool Accept(string text)
        {
            if (_position < tokens.Count && tokens[_position].Kind is TokenKind.Operator or TokenKind.Close
                && tokens[_position].Text == text)
            {
                _position++;
                return true;
            }

            return false;
        }

        private bool AcceptWord(string word)
        {
            if (_position < tokens.Count && tokens[_position].Kind == TokenKind.Identifier && tokens[_position].Text == word)
            {
                _position++;
                return true;
            }

            return false;
        }
    }

    private readonly record struct Value(JsonValueKind Kind, bool Boolean, double Number, string? Text, JsonElement Element)
    {
        public static Value Null => new(JsonValueKind.Null, false, 0, null, default);

        public static Value FromBool(bool value) => new(value ? JsonValueKind.True : JsonValueKind.False, value, 0, null, default);

        public static Value FromNumber(double value) => new(JsonValueKind.Number, false, value, null, default);

        public static Value FromString(string value) => new(JsonValueKind.String, false, 0, value, default);

        public static Value FromJson(JsonElement element) => element.ValueKind switch
        {
            JsonValueKind.True => FromBool(true),
            JsonValueKind.False => FromBool(false),
            JsonValueKind.Null or JsonValueKind.Undefined => Null,
            JsonValueKind.Number => FromNumber(element.GetDouble()),
            JsonValueKind.String => FromString(element.GetString()!),
            _ => new(element.ValueKind, false, 0, null, element),
        };

        public static bool Compare(Value left, string op, Value right)
        {
            if (op is "==" or "=" or "!=")
            {
                var equal = Equal(left, right);
                return op == "!=" ? !equal : equal;
            }

            if (left.Kind == JsonValueKind.Number && right.Kind == JsonValueKind.Number)
            {
                return Ordered(left.Number.CompareTo(right.Number), op);
            }

            if (left.Kind == JsonValueKind.String && right.Kind == JsonValueKind.String)
            {
                return Ordered(string.CompareOrdinal(left.Text, right.Text), op);
            }

            throw new FormatException($"Cannot order {left.Kind} and {right.Kind}.");
        }

        public bool AsBool() => Kind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new FormatException($"Expected a boolean but found {Kind}."),
        };

        public JsonElement ToJson() => Kind switch
        {
            JsonValueKind.True or JsonValueKind.False => SimulationValue.From(Boolean),
            JsonValueKind.Number => SimulationValue.From(Number),
            JsonValueKind.String => SimulationValue.From(Text),
            JsonValueKind.Null => SimulationValue.Null,
            _ => Element,
        };

        private static bool Equal(Value left, Value right)
        {
            var leftBool = left.Kind is JsonValueKind.True or JsonValueKind.False;
            var rightBool = right.Kind is JsonValueKind.True or JsonValueKind.False;
            if (leftBool && rightBool)
            {
                return left.Boolean == right.Boolean;
            }

            if (left.Kind != right.Kind)
            {
                if (left.Kind == JsonValueKind.Null || right.Kind == JsonValueKind.Null)
                {
                    return false;
                }

                throw new FormatException($"Cannot compare {left.Kind} and {right.Kind}.");
            }

            return left.Kind switch
            {
                JsonValueKind.Null => true,
                JsonValueKind.Number => left.Number.Equals(right.Number),
                JsonValueKind.String => string.Equals(left.Text, right.Text, StringComparison.Ordinal),
                _ => JsonElement.DeepEquals(left.Element, right.Element),
            };
        }

        private static bool Ordered(int comparison, string op) => op switch
        {
            "<" => comparison < 0,
            "<=" => comparison <= 0,
            ">" => comparison > 0,
            ">=" => comparison >= 0,
            _ => throw new FormatException($"Unknown operator '{op}'."),
        };
    }
}
