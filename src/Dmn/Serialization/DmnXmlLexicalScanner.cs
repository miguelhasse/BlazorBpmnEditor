using System.Collections.Immutable;
using System.Xml.Linq;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static class DmnXmlLexicalScanner
{
    internal static IReadOnlyDictionary<XElement, DmnSourceElement> Scan(string xml, XDocument document)
    {
        var tokens = new List<Token>();
        var stack = new Stack<Token>();
        var position = 0;
        while (position < xml.Length)
        {
            var start = xml.IndexOf('<', position);
            if (start < 0) break;

            if (xml.AsSpan(start).StartsWith("<!--", StringComparison.Ordinal))
            {
                position = FindEnd(xml, "-->", start + 4);
                continue;
            }

            if (xml.AsSpan(start).StartsWith("<![CDATA[", StringComparison.Ordinal))
            {
                position = FindEnd(xml, "]]>", start + 9);
                continue;
            }

            if (xml.AsSpan(start).StartsWith("<?", StringComparison.Ordinal))
            {
                position = FindEnd(xml, "?>", start + 2);
                continue;
            }

            if (xml.AsSpan(start).StartsWith("</", StringComparison.Ordinal))
            {
                var end = FindEnd(xml, ">", start + 2);
                var token = stack.Pop();
                token.ClosingStart = start;
                token.End = end;
                position = end;
                continue;
            }

            var current = ReadStartTag(xml, start);
            tokens.Add(current);
            position = current.OpeningEnd;
            if (!current.IsEmpty) stack.Push(current);
        }

        var elements = document.Descendants().ToArray();
        if (stack.Count != 0 || tokens.Count != elements.Length)
        {
            throw new DmnXmlException("The original XML cannot be mapped safely for fidelity export.");
        }

        var result = new Dictionary<XElement, DmnSourceElement>();
        for (var index = 0; index < elements.Length; index++)
        {
            var token = tokens[index];
            var localName = token.Name[(token.Name.LastIndexOf(':') + 1)..];
            if (!string.Equals(elements[index].Name.LocalName, localName, StringComparison.Ordinal))
            {
                throw new DmnXmlException("The original XML element order cannot be mapped safely.");
            }

            result.Add(elements[index], new DmnSourceElement(
                elements[index], token.Start, token.OpeningEnd, token.ClosingStart, token.End,
                token.IsEmpty, token.Name, token.Attributes.ToImmutableArray()));
        }

        return result;
    }

    private static Token ReadStartTag(string xml, int start)
    {
        var position = start + 1;
        var nameStart = position;
        while (position < xml.Length && !char.IsWhiteSpace(xml[position]) && xml[position] is not '/' and not '>') position++;
        var token = new Token(start, xml[nameStart..position]);

        while (position < xml.Length)
        {
            var leadingStart = position;
            while (position < xml.Length && char.IsWhiteSpace(xml[position])) position++;
            if (xml[position] == '>')
            {
                token.OpeningEnd = position + 1;
                return token;
            }

            if (xml[position] == '/')
            {
                token.IsEmpty = true;
                token.OpeningEnd = position + 2;
                token.ClosingStart = position;
                token.End = token.OpeningEnd;
                return token;
            }

            var attributeStart = position;
            while (!char.IsWhiteSpace(xml[position]) && xml[position] != '=') position++;
            var name = xml[attributeStart..position];
            while (char.IsWhiteSpace(xml[position])) position++;
            position++;
            while (char.IsWhiteSpace(xml[position])) position++;
            var quote = xml[position++];
            var valueStart = position;
            while (xml[position] != quote) position++;
            var valueEnd = position++;
            token.Attributes.Add(new DmnSourceAttribute(name, leadingStart, position, valueStart, valueEnd, quote));
        }

        throw new DmnXmlException("The original XML start tag could not be mapped safely.");
    }

    private static int FindEnd(string xml, string marker, int start)
    {
        var end = xml.IndexOf(marker, start, StringComparison.Ordinal);
        if (end < 0) throw new DmnXmlException("The original XML could not be mapped safely.");
        return end + marker.Length;
    }

    private sealed class Token(int start, string name)
    {
        internal int Start { get; } = start;
        internal string Name { get; } = name;
        internal int OpeningEnd { get; set; }
        internal int ClosingStart { get; set; }
        internal int End { get; set; }
        internal bool IsEmpty { get; set; }
        internal List<DmnSourceAttribute> Attributes { get; } = [];
    }
}
