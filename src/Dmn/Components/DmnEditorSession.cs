using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Host-owned, guarded DMN editing state and snapshot history.</summary>
public sealed partial class DmnEditorSession : IDisposable
{
    private readonly object _sync = new();
    private readonly Stack<DmnDocument> _undo = new();
    private readonly Stack<DmnDocument> _redo = new();
    private DmnDocument _document;
    private ImmutableArray<DmnInterchangeDiagnostic> _loadDiagnostics;
    private string _sourceIdentity;
    private string? _sourceRevision;
    private Guid _generation = Guid.NewGuid();
    private long _revision;
    private long _stateVersion;
    private DmnEditorSelection? _selection;
    private bool _isReadOnly;
    private bool _disposed;

    /// <summary>Creates a session for a host-owned source.</summary>
    public DmnEditorSession(
        DmnDocument document,
        string sourceIdentity,
        string? sourceRevision = null,
        bool isReadOnly = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceIdentity);
        ValidateSourceRevision(sourceRevision);
        (_document, _loadDiagnostics) = DmnDiagramSizeNormalization.Apply(document);
        _sourceIdentity = sourceIdentity;
        _sourceRevision = sourceRevision;
        _isReadOnly = isReadOnly;
    }

    /// <summary>Raised after a committed edit, history action, selection, reset, or access change.</summary>
    public event EventHandler<DmnSessionChangedEventArgs>? Changed;

    /// <summary>The current immutable document.</summary>
    public DmnDocument Document { get { lock (_sync) return _document; } }

    /// <summary>Opening/reset normalization and unresolved geometry findings, retained for read-only inspection.</summary>
    public ImmutableArray<DmnInterchangeDiagnostic> LoadDiagnostics { get { lock (_sync) return _loadDiagnostics; } }

    /// <summary>The host's document identity, distinct from DMN element and diagram identities.</summary>
    public string SourceIdentity { get { lock (_sync) return _sourceIdentity; } }

    /// <summary>The opaque host revision, unrelated to the local edit revision.</summary>
    public string? SourceRevision { get { lock (_sync) return _sourceRevision; } }

    /// <summary>A monotonic local revision, including undo, redo, and reset.</summary>
    public long Revision { get { lock (_sync) return _revision; } }

    /// <summary>A monotonic version including selection, access, source-revision, and document changes.</summary>
    public long StateVersion { get { lock (_sync) return _stateVersion; } }

    /// <summary>An immutable typed snapshot for editor parts and cascading composition.</summary>
    public DmnEditorState State
    {
        get
        {
            lock (_sync)
            {
                return new DmnEditorState(_document, _sourceIdentity, _sourceRevision, _revision, _stateVersion,
                    _selection, _isReadOnly, !_disposed && !_isReadOnly && _undo.Count > 0,
                    !_disposed && !_isReadOnly && _redo.Count > 0, _disposed, _drilledElement, _armedTool);
            }
        }
    }

    /// <summary>The current semantic and diagram selection.</summary>
    public DmnEditorSelection? Selection { get { lock (_sync) return _selection; } }

    /// <summary>Whether mutation and history actions are disabled.</summary>
    public bool IsReadOnly { get { lock (_sync) return _isReadOnly; } }

    /// <summary>Whether a writable session can restore a previous document.</summary>
    public bool CanUndo { get { lock (_sync) return !_disposed && !_isReadOnly && _undo.Count > 0; } }

    /// <summary>Whether a writable session can restore an undone document.</summary>
    public bool CanRedo { get { lock (_sync) return !_disposed && !_isReadOnly && _redo.Count > 0; } }

    /// <summary>Captures the exact state required to accept a delayed operation.</summary>
    public DmnSessionGuard CaptureGuard()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return CurrentGuard();
        }
    }

    /// <summary>Tests whether a delayed result still belongs to the current session state.</summary>
    public bool IsCurrent(DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        lock (_sync)
        {
            return !_disposed && guard == CurrentGuard();
        }
    }

    /// <summary>Atomically applies an edit and verifies loss-aware export before recording it.</summary>
    public DmnEditResult Execute(IDmnEditCommand command, DmnSessionGuard? guard = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        DmnSessionChangedEventArgs? changed = null;
        DmnEditResult result;
        lock (_sync)
        {
            if (_disposed) return DmnEditResult.Reject("DMN_SESSION_DISPOSED", "The editing session is disposed.");
            if (guard is not null && guard != CurrentGuard()) return Stale();
            if (_isReadOnly) return DmnEditResult.Reject("DMN_READ_ONLY", "The document is read-only.");

            result = command.Apply(_document);
            if (!result.IsSuccess) return result;
            var candidate = result.Document!;
            if (!ReferenceEquals(candidate.Source, _document.Source))
            {
                return DmnEditResult.Reject("DMN_SOURCE_CHANGED", "An edit cannot replace the document source.");
            }

            if (ReferenceEquals(candidate, _document)) return DmnEditResult.NoChange(_document);
            if (!DmnReadOnlyContentGuard.Preserved(_document, candidate))
            {
                return DmnEditResult.Reject("DMN_READ_ONLY_CONTENT", "The edit would change or discard read-only DMN content.");
            }

            var export = DmnExportCache.Write(candidate);
            if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);

            _undo.Push(_document);
            _redo.Clear();
            _document = candidate;
            _revision++;
            _stateVersion++;
            if (_selection is not null && !DmnSelectionSupport.Exists(_document, _selection)) _selection = null;
            ClearMissingDrillDown();
            result = DmnEditResult.Committed(_document, export.Diagnostics);
            changed = Change(DmnSessionChangeKind.Edit);
        }

        Changed?.Invoke(this, changed);
        return result;
    }

    /// <summary>Restores the previous immutable snapshot.</summary>
    public DmnEditResult Undo(DmnSessionGuard? guard = null) => Replay(_undo, _redo, DmnSessionChangeKind.Undo, guard);

    /// <summary>Restores the next immutable snapshot.</summary>
    public DmnEditResult Redo(DmnSessionGuard? guard = null) => Replay(_redo, _undo, DmnSessionChangeKind.Redo, guard);

    /// <summary>Selects existing semantic and diagram identities, including in read-only mode.</summary>
    public bool Select(DmnEditorSelection? selection)
    {
        DmnSessionChangedEventArgs? changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (selection is not null && !DmnSelectionSupport.Exists(_document, selection)) return false;
            if (_selection == selection && _canvasSelection.Length <= 1) return true;
            _selection = selection;
            _canvasSelection = selection is null ? [] : [selection];
            _stateVersion++;
            changed = Change(DmnSessionChangeKind.Selection);
        }

        Changed?.Invoke(this, changed);
        return true;
    }

    /// <summary>Changes access without clearing history or preventing inspection.</summary>
    public void SetReadOnly(bool isReadOnly)
    {
        DmnSessionChangedEventArgs? changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_isReadOnly == isReadOnly) return;
            if (isReadOnly) _armedTool = null;
            _isReadOnly = isReadOnly;
            _stateVersion++;
            changed = Change(DmnSessionChangeKind.ReadOnly);
        }

        Changed?.Invoke(this, changed);
    }

    /// <summary>Opens a host source, clearing selection and both history stacks.</summary>
    public void Reset(DmnDocument document, string sourceIdentity, string? sourceRevision = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceIdentity);
        ValidateSourceRevision(sourceRevision);
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            changed = ResetState(document, sourceIdentity, sourceRevision);
        }

        Changed?.Invoke(this, changed);
    }

    /// <summary>Atomically opens a host source only while the captured session state remains current.</summary>
    /// <returns>False when the guard is stale or the session is disposed; otherwise true.</returns>
    /// <remarks>A current read-only session can be reset for inspection without changing its access mode.</remarks>
    public bool TryReset(
        DmnSessionGuard guard,
        DmnDocument document,
        string sourceIdentity,
        string? sourceRevision = null)
    {
        ArgumentNullException.ThrowIfNull(guard);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceIdentity);
        ValidateSourceRevision(sourceRevision);
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            if (_disposed || guard != CurrentGuard()) return false;
            changed = ResetState(document, sourceIdentity, sourceRevision);
        }

        Changed?.Invoke(this, changed);
        return true;
    }

    /// <summary>Accepts a host revision only if the save or read still matches its captured state.</summary>
    public bool TrySetSourceRevision(DmnSessionGuard guard, string? sourceRevision)
    {
        ArgumentNullException.ThrowIfNull(guard);
        ValidateSourceRevision(sourceRevision);
        DmnSessionChangedEventArgs? changed;
        lock (_sync)
        {
            if (_disposed || guard != CurrentGuard()) return false;
            if (string.Equals(_sourceRevision, sourceRevision, StringComparison.Ordinal)) return true;
            _sourceRevision = sourceRevision;
            _stateVersion++;
            changed = Change(DmnSessionChangeKind.SourceRevision);
        }

        Changed?.Invoke(this, changed);
        return true;
    }

    /// <summary>Invalidates all captured guards and releases session subscribers.</summary>
    public void Dispose()
    {
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _undo.Clear();
            _redo.Clear();
            changed = Change(DmnSessionChangeKind.Disposed);
        }

        Changed?.Invoke(this, changed);
        Changed = null;
    }

    private DmnEditResult Replay(
        Stack<DmnDocument> source,
        Stack<DmnDocument> destination,
        DmnSessionChangeKind kind,
        DmnSessionGuard? guard)
    {
        DmnSessionChangedEventArgs changed;
        DmnEditResult result;
        lock (_sync)
        {
            if (_disposed) return DmnEditResult.Reject("DMN_SESSION_DISPOSED", "The editing session is disposed.");
            if (guard is not null && guard != CurrentGuard()) return Stale();
            if (_isReadOnly) return DmnEditResult.Reject("DMN_READ_ONLY", "The document is read-only.");
            if (source.Count == 0) return DmnEditResult.NoChange(_document);
            destination.Push(_document);
            _document = source.Pop();
            _revision++;
            _stateVersion++;
            if (_selection is not null && !DmnSelectionSupport.Exists(_document, _selection)) _selection = null;
            ClearMissingDrillDown();
            result = DmnEditResult.Success(_document);
            changed = Change(kind);
        }

        Changed?.Invoke(this, changed);
        return result;
    }

    private DmnSessionGuard CurrentGuard() =>
        new(_sourceIdentity, _generation, _revision, _selection, _isReadOnly, _sourceRevision, _stateVersion);

    private DmnSessionChangedEventArgs ResetState(DmnDocument document, string sourceIdentity, string? sourceRevision)
    {
        (_document, _loadDiagnostics) = DmnDiagramSizeNormalization.Apply(document);
        _sourceIdentity = sourceIdentity;
        _sourceRevision = sourceRevision;
        _generation = Guid.NewGuid();
        _revision++;
        _stateVersion++;
        _selection = null;
        _canvasSelection = [];
        _armedTool = null;
        _drilledElement = null;
        _undo.Clear();
        _redo.Clear();
        return Change(DmnSessionChangeKind.Reset);
    }

    private DmnSessionChangedEventArgs Change(DmnSessionChangeKind kind) =>
        new(kind, _document, _sourceIdentity, _sourceRevision, _revision, _selection, _stateVersion, _isReadOnly,
            !_disposed && !_isReadOnly && _undo.Count > 0, !_disposed && !_isReadOnly && _redo.Count > 0);

    private static DmnEditResult Stale() =>
        DmnEditResult.Reject("DMN_STALE_STATE", "The source, revision, selection, or access state changed.");

    private static void ValidateSourceRevision(string? sourceRevision)
    {
        if (sourceRevision is not null) ArgumentException.ThrowIfNullOrWhiteSpace(sourceRevision);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
