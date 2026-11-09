using Hasseware.AspNetCore.Components.Dmn.Hosting;

namespace Bpmn.Demo.Shared.Dmn;

/// <summary>Page-lifetime example host; documents are not saved beyond this browser session.</summary>
public sealed class DemoDmnDocumentHost : IDmnDocumentHost
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, StoredDocument> _documents = new(StringComparer.Ordinal);

    public DemoDmnDocumentHost()
    {
    }

    public DemoDmnDocumentHost(string documentId, ReadOnlyMemory<byte> content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        if (content.IsEmpty) throw new ArgumentException("The initial DMN document cannot be empty.", nameof(content));
        _documents.Add(documentId, new StoredDocument(content.ToArray(), NewRevision()));
    }

    public ValueTask<DmnDocumentReadResult> OpenAsync(string documentId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(_documents.TryGetValue(documentId, out var document)
                ? new DmnDocumentReadResult(DmnDocumentReadStatus.Found, document.Content.ToArray(), document.Revision)
                : new DmnDocumentReadResult(DmnDocumentReadStatus.NotFound));
        }
    }

    public ValueTask<DmnDocumentSaveResult> SaveAsync(
        string documentId,
        ReadOnlyMemory<byte> content,
        string? expectedRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        if (content.IsEmpty) throw new ArgumentException("The DMN document cannot be empty.", nameof(content));
        if (expectedRevision is not null && string.IsNullOrWhiteSpace(expectedRevision))
        {
            throw new ArgumentException("A revision must be nonempty or null for create-only.", nameof(expectedRevision));
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_documents.TryGetValue(documentId, out var existing))
            {
                if (!string.Equals(existing.Revision, expectedRevision, StringComparison.Ordinal))
                {
                    return ValueTask.FromResult(new DmnDocumentSaveResult(DmnDocumentSaveStatus.Conflict, existing.Revision));
                }
            }
            else if (expectedRevision is not null)
            {
                return ValueTask.FromResult(new DmnDocumentSaveResult(DmnDocumentSaveStatus.NotFound));
            }

            var revision = NewRevision();
            _documents[documentId] = new StoredDocument(content.ToArray(), revision);
            return ValueTask.FromResult(new DmnDocumentSaveResult(DmnDocumentSaveStatus.Saved, revision));
        }
    }

    private static string NewRevision() => Guid.NewGuid().ToString("N");

    private sealed record StoredDocument(byte[] Content, string Revision);
}
