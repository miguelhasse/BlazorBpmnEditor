namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Optional host-owned access to DMN document bytes and authoring revisions.</summary>
/// <remarks>
/// The host is responsible for authorization and for making revision checks atomic with writes.
/// A storage revision is opaque and must not be interpreted as a deployed decision version.
/// Editors can also operate without this interface using caller-supplied documents and callbacks.
/// </remarks>
public interface IDmnDocumentHost
{
    /// <summary>Opens a DMN document.</summary>
    /// <param name="documentId">An opaque identity understood by the host.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The bytes and revision, or an explicit failure status.</returns>
    public ValueTask<DmnDocumentReadResult> OpenAsync(string documentId, CancellationToken cancellationToken = default);

    /// <summary>Saves XML only if the stored revision matches the expected revision.</summary>
    /// <param name="documentId">An opaque identity understood by the host.</param>
    /// <param name="content">The DMN XML bytes to save.</param>
    /// <param name="expectedRevision">
    /// The revision read by the caller, or null for a create-only write that must not overwrite an existing document.
    /// </param>
    /// <param name="cancellationToken">Requests cancellation of the write.</param>
    /// <returns>The new revision or an explicit conflict or failure.</returns>
    /// <remarks>
    /// A host must compare and write atomically. Cancellation or transport failure can leave the outcome
    /// of an in-flight write unknown; a caller must re-read before retrying rather than assume no write occurred.
    /// </remarks>
    public ValueTask<DmnDocumentSaveResult> SaveAsync(
        string documentId,
        ReadOnlyMemory<byte> content,
        string? expectedRevision,
        CancellationToken cancellationToken = default);
}
