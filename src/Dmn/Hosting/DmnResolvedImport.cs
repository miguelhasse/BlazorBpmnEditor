namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>A host-resolved imported document and its distinct document identity.</summary>
/// <param name="DocumentId">The opaque identity understood by the host.</param>
/// <param name="NamespaceUri">The imported model's declared namespace.</param>
/// <param name="Content">The original imported document bytes.</param>
/// <param name="Revision">An optional opaque host revision, unrelated to a deployment version.</param>
public sealed record DmnResolvedImport(
    string DocumentId,
    string NamespaceUri,
    ReadOnlyMemory<byte> Content,
    string? Revision = null);
