using System.Globalization;
using System.Runtime.CompilerServices;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>JointJS-backed DRD presentation over the managed diagram projection.</summary>
public partial class DmnJointDiagram : ComponentBase, IAsyncDisposable
{
    private const string ModulePath = "./_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js";
    private readonly SemaphoreSlim _synchronization = new(1, 1);
    private ElementReference _host;
    private ElementReference _deleteDialog;
    private IJSObjectReference? _module;
    private DotNetObjectReference<DmnJointDiagramEventBridge>? _bridgeReference;
    private DmnSessionGuard? _renderGuard;
    private DmnDiagramProjection? _projection;
    private bool _interactiveUnavailable;
    private long _menuSequence;
    private bool _disposed;
    private static readonly string[] CanvasStringKeys =
    [
        "Canvas.Tools", "Canvas.ZoomIn", "Canvas.ZoomOut", "Canvas.Fit", "Canvas.Reset",
        "Canvas.Rename", "Canvas.EditLabel", "ContextMenu.Empty", "Canvas.Connect", "Canvas.Copy", "Canvas.Cut", "Canvas.Paste",
        "Canvas.Duplicate", "Canvas.Delete", "Canvas.RemoveDepiction", "Canvas.Undo", "Canvas.Redo",
        "Canvas.Relationship", "Canvas.Resize", "Canvas.Label",
        "Canvas.ChooseTarget", "Canvas.Rejected", "Canvas.Failed", "Canvas.DrillDown", "Canvas.Inspect", "Canvas.Canvas",
        "Diagram.InformationRequirement", "Diagram.KnowledgeRequirement", "Diagram.AuthorityRequirement", "Diagram.Association",
        "Diagram.Decision", "Diagram.InputData", "Diagram.BusinessKnowledgeModel", "Diagram.KnowledgeSource",
        "Diagram.DecisionService", "Diagram.TextAnnotation", "Canvas.Diagram", "Canvas.Summary",
        "Canvas.ShapeOne", "Canvas.ShapeMany", "Canvas.ConnectorOne", "Canvas.ConnectorMany", "Canvas.ElementName",
        "Canvas.Selection", "Canvas.Completed", "Canvas.Append1", "Canvas.Append2", "Canvas.Append4",
        "Canvas.ResizeDivider", "Canvas.NoPlacement", "Canvas.ServiceCompartments",
    ];

    private Dictionary<string, string>? _canvasStrings;
    private CultureInfo? _canvasStringsCulture;
    private RenderState? _lastSent;
    private DmnDiagramView? _sentView;
    private int _viewRevision;

    private Dictionary<string, string> CanvasStrings
    {
        get
        {
            var culture = CultureInfo.CurrentUICulture;
            if (_canvasStrings is null || !Equals(_canvasStringsCulture, culture))
            {
                _canvasStrings = CanvasStringKeys.ToDictionary(key => key, key => Localizer[key].Value);
                _canvasStringsCulture = culture;
            }

            return _canvasStrings;
        }
    }

    [Inject]
    private IJSRuntime JavaScript { get; set; } = default!;

    [Inject]
    private ILogger<DmnJointDiagram> Logger { get; set; } = default!;

    [Inject]
    private IStringLocalizer<DmnStrings> Localizer { get; set; } = default!;

    /// <summary>The host-owned session that accepts guarded DRD gestures.</summary>
    [Parameter, EditorRequired]
    public DmnEditorSession Session { get; set; } = default!;

    /// <summary>The managed view and source identities rendered by the canvas.</summary>
    [Parameter, EditorRequired]
    public DmnDiagramProjection Projection { get; set; } = default!;

    /// <summary>Prevents geometry mutation while retaining navigation and inspection.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Accessible name for the DRD canvas.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Additional CSS classes on the canvas host.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Receives selection requests; the parent remains responsible for selection policy.</summary>
    [Parameter]
    public EventCallback<DmnDiagramSelectionRequest> SelectionRequested { get; set; }

    /// <summary>Receives inspection and keyboard edit requests.</summary>
    [Parameter]
    public EventCallback<DmnDiagramGestureRequest> GestureRequested { get; set; }

    /// <summary>Receives managed move outcomes.</summary>
    [Parameter]
    public EventCallback<DmnEditResult> OperationCompleted { get; set; }

    /// <summary>Receives the canvas zoom factor after every viewport change.</summary>
    [Parameter]
    public EventCallback<double> OnViewportChanged { get; set; }

