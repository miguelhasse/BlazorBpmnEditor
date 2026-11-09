namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>A host's response to a DMN document read.</summary>
/// <param name="Status">Whether the document was found.</param>
/// <param name="Content">The original XML bytes when found.</param>
/// <param name="Revision">The opaque authoring revision when found.</param>
/// <param name="Detail">Optional host-provided failure detail.</param>
public sealed record DmnDocumentReadResult(
    DmnDocumentReadStatus Status,
    ReadOnlyMemory<byte>? Content = null,
    string? Revision = null,
    string? Detail = null);
