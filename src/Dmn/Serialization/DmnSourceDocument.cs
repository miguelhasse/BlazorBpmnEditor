using System.Text;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>Immutable original XML retained for loss-aware fidelity export.</summary>
public sealed class DmnSourceDocument
{
    private readonly byte[] _originalBytes;

    internal DmnSourceDocument(
        byte[] originalBytes,
        string originalXml,
        Encoding encoding,
        byte[] preamble,
        object identity,
        XDocument parsed,
        DmnDocument originalModel,
        IReadOnlyDictionary<string, DmnSourceElement> elements,
        IReadOnlyDictionary<XElement, DmnSourceElement> locations)
    {
        _originalBytes = (byte[])originalBytes.Clone();
        OriginalXml = originalXml;
        Encoding = encoding;
        Preamble = (byte[])preamble.Clone();
        Identity = identity;
        Parsed = parsed;
        OriginalModel = originalModel;
        Elements = elements;
        Locations = locations;
    }

    /// <summary>Original decoded XML, including whitespace, comments, and lexical content.</summary>
    public string OriginalXml { get; }

    /// <summary>Returns a copy of the exact imported bytes, including any byte-order mark.</summary>
    public byte[] GetOriginalBytes() => (byte[])_originalBytes.Clone();

    /// <summary>Returns original element XML for a source-backed node, or null for a new node.</summary>
    public string? GetOriginalElementXml(DmnElementHandle handle) =>
        Elements.TryGetValue(handle.ToString(), out var element) ? OriginalXml[element.Start..element.End] : null;

    /// <summary>Resolves a prefix in the original context of a source-backed model node.</summary>
    /// <param name="handle">The node's transient handle.</param>
    /// <param name="prefix">A namespace prefix, or an empty string for the default namespace.</param>
    /// <returns>The original namespace URI, or null when the handle or prefix is not present.</returns>
    public string? GetNamespaceUri(DmnElementHandle handle, string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        if (!Elements.TryGetValue(handle.ToString(), out var element)) return null;
        return prefix.Length == 0
            ? element.Element.GetDefaultNamespace().NamespaceName
            : element.Element.GetNamespaceOfPrefix(prefix)?.NamespaceName;
    }

    internal Encoding Encoding { get; }

    internal byte[] Preamble { get; }

    internal object Identity { get; }

    internal XDocument Parsed { get; }

    internal DmnDocument OriginalModel { get; }

    internal IReadOnlyDictionary<string, DmnSourceElement> Elements { get; }

    internal IReadOnlyDictionary<XElement, DmnSourceElement> Locations { get; }
}
