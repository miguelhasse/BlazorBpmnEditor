using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn;

public sealed partial class DmnEditorSession
{
    private ImmutableArray<DmnEditorSelection> _canvasSelection = [];
    private DmnDiagramShapeKind? _armedTool;

    /// <summary>Selected depictions, with the primary inspector selection last.</summary>
    public ImmutableArray<DmnEditorSelection> CanvasSelection
    {
        get { lock (_sync) return _canvasSelection.Where(item => DmnSelectionSupport.Exists(_document, item)).ToImmutableArray(); }
    }

    /// <summary>The stencil tool armed for placement, independent of persisted document state.</summary>
    public DmnDiagramShapeKind? ArmedTool { get { lock (_sync) return _armedTool; } }

    /// <summary>Selects existing depictions atomically, retaining a primary inspector selection.</summary>
    public bool SelectMany(IEnumerable<DmnEditorSelection> selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var items = selection.Distinct().ToImmutableArray();
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (items.Any(item => !DmnSelectionSupport.Exists(_document, item))) return false;
            if (_canvasSelection.SequenceEqual(items)) return true;
            _canvasSelection = items;
            _selection = items.LastOrDefault();
            _stateVersion++;
            changed = Change(DmnSessionChangeKind.Selection);
        }

        Changed?.Invoke(this, changed);
        return true;
    }

    /// <summary>Arms a Core stencil tool, or cancels pending placement.</summary>
    public void ArmTool(DmnDiagramShapeKind? kind)
    {
        if (kind is { } value && (value == DmnDiagramShapeKind.Unknown || !Enum.IsDefined(value)))
            throw new ArgumentOutOfRangeException(nameof(kind));
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_isReadOnly && kind is not null) return;
            if (_armedTool == kind) return;
            _armedTool = kind;
            changed = Change(DmnSessionChangeKind.Selection);
        }

        Changed?.Invoke(this, changed);
    }
}
