using System.Security.Cryptography;
using System.Xml;
using System.Xml.Schema;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Compiles the exact formal DMN 1.6 schema chain supplied by the host.</summary>
/// <remarks>
/// Schema bytes are not bundled. The host must obtain and use them under the applicable terms.
/// The compiler verifies their published hashes and never fetches schema imports.
/// </remarks>
public static class Dmn16SchemaSet
{
    /// <summary>The formal DMN 1.6 model namespace.</summary>
    public const string ModelNamespace = "https://www.omg.org/spec/DMN/20240513/MODEL/";

    private const string DiagramNamespace = "https://www.omg.org/spec/DMN/20230324/DMNDI/";
    private const string DcNamespace = "http://www.omg.org/spec/DMN/20180521/DC/";
    private const string DiNamespace = "http://www.omg.org/spec/DMN/20180521/DI/";

    /// <summary>Compiles the pinned schema chain from caller-supplied bytes without network access.</summary>
    /// <param name="dmn16">The exact formal DMN16.xsd bytes.</param>
    /// <param name="dmnDi15">The exact formal DMNDI15.xsd bytes.</param>
    /// <param name="dc">The exact formal DC.xsd bytes.</param>
    /// <param name="di">The exact formal DI.xsd bytes.</param>
    /// <returns>A compiled schema set suitable for <see cref="DmnXmlSchemaValidation"/>.</returns>
    /// <exception cref="ArgumentException">A supplied file does not match the pinned SHA-256 hash.</exception>
    public static XmlSchemaSet Create(
        ReadOnlyMemory<byte> dmn16,
        ReadOnlyMemory<byte> dmnDi15,
        ReadOnlyMemory<byte> dc,
        ReadOnlyMemory<byte> di)
    {
        VerifyHash(dmn16, "DMN16.xsd", "861483990d3df4c771c16e8516bc36a5120ee2051decc1146fcb18e4f0a4a318");
        VerifyHash(dmnDi15, "DMNDI15.xsd", "6e78fe9621d7360c96609523afef3da5ba4fee6a2ad53ec4cd12d126c7795c50");
        VerifyHash(dc, "DC.xsd", "9f57b8e99b00163a65dfaf5de2a3e3ea4be041a1bb23228044c50693334d59e6");
        VerifyHash(di, "DI.xsd", "73a5908426f12021da85c9cce74ae70db5ddac1ebe9c9d28d8495f34bea60f07");

        var schemas = new XmlSchemaSet { XmlResolver = null };
        Add(schemas, DcNamespace, dc);
        Add(schemas, DiNamespace, di);
        Add(schemas, DiagramNamespace, dmnDi15);
        Add(schemas, ModelNamespace, dmn16);
        schemas.Compile();
        return schemas;
    }

    private static void VerifyHash(ReadOnlyMemory<byte> bytes, string name, string expected)
    {
        var actual = Convert.ToHexString(SHA256.HashData(bytes.Span));
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The supplied {name} does not match the pinned DMN schema hash.");
        }
    }

    private static void Add(XmlSchemaSet schemas, string targetNamespace, ReadOnlyMemory<byte> bytes)
    {
        using var stream = new MemoryStream(bytes.ToArray(), writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        });
        schemas.Add(targetNamespace, reader);
    }
}
