using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Bpmn.Demo.Shared.Dmn;

/// <summary>Coordinates the sample's host revision with a single editable DMN session.</summary>
public sealed class DemoDmnWorkspace : IDisposable
{
    private readonly IDmnDocumentHost _host;
    private DmnDocument _savedDocument;
    private int _saveInProgress;

    public DemoDmnWorkspace(IDmnDocumentHost host, DmnDocument document, string sourceIdentity, string sourceRevision)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(document);
        _host = host;
        _savedDocument = document;
        Session = new DmnEditorSession(document, sourceIdentity, sourceRevision);
    }

    public DmnEditorSession Session { get; }

    public bool IsDirty => !ReferenceEquals(_savedDocument, Session.Document);

    public async Task<DemoDmnSaveOutcome> SaveAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.CompareExchange(ref _saveInProgress, 1, 0) != 0)
        {
            return new(DemoDmnSaveStatus.Busy);
        }

        try
        {
            var guard = Session.CaptureGuard();
            if (guard.IsReadOnly) return new(DemoDmnSaveStatus.ReadOnly);
            var document = Session.Document;
            if (!Session.IsCurrent(guard)) return new(DemoDmnSaveStatus.Stale);

            var export = DmnXmlWriter.Write(document);
            if (!export.Success)
            {
                return new(DemoDmnSaveStatus.ExportRejected, Export: export);
            }

            var saved = await DmnDocumentHosting.SaveAsync(
                _host, guard.SourceIdentity, export.Bytes!, guard.SourceRevision, cancellationToken).ConfigureAwait(true);
            if (saved.Status != DmnDocumentSaveStatus.Saved)
            {
                return new(saved.Status switch
                {
                    DmnDocumentSaveStatus.Conflict => DemoDmnSaveStatus.Conflict,
                    DmnDocumentSaveStatus.NotFound => DemoDmnSaveStatus.NotFound,
                    DmnDocumentSaveStatus.Forbidden => DemoDmnSaveStatus.Forbidden,
                    _ => DemoDmnSaveStatus.Unavailable,
                }, saved.Detail, export);
            }

            DmnSessionGuard current;
            try
            {
                current = Session.CaptureGuard();
            }
            catch (ObjectDisposedException)
            {
                return new(DemoDmnSaveStatus.SavedDetached, Export: export);
            }

            if (current.Generation != guard.Generation
                || !string.Equals(current.SourceIdentity, guard.SourceIdentity, StringComparison.Ordinal)
                || !string.Equals(current.SourceRevision, guard.SourceRevision, StringComparison.Ordinal)
                || !Session.TrySetSourceRevision(current, saved.Revision))
            {
                return new(DemoDmnSaveStatus.SavedDetached, Export: export);
            }

            _savedDocument = document;
            return new(ReferenceEquals(document, Session.Document)
                ? DemoDmnSaveStatus.Saved : DemoDmnSaveStatus.SavedEarlierSnapshot, Export: export);
        }
        finally
        {
            Interlocked.Exchange(ref _saveInProgress, 0);
        }
    }

    public async Task<DemoDmnReloadOutcome> ReloadAsync(CancellationToken cancellationToken = default)
    {
        var guard = Session.CaptureGuard();
        var read = await DmnDocumentHosting.OpenAsync(_host, guard.SourceIdentity, cancellationToken).ConfigureAwait(true);
        if (read.Status != DmnDocumentReadStatus.Found)
        {
            return new(read.Status, Detail: read.Detail);
        }

        var imported = DmnXmlReader.Read(read.Content!.Value);
        if (!Session.TryReset(guard, imported.Document, guard.SourceIdentity, read.Revision))
        {
            return new(DmnDocumentReadStatus.Found, IsStale: true);
        }

        _savedDocument = imported.Document;
        return new(DmnDocumentReadStatus.Found, Import: imported);
    }

    public bool ReplaceDraft(DmnImportResult imported, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(imported);
        ArgumentNullException.ThrowIfNull(guard);
        return !guard.IsReadOnly
            && Session.TryReset(guard, imported.Document, guard.SourceIdentity, guard.SourceRevision);
    }

    public void Dispose() => Session.Dispose();
}

public enum DemoDmnSaveStatus
{
    Saved,
    SavedEarlierSnapshot,
    SavedDetached,
    ExportRejected,
    Conflict,
    NotFound,
    Forbidden,
    Unavailable,
    ReadOnly,
    Stale,
    Busy,
}

public sealed record DemoDmnSaveOutcome(
    DemoDmnSaveStatus Status,
    string? Detail = null,
    DmnExportResult? Export = null);

public sealed record DemoDmnReloadOutcome(
    DmnDocumentReadStatus Status,
    bool IsStale = false,
    string? Detail = null,
    DmnImportResult? Import = null);
