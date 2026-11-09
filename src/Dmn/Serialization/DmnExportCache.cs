using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>
/// Reuses the export of the most recent immutable documents, so one edit does not serialize the same snapshot
/// for command safety, session verification and the next command's baseline.
/// </summary>
internal static class DmnExportCache
{
    private static readonly Lock Sync = new();
    private static (WeakReference<DmnDocument> Document, DmnExportResult Result)? _latest;
    private static (WeakReference<DmnDocument> Document, DmnExportResult Result)? _previous;

    internal static DmnExportResult Write(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        lock (Sync)
        {
            if (Matches(_latest, document)) return _latest!.Value.Result;
            if (Matches(_previous, document))
            {
                (_latest, _previous) = (_previous, _latest);
                return _latest!.Value.Result;
            }
        }

        var result = DmnXmlWriter.Write(document);
        lock (Sync)
        {
            _previous = _latest;
            _latest = (new WeakReference<DmnDocument>(document), result);
        }

        return result;
    }

    private static bool Matches((WeakReference<DmnDocument> Document, DmnExportResult Result)? entry, DmnDocument document) =>
        entry is { } value && value.Document.TryGetTarget(out var cached) && ReferenceEquals(cached, document);
}