    /// <summary>Reports selected-shape actions and their position to a host-rendered toolbar.</summary>
    [Parameter]
    public EventCallback<DmnContextualActionsState?> OnContextualActionsChanged { get; set; }

    /// <summary>Receives a guarded request for a host-rendered context menu.</summary>
    [Parameter]
    public EventCallback<DmnContextMenuState?> OnContextMenuRequested { get; set; }

    /// <summary>
    /// Receives the semantic handle of a decision whose logic the user asked to open, from a double-click on
    /// the decision, its drill-down affordance, or Ctrl+Enter on a selected decision.
    /// </summary>
    [Parameter]
    public EventCallback<DmnElementHandle> OnDrillDownRequested { get; set; }

    /// <summary>Whether dragging a stencil entry over the canvas highlights the drop region. On by default.</summary>
    [Parameter]
    public bool HighlightDropTarget { get; set; } = true;

    private bool? _highlightDropTarget;
    private bool EffectiveHighlightDropTarget => _highlightDropTarget ?? EditingOptions.HighlightDropTarget;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (parameters.TryGetValue<bool>(nameof(HighlightDropTarget), out var highlight))
        {
            _highlightDropTarget = highlight;
        }

        return base.SetParametersAsync(parameters);
    }

    /// <summary>Component-local placement and keyboard settings.</summary>
    [Parameter]
    public DmnEditingOptions EditingOptions { get; set; } = DmnEditingOptions.Default;

    /// <summary>Optional canvas theme written to <c>data-dmn-theme</c>, such as <c>light</c> or <c>dark</c>.</summary>
    [Parameter]
    public string? Theme { get; set; }

    /// <summary>Optional canvas contrast written to <c>data-dmn-contrast</c>, such as <c>high</c>.</summary>
    [Parameter]
    public string? Contrast { get; set; }

    private bool EffectiveReadOnly => ReadOnly || Session.IsReadOnly || Session.State.IsDisposed;

    private string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? "DMN decision requirements diagram" : AriaLabel;

    private string HostClass => string.IsNullOrWhiteSpace(Class) ? "dmn-joint-diagram" : $"dmn-joint-diagram {Class}";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        ArgumentNullException.ThrowIfNull(Projection);
        ArgumentNullException.ThrowIfNull(EditingOptions);
        EditingOptions.Validate();
        _projection = Projection;
        if (!Session.State.IsDisposed)
        {
            _renderGuard = Session.CaptureGuard();
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _synchronization.WaitAsync();
        try
        {
            if (_disposed || _renderGuard is null || _interactiveUnavailable)
            {
                return;
            }

            var state = CaptureRenderState();
            if (_module is null)
            {
                try
                {
                    var module = await JavaScript.InvokeAsync<IJSObjectReference>("import", ModulePath);
                    _module = module;
                    _bridgeReference = DotNetObjectReference.Create(new DmnJointDiagramEventBridge(this));
                    await module.InvokeVoidAsync("mountDmnJointDiagram", _host, state.View, state.Guard, state.ReadOnly, _bridgeReference, state.ToOptions(CanvasStrings), _viewRevision);
                    _sentView = state.View;
                    _lastSent = state;
                }
                catch (JSException exception)
                {
                    _interactiveUnavailable = true;
                    LogInteractiveMountFailure(Logger, exception);
                    await DisposeModuleAsync();
                }
            }
            else if (!state.Equals(_lastSent))
            {
                // Unrelated parent renders leave the canvas alone instead of re-serializing the whole view.
                await SendAsync(_module, state);
            }
            if (_module is not null && _pendingDeletion is not null)
                await _module.InvokeVoidAsync("showDmnCanvasConfirmation", _deleteDialog);
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone; there is no browser left to render into.
        }
        finally
        {
            _synchronization.Release();
        }
    }

    /// <summary>Sends the changed items when the canvas holds the previous view; otherwise the whole view.</summary>
    private async Task SendAsync(IJSObjectReference module, RenderState state)
    {
        var previous = _sentView;
        var revision = _viewRevision + 1;
        var options = state.ToOptions(CanvasStrings);
        _lastSent = null;
        _sentView = null;
        var patch = previous is null ? null : DmnCanvasViewPatch.Create(previous, state.View, _viewRevision, revision);
        try
        {
            var patched = patch is not null
                && await module.InvokeAsync<bool>("patchDmnJointDiagram", _host, patch, state.Guard, state.ReadOnly, options);
            if (!patched)
            {
                await module.InvokeVoidAsync("updateDmnJointDiagram", _host, state.View, state.Guard, state.ReadOnly, options, revision);
            }
        }
        catch (JSDisconnectedException)
        {
            // The circuit is gone; the next mount sends the whole view.
            return;
        }

        _viewRevision = revision;
        _sentView = state.View;
        _lastSent = state;
    }

    /// <summary>Moves focus to the selected or first positioned diagram element.</summary>
    public async Task<bool> FocusAsync()
    {
        if (_module is null || _disposed)
        {
            return false;
        }

        try
        {
            return await _module.InvokeAsync<bool>("focusDmnJointDiagram", _host);
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }

    /// <summary>Zooms the canvas in one step around its center.</summary>
    public Task ZoomInAsync() => ViewportCommandAsync("zoomIn");

    /// <summary>Zooms the canvas out one step around its center.</summary>
    public Task ZoomOutAsync() => ViewportCommandAsync("zoomOut");

    /// <summary>Restores the canvas to scale 1 at the diagram origin.</summary>
    public Task ResetZoomAsync() => ViewportCommandAsync("reset");

    /// <summary>Scales and centers the canvas so the whole diagram is visible.</summary>
    public Task FitToContentAsync() => ViewportCommandAsync("fitToContent");

    private async Task ViewportCommandAsync(string command)
    {
        await _synchronization.WaitAsync();
        try
        {
            if (_module is null || _disposed)
            {
                return;
            }

            await _module.InvokeVoidAsync("executeDmnViewportCommand", _host, command);
        }
        catch (JSDisconnectedException)
        {
        }
        finally
        {
            _synchronization.Release();
        }
    }

    internal Task ViewportChangedAsync(double zoom) =>
        _disposed || !OnViewportChanged.HasDelegate || !double.IsFinite(zoom) || zoom <= 0d
            ? Task.CompletedTask
            : OnViewportChanged.InvokeAsync(zoom);

    internal Task ContextualActionsChangedAsync(DmnContextualActionsState? state, DmnSessionGuard guard)
    {
        if (_disposed || !OnContextualActionsChanged.HasDelegate || !Session.IsCurrent(guard)) return Task.CompletedTask;
        if (state is not null && !IsCurrentContextualActions(state)) return Task.CompletedTask;
        return OnContextualActionsChanged.InvokeAsync(state);
    }

    internal Task ContextMenuRequestedAsync(DmnContextMenuState state)
    {
        if (_disposed || !OnContextMenuRequested.HasDelegate
            || state.Guard is not { } guard || !Session.IsCurrent(guard)
            || !double.IsFinite(state.X) || !double.IsFinite(state.Y)
            || state.Key is { } key && (_projection is null || !_projection.Targets.ContainsKey(key)
                || !CaptureRenderState().SelectedKeys.Contains(key, StringComparer.Ordinal)))
        {
            return Task.CompletedTask;
        }

        return OnContextMenuRequested.InvokeAsync(state with { Sequence = ++_menuSequence });
    }

    internal async Task ContextMenuDismissedAsync(long sequence, bool restoreFocus)
    {
        if (_disposed || sequence != _menuSequence) return;
        await OnContextMenuRequested.InvokeAsync(null);
        if (restoreFocus) await FocusAsync();
    }

    internal async Task<bool> MenuActionAsync(string? key, string command, DmnSessionGuard guard)
    {
        if (_disposed || !Session.IsCurrent(guard) || _module is null)
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", Localizer["Editor.StaleDraft"]));
            return false;
        }

        try
        {
            var accepted = await _module.InvokeAsync<bool>("executeDmnMenuAction", _host, key, command, guard);
            if (!accepted) await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", Localizer["Editor.StaleDraft"]));
            return accepted;
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
    }

    internal async Task PositionMenuAsync(ElementReference menu, DmnContextMenuState state)
    {
        if (_module is null || _bridgeReference is null || state.Guard is not { } guard || !Session.IsCurrent(guard)) return;
        try
        {
            await _module.InvokeVoidAsync("positionDmnContextMenu", _host, menu, state.X, state.Y, _bridgeReference, state.Sequence);
        }
        catch (JSDisconnectedException)
        {
            // The browser is no longer connected.
        }
    }

    /// <summary>Requests one of the selected shape's current append actions through the canvas command pipeline.</summary>
    /// <param name="state">The current anchor and guard reported by <see cref="OnContextualActionsChanged"/>.</param>
    /// <param name="kind">An offered append choice.</param>
    /// <returns>Whether the canvas accepted dispatch; edit outcomes arrive through <see cref="OperationCompleted"/>.</returns>
    public async Task<bool> AppendAsync(DmnContextualActionsState state, DmnDiagramShapeKind kind)
    {
        ArgumentNullException.ThrowIfNull(state);
        await _synchronization.WaitAsync();
        try
        {
            if (_module is null || !IsCurrentContextualActions(state) || !state.AppendKinds.Contains(kind))
            {
                await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", Localizer["Editor.StaleDraft"]));
                return false;
            }

            var accepted = await _module.InvokeAsync<bool>("executeDmnAppendAction", _host, state.Key, kind, state.Guard);
            if (!accepted)
            {
                await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", Localizer["Editor.StaleDraft"]));
            }

            return accepted;
        }
        catch (JSDisconnectedException)
        {
            return false;
        }
        finally
        {
            _synchronization.Release();
        }
    }

    private bool IsCurrentContextualActions(DmnContextualActionsState state) =>
        !_disposed && !EffectiveReadOnly
        && state.Guard is { } guard && Session.IsCurrent(guard)
        && double.IsFinite(state.X) && double.IsFinite(state.Y)
        && double.IsFinite(state.Width) && state.Width > 0d
        && double.IsFinite(state.Height) && state.Height > 0d
        && CaptureRenderState() is { SelectedKeys.Length: 1 } render
        && render.SelectedKeys[0] == state.Key
        && _projection?.View.Shapes.Any(shape => shape.Key == state.Key && shape.Bounds is not null) == true;

    internal async Task DrillDownAsync(string key, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        if (_disposed
            || !Session.IsCurrent(guard)
            || _projection is null
            || !_projection.Targets.TryGetValue(key, out var target)
            || target.SemanticHandle is not { } semantic
            || !_projection.View.Shapes.Any(shape => shape.Key == key
                && shape.Kind == DmnDiagramShapeKind.Decision
                && shape.LogicKind != DmnDiagramDecisionLogicKind.None))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The drill-down target is no longer a current decision with logic."));
            return;
        }

        await OnDrillDownRequested.InvokeAsync(semantic);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _synchronization.WaitAsync();
        try
        {
            var module = _module;
            _module = null;
            if (module is not null)
            {
                await DisposeModuleAsync(module);
            }
        }
        finally
        {
            _synchronization.Release();
        }
    }

    private async Task DisposeModuleAsync(IJSObjectReference? module = null)
    {
        module ??= _module;
        _module = null;
        if (module is null)
        {
            return;
        }

        try
        {
            await module.InvokeVoidAsync("disposeDmnJointDiagram", _host);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException exception)
        {
            LogDiagramCleanupFailure(Logger, exception);
        }

        try
        {
            await module.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException exception)
        {
            LogModuleDisposalFailure(Logger, exception);
        }

        _bridgeReference?.Dispose();
        _bridgeReference = null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "JointJS DMN diagram could not mount; the SVG fallback remains available.")]
    private static partial void LogInteractiveMountFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "JointJS DMN diagram cleanup failed.")]
    private static partial void LogDiagramCleanupFailure(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "JointJS DMN module disposal failed.")]
    private static partial void LogModuleDisposalFailure(ILogger logger, Exception exception);

    internal async Task SelectAsync(string key, int elementKind, int mode, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        if (!Session.IsCurrent(guard)
            || !Enum.IsDefined((DmnDiagramElementKind)elementKind)
            || !Enum.IsDefined((DmnDiagramSelectionMode)mode)
            || !TryGetElementReference(key, (DmnDiagramElementKind)elementKind, out var reference))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The diagram selection no longer exists."));
            return;
        }

        await SelectionRequested.InvokeAsync(new DmnDiagramSelectionRequest(reference, (DmnDiagramSelectionMode)mode));
    }

    internal async Task GestureAsync(string key, int elementKind, DmnDiagramGestureKind kind, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        if (!Session.IsCurrent(guard)
            || !Enum.IsDefined((DmnDiagramElementKind)elementKind)
            || !Enum.IsDefined(kind)
            || (kind != DmnDiagramGestureKind.Inspect && EffectiveReadOnly)
            || !TryGetElementReference(key, (DmnDiagramElementKind)elementKind, out var reference))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The diagram gesture no longer targets a current element."));
            return;
        }

        await GestureRequested.InvokeAsync(new DmnDiagramGestureRequest(reference, kind));
    }

    internal async Task<bool> MoveShapeAsync(string key, double x, double y, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(guard);
        if (EffectiveReadOnly)
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_READ_ONLY", "The diagram is read-only."));
            return false;
        }

        if (!Session.IsCurrent(guard)
            || _projection?.DiagramHandle is not { } diagram
            || !_projection.Targets.TryGetValue(key, out var target)
            || target.DiagramElementHandle is not { } shapeHandle
            || target.OriginalDiagramElement is not DmnShape)
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The diagram changed before the move was committed."));
            return false;
        }

        var result = Session.Execute(new DmnDiagramMoveShapeCommand(diagram, shapeHandle, x, y), guard);
        await CompleteAsync(result);
        return result.IsSuccess;
    }

    private bool TryGetElementReference(
        string key,
        DmnDiagramElementKind kind,
        out DmnDiagramElementReference reference)
    {
        if (_projection is not null && _projection.Targets.TryGetValue(key, out var target))
        {
            if (kind == DmnDiagramElementKind.Shape)
            {
                var shape = _projection.View.Shapes.FirstOrDefault(item => item.Key == key);
                if (shape is not null)
                {
                    reference = new DmnDiagramElementReference(kind, key, shape.ShapeId, shape.SemanticId);
                    return true;
                }
            }
            else
            {
                var edge = _projection.View.Edges.FirstOrDefault(item => item.Key == key);
                if (edge is not null)
                {
                    reference = new DmnDiagramElementReference(kind, key, edge.EdgeId, edge.SemanticId);
                    return true;
                }
            }

            if (target.DiagramElementHandle is null && target.SemanticHandle is null)
            {
                reference = default!;
                return false;
            }
        }

        reference = default!;
        return false;
    }

    private Task CompleteAsync(DmnEditResult result) =>
        OperationCompleted.HasDelegate ? OperationCompleted.InvokeAsync(result) : Task.CompletedTask;

    private RenderState CaptureRenderState()
    {
        var selectedKeys = Projection.Targets.Where(pair => Session.CanvasSelection.Any(item =>
            (item.Diagram is null || item.Diagram == Projection.DiagramHandle)
            && (item.DiagramElement is { } depiction ? depiction == pair.Value.DiagramElementHandle
                : item.Element is { } semantic && semantic == pair.Value.SemanticHandle)))
            .Select(pair => pair.Key).ToArray();
        return new RenderState(
            Projection.View,
            _renderGuard!,
            EffectiveReadOnly,
            $"{Session.SourceIdentity}:{_renderGuard?.Generation}:{Projection.DiagramHandle}",
            EffectiveReadOnly ? null : Session.ArmedTool,
            selectedKeys,
            OnContextualActionsChanged.HasDelegate,
            OnContextMenuRequested.HasDelegate,
            OnDrillDownRequested.HasDelegate,
            EffectiveHighlightDropTarget,
            EditingOptions,
            CultureInfo.CurrentUICulture.Name);
    }

    /// <summary>Everything sent to the canvas; an equal state means the canvas already shows it.</summary>
    private sealed record RenderState(
        DmnDiagramView View,
        DmnSessionGuard Guard,
        bool ReadOnly,
        string DiagramKey,
        DmnDiagramShapeKind? ArmedTool,
        string[] SelectedKeys,
        bool ContextualActions,
        bool ContextMenu,
        bool DrillDown,
        bool HighlightDropTarget,
        DmnEditingOptions EditingOptions,
        string Culture)
    {
        public bool Equals(RenderState? other) =>
            other is not null
            && ReferenceEquals(View, other.View)
            && Guard.Equals(other.Guard)
            && ReadOnly == other.ReadOnly
            && DiagramKey == other.DiagramKey
            && ArmedTool == other.ArmedTool
            && SelectedKeys.AsSpan().SequenceEqual(other.SelectedKeys)
            && ContextualActions == other.ContextualActions
            && ContextMenu == other.ContextMenu
            && DrillDown == other.DrillDown
            && HighlightDropTarget == other.HighlightDropTarget
            && EditingOptions == other.EditingOptions
            && Culture == other.Culture;

        public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(View), Guard, ReadOnly, DiagramKey, ArmedTool, DrillDown, HighlightDropTarget, Culture);

        public object ToOptions(Dictionary<string, string> strings) => new
        {
            diagramKey = DiagramKey,
            armedTool = ArmedTool,
            selectedKeys = SelectedKeys,
            contextualActions = ContextualActions,
            contextMenu = ContextMenu ? 1 : 0,
            strings,
            drillDown = DrillDown,
            highlightDropTarget = HighlightDropTarget,
            editing = EditingOptions with { HighlightDropTarget = HighlightDropTarget },
        };
    }
}
