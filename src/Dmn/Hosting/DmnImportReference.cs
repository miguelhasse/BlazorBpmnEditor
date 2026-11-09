namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Identifiers copied from a DMN import without resolving its location as a URL.</summary>
/// <param name="NamespaceUri">The imported model's declared namespace, not the DMN XML vocabulary namespace.</param>
/// <param name="LocationUri">The optional location identifier supplied by the document.</param>
/// <param name="ImportType">The optional import type supplied by the document.</param>
/// <param name="Name">The optional local alias supplied by the document.</param>
public sealed record DmnImportReference(
    string NamespaceUri,
    string? LocationUri = null,
    string? ImportType = null,
    string? Name = null);
