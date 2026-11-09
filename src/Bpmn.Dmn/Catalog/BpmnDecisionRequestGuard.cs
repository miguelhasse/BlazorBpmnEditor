using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Invalidates asynchronous decision work when the BPMN selection or source changes.</summary>
/// <remarks>
/// Own one guard per editor session and dispose it with the editor. Call <see cref="SetSourceRevision"/>
/// whenever the host's opaque authoring revision changes. Use on the editor's synchronization context.
/// A selection change away and back still invalidates an earlier request.
/// </remarks>
public sealed class BpmnDecisionRequestGuard : IDisposable
{
    private readonly BpmnEditorSession _session;
    private BpmnDocument? _document;
    private string[] _selection;
    private bool _isReadOnly;
    private string? _sourceRevision;
    private long _generation;
    private bool _isDisposed;

    /// <summary>Observes the supplied session and optional host revision.</summary>
    public BpmnDecisionRequestGuard(BpmnEditorSession session, string? sourceRevision = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _document = session.EditedDocument;
        _selection = [.. session.State.Selection];
        _isReadOnly = session.State.IsReadOnly;
        _sourceRevision = sourceRevision;
        session.StateChanged += OnStateChanged;
    }

    /// <summary>Captures the single selected element and current document; null for an ambiguous selection.</summary>
    public BpmnDecisionRequest? Capture()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        Synchronize();
        return _document is null || _selection.Length != 1
            ? null
            : new BpmnDecisionRequest(this, _session, _document, _selection[0], _sourceRevision, _generation);
    }

    /// <summary>Updates the host revision and invalidates outstanding requests when it changes.</summary>
    public void SetSourceRevision(string? sourceRevision)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        Synchronize();
        if (string.Equals(_sourceRevision, sourceRevision, StringComparison.Ordinal)) return;
        _sourceRevision = sourceRevision;
        _generation++;
    }

    /// <summary>Invalidates outstanding requests for a host-side context change not represented by the editor.</summary>
    public void Invalidate()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _generation++;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        _generation++;
        _session.StateChanged -= OnStateChanged;
    }

    internal bool IsCurrent(BpmnDecisionRequest request)
    {
        if (_isDisposed) return false;
        Synchronize();
        return request.Generation == _generation
            && ReferenceEquals(request.Document, _session.EditedDocument)
            && _selection.Length == 1
            && string.Equals(request.ElementId, _selection[0], StringComparison.Ordinal);
    }

    private void OnStateChanged(object? sender, EventArgs args) => Synchronize();

    private void Synchronize()
    {
        var state = _session.State;
        var document = _session.EditedDocument;
        if (ReferenceEquals(_document, document) && _isReadOnly == state.IsReadOnly
            && _selection.SequenceEqual(state.Selection, StringComparer.Ordinal))
        {
            return;
        }

        _document = document;
        _selection = [.. state.Selection];
        _isReadOnly = state.IsReadOnly;
        _generation++;
    }
}

/// <summary>A captured, revocable context for one catalog, navigation or binding operation.</summary>
public sealed class BpmnDecisionRequest
{
    private readonly BpmnDecisionRequestGuard _guard;

    internal BpmnDecisionRequest(
        BpmnDecisionRequestGuard guard,
        BpmnEditorSession session,
        BpmnDocument document,
        string elementId,
        string? sourceRevision,
        long generation)
    {
        _guard = guard;
        Session = session;
        Document = document;
        ElementId = elementId;
        SourceRevision = sourceRevision;
        Generation = generation;
    }

    /// <summary>The captured immutable BPMN document.</summary>
    public BpmnDocument Document { get; }

    /// <summary>The captured single selected BPMN element.</summary>
    public string ElementId { get; }

    /// <summary>The host's captured opaque BPMN source revision, if supplied.</summary>
    public string? SourceRevision { get; }

    /// <summary>Whether the capture still matches the live editor and host revision.</summary>
    public bool IsCurrent => _guard.IsCurrent(this);

    internal BpmnEditorSession Session { get; }
    internal long Generation { get; }
}
