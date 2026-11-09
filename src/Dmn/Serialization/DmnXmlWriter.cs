using System.Collections.Immutable;
using System.Text;
using System.Xml;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>Writes source-backed edits without rewriting unrelated XML, or creates new DMN XML.</summary>
public static class DmnXmlWriter
{
    /// <summary>
    /// Exports a document. Imported documents use fidelity mode; new documents use canonical
    /// DMN 1.6 XML. Unsafe or unsupported changes are refused with diagnostics and no bytes.
    /// </summary>
    public static DmnExportResult Write(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        try
        {
            var current = DmnXmlProjection.Create(document);
            EnsureUniqueHandlesAndSource(current, document.Source?.Identity);
            if (document.Source is not { } source)
            {
                var text = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + DmnXmlRenderer.Render(current, null) + "\n";
                var bytes = new UTF8Encoding(false, true).GetBytes(text);
                ValidateOutput(bytes, current);
                return new DmnExportResult(bytes, []);
            }

            var original = DmnXmlProjection.Original(source);
            var writer = new DmnFidelityWriter(source);
            var result = writer.Write(original, current);
            var output = string.Equals(result, source.OriginalXml, StringComparison.Ordinal)
                ? source.GetOriginalBytes()
                : DmnXmlEncoding.Encode(result, source.Encoding, source.Preamble);
            ValidateOutput(output, current);
            return new DmnExportResult(output, writer.Diagnostics.ToImmutableArray());
        }
        catch (DmnProjectionException exception)
        {
            return Failure(exception.Message, exception.Handle);
        }
        catch (Exception exception) when (exception is DmnXmlException or XmlException
            or EncoderFallbackException or ArgumentException or InvalidOperationException)
        {
            return Failure($"The document cannot be exported safely: {exception.Message}", null);
        }
    }

    /// <summary>Writes output only after a complete export succeeds, leaving the stream open.</summary>
    public static DmnExportResult Write(DmnDocument document, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        var result = Write(document);
        if (result.Bytes is { } bytes) destination.Write(bytes);
        return result;
    }

    private static void ValidateOutput(byte[] bytes, DmnXmlNode expected)
    {
        if (bytes.Length > DmnXmlReader.MaximumBytes)
        {
            throw new DmnProjectionException("The exported document exceeds the safe input size limit.");
        }

        // A preserved duplicate can become active after an edit even when the XML remains well formed.
        var parsed = DmnXmlReader.Read(bytes.AsMemory()).Document;
        var pending = new Stack<(DmnXmlNode Expected, DmnXmlNode Actual)>();
        pending.Push((expected, DmnXmlProjection.Create(parsed)));
        while (pending.TryPop(out var pair))
        {
            var (wanted, actual) = pair;
            if (wanted.Name != actual.Name
                || wanted.IsText != actual.IsText
                || wanted.Text != actual.Text
                || !SameOpaqueContent(wanted.Opaque, actual.Opaque)
                || wanted.Attributes.Count != actual.Attributes.Count
                || wanted.Attributes.Any(attribute => !actual.Attributes.TryGetValue(attribute.Key, out var value) || attribute.Value != value)
                || wanted.Groups.Count != actual.Groups.Count)
            {
                throw new DmnProjectionException(
                    "The exported XML would not retain the requested modeled content.", wanted.Handle);
            }

            for (var index = 0; index < wanted.Groups.Count; index++)
            {
                var left = wanted.Groups[index];
                var right = actual.Groups[index];
                if (left.Name != right.Name || left.Children.Count != right.Children.Count)
                {
                    throw new DmnProjectionException(
                        "The exported XML would not retain the requested modeled content.", wanted.Handle);
                }

                for (var child = 0; child < left.Children.Count; child++)
                {
                    pending.Push((left.Children[child], right.Children[child]));
                }
            }
        }
    }

    private static bool SameOpaqueContent(object? expected, object? actual) => (expected, actual) switch
    {
        (null, null) => true,
        (DmnOpaqueElement left, DmnOpaqueElement right) =>
            (left with { Handle = right.Handle, SourceIdentity = right.SourceIdentity, SourceHandle = right.SourceHandle }) == right,
        (DmnOpaqueExpression left, DmnOpaqueExpression right) =>
            (left with { Handle = right.Handle, SourceIdentity = right.SourceIdentity, SourceHandle = right.SourceHandle }) == right,
        _ => false,
    };

    private static void EnsureUniqueHandlesAndSource(DmnXmlNode root, object? sourceIdentity)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<DmnXmlNode>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            if (!seen.Add(node.Key))
            {
                throw new DmnProjectionException("Transient handles must be unique within a document.", node.Handle);
            }

            if (node.SourceIdentity is not null && !ReferenceEquals(node.SourceIdentity, sourceIdentity))
            {
                throw new DmnProjectionException(
                    "A source-backed element cannot be exported without its original document.", node.Handle);
            }

            foreach (var group in node.Groups)
            {
                foreach (var child in group.Children) pending.Push(child);
            }
        }
    }

    private static DmnExportResult Failure(string message, DmnElementHandle? handle) =>
        new(null, [new DmnInterchangeDiagnostic("DMN_EXPORT_UNSAFE", DmnDiagnosticSeverity.Error, message, handle)]);
}
