using Hasseware.AspNetCore.Components.Dmn.Model;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The canvas region of a DMN editor: the DRD canvas while no logic is open, or the kit's logic view
/// in its place while a decision's logic is drilled into. The canvas attaches itself to the
/// cascaded <see cref="DmnCanvasSurface"/> so toolbar parts can drive the viewport without script.
/// </summary>
public sealed partial class DmnEditorCanvas : DmnEditorComponentBase, IDisposable, IHandleEvent
{
    private DmnJointDiagram? _diagram;
    private ElementReference _drill;
    private DmnElementHandle? _focusedDrill;

    /// <summary>Accessible name of the diagram.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The theme name written to <c>data-dmn-theme</c> on the canvas.</summary>
    [Parameter]
    public string? Theme { get; set; }

    /// <summary>The contrast name written to <c>data-dmn-contrast</c> on the canvas.</summary>
    [Parameter]
    public string? Contrast { get; set; }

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

    /// <summary>The kit's view of the decision whose logic is open; it replaces the DRD canvas.</summary>
    [Parameter]
    public RenderFragment<DmnDecision>? LogicContent { get; set; }

    /// <summary>Overlays rendered above the canvas, such as notices.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Selected-shape tools positioned inside the diagram surface.</summary>
    [Parameter]
    public RenderFragment? ContextualActions { get; set; }

    /// <summary>The host-rendered menu; absent content retains the standalone canvas menu.</summary>
    [Parameter]
    public RenderFragment? ContextMenu { get; set; }

    private EventCallback<DmnContextMenuState?> MenuRequestedCallback => ContextMenu is null
        ? default
        : EventCallback.Factory.Create<DmnContextMenuState?>(this, MenuRequested);

    private DmnDecision? Drilled => Context.DrilledDecision;

    private EventCallback<DmnContextualActionsState?> ActionsChangedCallback => ContextualActions is null
        ? default
        : EventCallback.Factory.Create<DmnContextualActionsState?>(this, ActionsChanged);

    private string RegionLabel => Drilled is { } decision
        ? Text("Logic.Region", decision.Name is { Length: > 0 } name ? name : decision.Id ?? Text("Diagram.Decision"))
        : string.IsNullOrWhiteSpace(AriaLabel) ? Text("Editor.Canvas") : AriaLabel;

    /// <inheritdoc />
    public void Dispose() => Surface.Detach(_diagram);

    // Surface notifications repaint their consumers, not the entire diagram on every pointer frame.
    Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object? argument) => callback.InvokeAsync(argument);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        var drilled = Drilled;
        if (drilled is null && _diagram is not null && Context.Projection is not null)
        {
            Surface.Attach(_diagram);
        }
        else
        {
            Surface.Detach(null);
        }

        if (drilled is null)
        {
            _focusedDrill = null;
            if (Context.TakeCanvasFocusRequest())
            {
                await Surface.FocusAsync();
            }
        }
        else if (_focusedDrill != drilled.Handle)
        {
            _focusedDrill = drilled.Handle;
            await FocusDrillAsync();
        }
    }

    private static DmnDiagramView FallbackView(DmnDiagramProjection projection)
    {
        var view = projection.View;
        if (projection.DiagramHandle is null)
        {
            return view;
        }

        bool HasDepiction(string key) => projection.Targets[key].DiagramElementHandle is not null;

        var shapes = view.Shapes.RemoveAll(shape => !HasDepiction(shape.Key));
        var listedInputs = shapes.Where(shape => shape.Kind == DmnDiagramShapeKind.InputData && shape.IsListedInputData == true)
            .Select(shape => shape.Key).ToHashSet(StringComparer.Ordinal);
        // A listed input may use a semantic requirement without an edge depiction.
        bool IsListedRequirement(DmnDiagramEdge edge) => edge.Kind == DmnDiagramEdgeKind.InformationRequirement
            && edge.SourceShapeKey is { } source && listedInputs.Contains(source)
            && edge.TargetShapeKey is { } target && HasDepiction(target);
        var edges = view.Edges.RemoveAll(edge => !HasDepiction(edge.Key) && !IsListedRequirement(edge));
        return view with { Shapes = shapes, Edges = edges };
    }

    private Task ViewportChanged(double zoom)
    {
        Surface.SetZoom(zoom);
        return Task.CompletedTask;
    }

    private void ActionsChanged(DmnContextualActionsState? state)
    {
        if (_diagram is not null) Surface.SetContextualActions(_diagram, state);
    }

    private void MenuRequested(DmnContextMenuState? state)
    {
        if (_diagram is not null) Surface.SetContextMenu(_diagram, state);
    }

    private async Task FocusDrillAsync()
    {
        try
        {
            await _drill.FocusAsync();
        }
        catch (InvalidOperationException)
        {
            // Prerendering, or a test renderer without element focus.
        }
    }
}
