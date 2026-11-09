using System.Text;
using System.Text.RegularExpressions;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static partial class DmnXmlEncoding
{
    internal static (string Text, Encoding Encoding, byte[] Preamble) Decode(byte[] bytes)
    {
        var (encoding, preambleLength) = DetectEncoding(bytes);
        var text = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        var roundTrip = encoding.GetBytes(text);
        if (!roundTrip.AsSpan().SequenceEqual(bytes.AsSpan(preambleLength)))
        {
            throw new DmnXmlException("The XML encoding cannot round-trip the original bytes safely.");
        }

        return (text, encoding, bytes.AsSpan(0, preambleLength).ToArray());
    }

    internal static byte[] Encode(string text, Encoding encoding, byte[] preamble)
    {
        var body = encoding.GetBytes(text);
        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    internal static byte[] EncodeString(string xml)
    {
        var match = EncodingDeclaration().Match(xml);
        var encoding = match.Success ? GetEncoding(match.Groups[1].Value) : GetEncoding("utf-8");
        var preamble = encoding.CodePage is 1200 or 1201 or 12000 or 12001 ? encoding.GetPreamble() : [];
        return Encode(xml, encoding, preamble);
    }

    private static (Encoding Encoding, int PreambleLength) DetectEncoding(byte[] bytes)
    {
        ReadOnlySpan<byte> data = bytes;
        if (data.StartsWith((ReadOnlySpan<byte>)[0x00, 0x00, 0xFE, 0xFF])) return (GetEncoding("utf-32BE"), 4);
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE, 0x00, 0x00])) return (GetEncoding("utf-32"), 4);
        if (data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) return (GetEncoding("utf-8"), 3);
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])) return (GetEncoding("utf-16BE"), 2);
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE])) return (GetEncoding("utf-16"), 2);
        if (data.StartsWith((ReadOnlySpan<byte>)[0x00, 0x00, 0x00, 0x3C])) return (GetEncoding("utf-32BE"), 0);
        if (data.StartsWith((ReadOnlySpan<byte>)[0x3C, 0x00, 0x00, 0x00])) return (GetEncoding("utf-32"), 0);
        if (data.Length >= 4 && data[0] == 0x00 && data[1] == 0x3C && data[2] == 0x00) return (GetEncoding("utf-16BE"), 0);
        if (data.Length >= 4 && data[0] == 0x3C && data[1] == 0x00 && data[3] == 0x00) return (GetEncoding("utf-16"), 0);

        var declaration = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 1024));
        var match = EncodingDeclaration().Match(declaration);
        return (GetEncoding(match.Success ? match.Groups[1].Value : "utf-8"), 0);
    }

    private static Encoding GetEncoding(string name) =>
        Encoding.GetEncoding(name, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    [GeneratedRegex(@"^\s*<\?xml\s+[^?]*?\bencoding\s*=\s*['""]([^'""]+)['""]", RegexOptions.CultureInvariant)]
    private static partial Regex EncodingDeclaration();
}
