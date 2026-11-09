using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Owns the bounded JavaScript-to-managed calls for the JointJS canvas.</summary>
public sealed class DmnJointDiagramEventBridge(DmnJointDiagram owner)
{
    /// <summary>Commits a completed, guarded canvas edit.</summary>
    [JSInvokable]
    public Task<bool> EditAsync(DmnCanvasEdit edit, DmnSessionGuard guard) => owner.EditAsync(edit, guard);

    /// <summary>Selects a set and returns its updated gesture guard.</summary>
    [JSInvokable]
    public Task<DmnSessionGuard?> SelectManyAsync(string[] keys, DmnSessionGuard guard) => owner.SelectManyAsync(keys, guard);

    /// <summary>Forwards selection requests to the owning component.</summary>
    [JSInvokable]
    public Task SelectAsync(string key, int elementKind, int mode, DmnSessionGuard guard) => owner.SelectAsync(key, elementKind, mode, guard);

    /// <summary>Requests inspection of a current diagram element.</summary>
    [JSInvokable]
    public Task InspectAsync(string key, int elementKind, DmnSessionGuard guard) =>
        owner.GestureAsync(key, elementKind, DmnDiagramGestureKind.Inspect, guard);

    /// <summary>Requests a rename gesture for a current diagram element.</summary>
    [JSInvokable]
    public Task RenameAsync(string key, int elementKind, DmnSessionGuard guard) =>
        owner.GestureAsync(key, elementKind, DmnDiagramGestureKind.Rename, guard);

    /// <summary>Opens the inline label editor over a measured diagram label.</summary>
    [JSInvokable]
    public Task LabelEditRequestedAsync(DmnLabelEditRequest request, DmnSessionGuard guard) =>
        owner.LabelEditRequestedAsync(request, guard);

    /// <summary>Requests deletion of a current diagram element.</summary>
    [JSInvokable]
    public Task DeleteAsync(string key, int elementKind, DmnSessionGuard guard) =>
        owner.GestureAsync(key, elementKind, DmnDiagramGestureKind.Delete, guard);

    /// <summary>Commits a shape move through the session's stale-state guard.</summary>
    [JSInvokable]
    public Task<bool> MoveShapeAsync(string key, double x, double y, DmnSessionGuard guard) =>
        owner.MoveShapeAsync(key, x, y, guard);

    /// <summary>Reports the canvas zoom factor after a viewport change.</summary>
    [JSInvokable]
    public Task ViewportChangedAsync(double zoom) => owner.ViewportChangedAsync(zoom);

    /// <summary>Reports the selected shape's transient toolbar anchor and append choices.</summary>
    [JSInvokable]
    public Task ContextualActionsChangedAsync(DmnContextualActionsState? state, DmnSessionGuard guard) =>
        owner.ContextualActionsChangedAsync(state, guard);

    /// <summary>Requests a host-rendered menu after selection has synchronized.</summary>
    [JSInvokable]
    public Task ContextMenuRequestedAsync(DmnContextMenuState state) => owner.ContextMenuRequestedAsync(state);

    /// <summary>Dismisses a menu without changing selection.</summary>
    [JSInvokable]
    public Task ContextMenuDismissedAsync(long sequence, bool restoreFocus) =>
        owner.ContextMenuDismissedAsync(sequence, restoreFocus);

    /// <summary>Requests drill-down into the logic of a current decision.</summary>
    [JSInvokable]
    public Task DrillDownAsync(string key, DmnSessionGuard guard) => owner.DrillDownAsync(key, guard);
}
