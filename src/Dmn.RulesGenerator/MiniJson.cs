using System.Globalization;
using System.Text;

namespace Hasseware.AspNetCore.Components.Dmn.RulesGenerator;

internal static class MiniJson
{
    public static object? Parse(string json)
    {
        try
        {
            var index = 0;
            var value = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            return index == json.Length ? value : null;
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or FormatException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static object? ParseValue(string json, ref int index)
    {
        SkipWhitespace(json, ref index);
        if (index >= json.Length)
        {
            throw new FormatException("Unexpected end of JSON.");
        }

        return json[index] switch
        {
            '{' => ParseObject(json, ref index),
            '[' => ParseArray(json, ref index),
            '"' => ParseString(json, ref index),
            't' => ParseLiteral(json, ref index, "true", true),
            'f' => ParseLiteral(json, ref index, "false", false),
            'n' => ParseLiteral(json, ref index, "null", null),
            _ => ParseNumber(json, ref index),
        };
    }

    private static Dictionary<string, object?> ParseObject(string json, ref int index)
    {
        var result = new Dictionary<string, object?>();
        index++;
        SkipWhitespace(json, ref index);
        if (Take(json, ref index, '}'))
        {
            return result;
        }

        while (true)
        {
            SkipWhitespace(json, ref index);
            if (index >= json.Length || json[index] != '"')
            {
                throw new FormatException("Expected an object key.");
            }

            var key = ParseString(json, ref index);
            SkipWhitespace(json, ref index);
            Require(json, ref index, ':');
            result[key] = ParseValue(json, ref index);
            SkipWhitespace(json, ref index);
            if (Take(json, ref index, '}'))
            {
                return result;
            }

            Require(json, ref index, ',');
        }
    }

    private static List<object?> ParseArray(string json, ref int index)
    {
        var result = new List<object?>();
        index++;
        SkipWhitespace(json, ref index);
        if (Take(json, ref index, ']'))
        {
            return result;
        }

        while (true)
        {
            result.Add(ParseValue(json, ref index));
            SkipWhitespace(json, ref index);
            if (Take(json, ref index, ']'))
            {
                return result;
            }

            Require(json, ref index, ',');
        }
    }

    private static string ParseString(string json, ref int index)
    {
        Require(json, ref index, '"');
        var result = new StringBuilder();
        while (index < json.Length && json[index] != '"')
        {
            var current = json[index++];
            if (current != '\\')
            {
                result.Append(current);
                continue;
            }

            if (index >= json.Length)
            {
                throw new FormatException("Incomplete string escape.");
            }

            var escaped = json[index++];
            result.Append(escaped switch
            {
                '"' => '"',
                '\\' => '\\',
                '/' => '/',
                'b' => '\b',
                'f' => '\f',
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                'u' => ParseUnicode(json, ref index),
                _ => throw new FormatException("Invalid string escape."),
            });
        }

        Require(json, ref index, '"');
        return result.ToString();
    }

    private static char ParseUnicode(string json, ref int index)
    {
        if (json.Length - index < 4)
        {
            throw new FormatException("Incomplete Unicode escape.");
        }

        var value = int.Parse(json.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        index += 4;
        return (char)value;
    }

    private static double ParseNumber(string json, ref int index)
    {
        var start = index;
        while (index < json.Length && (char.IsDigit(json[index]) || json[index] is '-' or '+' or '.' or 'e' or 'E'))
        {
            index++;
        }

        if (start == index)
        {
            throw new FormatException("Expected a JSON value.");
        }

        return double.Parse(json.Substring(start, index - start), CultureInfo.InvariantCulture);
    }

    private static object? ParseLiteral(string json, ref int index, string literal, object? value)
    {
        if (index + literal.Length > json.Length || json.Substring(index, literal.Length) != literal)
        {
            throw new FormatException("Invalid JSON literal.");
        }

        index += literal.Length;
        return value;
    }

    private static bool Take(string json, ref int index, char value)
    {
        if (index < json.Length && json[index] == value)
        {
            index++;
            return true;
        }

        return false;
    }

    private static void Require(string json, ref int index, char value)
    {
        if (!Take(json, ref index, value))
        {
            throw new FormatException($"Expected '{value}'.");
        }
    }

    private static void SkipWhitespace(string json, ref int index)
    {
        while (index < json.Length && char.IsWhiteSpace(json[index]))
        {
            index++;
        }
    }
}
