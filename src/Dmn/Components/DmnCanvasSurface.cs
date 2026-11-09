namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The canvas viewport and selected-shape actions inside one <see cref="DmnEditorScope"/>, cascaded
/// so editor parts need not own JavaScript.
/// </summary>
/// <remarks>
/// The scope creates one surface for its lifetime; the editor canvas attaches its diagram when it renders
/// and detaches it when the diagram leaves, for example while a decision's logic replaces the DRD. Commands
/// issued while nothing is attached complete without effect.
/// </remarks>
public sealed class DmnCanvasSurface
{
    private DmnJointDiagram? _diagram;

    internal DmnCanvasSurface()
    {
    }

    /// <summary>Raised when the zoom factor or the attached diagram changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when the selected-shape toolbar moves or its actions change.</summary>
    public event EventHandler? ContextualActionsChanged;

    /// <summary>Raised when the transient canvas menu changes.</summary>
    public event EventHandler? ContextMenuChanged;

    /// <summary>The requested canvas menu, if any.</summary>
    public DmnContextMenuState? ContextMenu { get; private set; }

    /// <summary>The current selected-shape toolbar anchor, if any.</summary>
    public DmnContextualActionsState? ContextualActions { get; private set; }

    /// <summary>The latest zoom factor reported by the canvas; 1 until the canvas reports one.</summary>
    public double Zoom { get; private set; } = 1d;

    /// <summary>Whether a canvas is attached and can execute viewport commands.</summary>
    public bool IsAttached => _diagram is not null;

    /// <summary>Zooms in one step around the canvas center.</summary>
    /// <returns>A task that completes once the canvas has applied the command.</returns>
    public Task ZoomInAsync() => _diagram?.ZoomInAsync() ?? Task.CompletedTask;

    /// <summary>Zooms out one step around the canvas center.</summary>
    /// <returns>A task that completes once the canvas has applied the command.</returns>
    public Task ZoomOutAsync() => _diagram?.ZoomOutAsync() ?? Task.CompletedTask;

    /// <summary>Restores scale 1 at the diagram origin.</summary>
    /// <returns>A task that completes once the canvas has applied the command.</returns>
    public Task ResetZoomAsync() => _diagram?.ResetZoomAsync() ?? Task.CompletedTask;

    /// <summary>Scales and centers the canvas so the whole diagram is visible.</summary>
    /// <returns>A task that completes once the canvas has applied the command.</returns>
    public Task FitToContentAsync() => _diagram?.FitToContentAsync() ?? Task.CompletedTask;

    /// <summary>Moves focus into the attached diagram.</summary>
    /// <returns>True when the diagram accepted focus.</returns>
    internal Task<bool> FocusAsync() => _diagram?.FocusAsync() ?? Task.FromResult(false);

    internal Task<bool> AppendAsync(DmnContextualActionsState state, DmnDiagramShapeKind kind) =>
        ReferenceEquals(state, ContextualActions) && _diagram is not null
            ? _diagram.AppendAsync(state, kind)
            : Task.FromResult(false);

    internal Task<bool> MenuActionAsync(string? key, string command, DmnSessionGuard guard) =>
        _diagram?.MenuActionAsync(key, command, guard) ?? Task.FromResult(false);

    internal Task PositionMenuAsync(Microsoft.AspNetCore.Components.ElementReference menu, DmnContextMenuState state) =>
        _diagram?.PositionMenuAsync(menu, state) ?? Task.CompletedTask;

    internal void SetContextMenu(DmnJointDiagram diagram, DmnContextMenuState? state)
    {
        if (!ReferenceEquals(_diagram, diagram)) return;
        ContextMenu = state;
        ContextMenuChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void CloseContextMenu()
    {
        if (ContextMenu is null) return;
        ContextMenu = null;
        ContextMenuChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void RefreshContextMenu(DmnContextMenuState state)
    {
        if (!ReferenceEquals(ContextMenu, state)) return;
        ContextMenu = state with { Guard = _diagram?.Session.CaptureGuard() };
        ContextMenuChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void SetContextualActions(DmnJointDiagram diagram, DmnContextualActionsState? state)
    {
        if (!ReferenceEquals(_diagram, diagram)) return;
        ContextualActions = state;
        ContextualActionsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void Attach(DmnJointDiagram diagram)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        if (ReferenceEquals(_diagram, diagram)) return;
        ClearContextualActions();
        _diagram = diagram;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void Detach(DmnJointDiagram? diagram)
    {
        if (_diagram is null || (diagram is not null && !ReferenceEquals(_diagram, diagram))) return;
        _diagram = null;
        ClearContextualActions();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ClearContextualActions()
    {
        CloseContextMenu();
        if (ContextualActions is null) return;
        ContextualActions = null;
        ContextualActionsChanged?.Invoke(this, EventArgs.Empty);
    }

    internal void SetZoom(double zoom)
    {
        if (!double.IsFinite(zoom) || zoom <= 0d || zoom == Zoom) return;
        Zoom = zoom;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
