namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Validates responses from an optional host-managed DMN document source.</summary>
public static class DmnDocumentHosting
{
    /// <summary>Reads a document, retaining a snapshot independent of the host's buffers.</summary>
    /// <param name="host">The host-owned document source.</param>
    /// <param name="documentId">An opaque identity understood by the host.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The host's explicit outcome and copied content when found.</returns>
    public static async ValueTask<DmnDocumentReadResult> OpenAsync(
        IDmnDocumentHost host,
        string documentId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        cancellationToken.ThrowIfCancellationRequested();

        var result = await host.OpenAsync(documentId, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateReadResult(result);
        return result.Status == DmnDocumentReadStatus.Found
            ? result with { Content = result.Content!.Value.ToArray() }
            : result;
    }

    /// <summary>Saves an XML snapshot using an atomic revision condition supplied to the host.</summary>
    /// <param name="host">The host-owned document destination.</param>
    /// <param name="documentId">An opaque identity understood by the host.</param>
    /// <param name="content">The DMN XML bytes to save.</param>
    /// <param name="expectedRevision">The revision to match, or null for create-only.</param>
    /// <param name="cancellationToken">Requests cancellation of the write.</param>
    /// <returns>The host's explicit save outcome.</returns>
    public static async ValueTask<DmnDocumentSaveResult> SaveAsync(
        IDmnDocumentHost host,
        string documentId,
        ReadOnlyMemory<byte> content,
        string? expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        if (content.IsEmpty)
        {
            throw new ArgumentException("DMN XML content cannot be empty.", nameof(content));
        }
        if (expectedRevision is not null && string.IsNullOrWhiteSpace(expectedRevision))
        {
            throw new ArgumentException("A revision must be nonempty or null for create-only.", nameof(expectedRevision));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = await host.SaveAsync(documentId, content.ToArray(), expectedRevision, cancellationToken).ConfigureAwait(false);
        ValidateSaveResult(result);
        return result;
    }

    private static void ValidateReadResult(DmnDocumentReadResult? result)
    {
        if (result is null || !Enum.IsDefined(result.Status))
        {
            throw new InvalidOperationException("The DMN document host returned an invalid read result.");
        }

        if (result.Status == DmnDocumentReadStatus.Found)
        {
            if (result.Content is null || string.IsNullOrWhiteSpace(result.Revision))
            {
                throw new InvalidOperationException("The DMN document host returned a document without content or revision.");
            }
        }
        else if (result.Content is not null || result.Revision is not null)
        {
            throw new InvalidOperationException("The DMN document host returned content for an unsuccessful read.");
        }
    }

    private static void ValidateSaveResult(DmnDocumentSaveResult? result)
    {
        if (result is null || !Enum.IsDefined(result.Status))
        {
            throw new InvalidOperationException("The DMN document host returned an invalid save result.");
        }

        if (result.Status == DmnDocumentSaveStatus.Saved && string.IsNullOrWhiteSpace(result.Revision))
        {
            throw new InvalidOperationException("The DMN document host returned a save without its new revision.");
        }
        if (result.Revision is not null && string.IsNullOrWhiteSpace(result.Revision))
        {
            throw new InvalidOperationException("The DMN document host returned an empty revision.");
        }
        if (result.Status is not (DmnDocumentSaveStatus.Saved or DmnDocumentSaveStatus.Conflict)
            && result.Revision is not null)
        {
            throw new InvalidOperationException("The DMN document host returned a revision for an unsuccessful save.");
        }
    }
}
