using System.Collections.Immutable;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>Securely reads formal DMN 1.6 XML without fetching imports or resolving entities.</summary>
public static class DmnXmlReader
{
    /// <summary>Maximum accepted source size in bytes.</summary>
    public const int MaximumBytes = 16 * 1024 * 1024;

    /// <summary>Maximum element nesting depth.</summary>
    public const int MaximumDepth = 256;

    /// <summary>Reads exact source bytes, retaining them for no-op export.</summary>
    /// <param name="xml">The complete XML bytes.</param>
    /// <returns>The imported model and diagnostics.</returns>
    /// <exception cref="DmnXmlException">The XML is unsafe, malformed, too large, or unsupported.</exception>
    public static DmnImportResult Read(ReadOnlyMemory<byte> xml)
    {
        if (xml.Length > MaximumBytes) throw new DmnXmlException("The DMN document exceeds the input size limit.");
        var bytes = xml.ToArray();

        try
        {
            var (text, encoding, preamble) = DmnXmlEncoding.Decode(bytes);
            EnsureSafeDepth(bytes);
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = XmlReader.Create(stream, CreateSettings());
            var parsed = XDocument.Load(reader, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
            CheckVersion(parsed);
            var locations = DmnXmlLexicalScanner.Scan(text, parsed);
            var context = new DmnReadContext(text, locations);
            var document = context.Read(parsed.Root!);
            var source = new DmnSourceDocument(bytes, text, encoding, preamble, context.SourceIdentity, parsed, document, context.Elements, locations);
            return new DmnImportResult(document with { Source = source }, context.Diagnostics.ToImmutableArray());
        }
        catch (DmnXmlException)
        {
            throw;
        }
        catch (Exception exception) when (exception is XmlException or DecoderFallbackException or EncoderFallbackException or ArgumentException or NotSupportedException)
        {
            throw new DmnXmlException("The DMN document is not safe, well-formed XML in a supported encoding.", exception);
        }
    }

    /// <summary>Reads a stream from its current position without closing it.</summary>
    /// <param name="stream">Source stream, which need not be seekable.</param>
    /// <returns>The imported model and diagnostics.</returns>
    public static DmnImportResult Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + count > MaximumBytes) throw new DmnXmlException("The DMN document exceeds the input size limit.");
            buffer.Write(chunk, 0, count);
        }

        return Read(buffer.ToArray().AsMemory());
    }

    /// <summary>
    /// Reads XML text. Exact byte preservation applies to the encoding produced from this text,
    /// not to bytes that may have existed before the caller decoded it.
    /// </summary>
    public static DmnImportResult Read(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        if (xml.Length > MaximumBytes) throw new DmnXmlException("The DMN document exceeds the input size limit.");
        try
        {
            return Read(DmnXmlEncoding.EncodeString(xml).AsMemory());
        }
        catch (Exception exception) when (exception is EncoderFallbackException or ArgumentException or NotSupportedException)
        {
            throw new DmnXmlException("The XML text declares an unsupported encoding.", exception);
        }
    }

    private static XmlReaderSettings CreateSettings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = MaximumBytes,
        IgnoreComments = false,
        IgnoreProcessingInstructions = false,
        IgnoreWhitespace = false,
        CloseInput = false,
    };

    private static void EnsureSafeDepth(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, CreateSettings());
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Depth >= MaximumDepth)
            {
                throw new DmnXmlException($"The DMN document exceeds the maximum element depth of {MaximumDepth}.");
            }
        }
    }

    private static void CheckVersion(XDocument document)
    {
        var root = document.Root;
        if (root is null || root.Name.LocalName != "definitions")
        {
            throw new DmnXmlException("The XML root is not a DMN definitions element.");
        }

        if (root.Name.NamespaceName != DmnNamespaces.Model)
        {
            throw new DmnUnsupportedVersionException(root.Name.NamespaceName);
        }

        foreach (var element in document.Descendants())
        {
            var uri = element.Name.NamespaceName;
            if (uri.Contains("www.omg.org/spec/DMN/", StringComparison.Ordinal)
                && ((uri.EndsWith("/MODEL/", StringComparison.Ordinal) && uri != DmnNamespaces.Model)
                    || (uri.EndsWith("/DMNDI/", StringComparison.Ordinal) && uri != DmnNamespaces.Diagram)
                    || (uri.EndsWith("/DI/", StringComparison.Ordinal) && uri != DmnNamespaces.DiagramInterchange)
                    || (uri.EndsWith("/DC/", StringComparison.Ordinal) && uri != DmnNamespaces.DiagramCommon)))
            {
                throw new DmnUnsupportedVersionException(uri);
            }
        }
    }
}
