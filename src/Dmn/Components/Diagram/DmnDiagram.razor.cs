using System.Collections.Immutable;

using Hasseware.AspNetCore.Components.Dmn.Resources;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A shared, non-editing SVG view of supplied DRD geometry.</summary>
public partial class DmnDiagram : ComponentBase
{
    private static readonly List<DmnDiagramShape> EmptyListedInputs = [];
    private readonly string _markerPrefix = $"dmn-diagram-{Guid.NewGuid():N}";
    private readonly Dictionary<ItemKey, ElementReference> _elementReferences = [];
    private readonly Dictionary<ItemKey, DmnDiagramElementReference> _targets = [];
    private readonly List<ItemKey> _readingOrder = [];
    private readonly List<DmnDiagramShape> _positionedShapes = [];
    private readonly List<DmnDiagramShape> _unpositionedShapes = [];
    private readonly List<DmnDiagramShape> _listedShapes = [];
    private readonly List<DmnDiagramEdge> _positionedEdges = [];
    private readonly List<DmnDiagramEdge> _unpositionedEdges = [];
    private readonly List<DmnDiagramEdge> _listedEdges = [];
    private readonly List<string> _geometryIssues = [];
    private readonly Dictionary<string, List<DmnDiagramShape>> _listedInputsByDecision = new(StringComparer.Ordinal);
    private readonly HashSet<string> _mappedListedInputKeys = new(StringComparer.Ordinal);
    private DmnDiagramLabels _localizedLabels = new();
    private ItemKey? _focusedKey;
    private string? _viewBox;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>Presentation data. The owner remains responsible for model and selection state.</summary>
    [Parameter]
    public DmnDiagramView Diagram { get; set; } = new();

    /// <summary>Prevents edit gesture requests, but still permits selection and inspection.</summary>
    [Parameter]
    public bool ReadOnly { get; set; } = true;

    /// <summary>
    /// Optional text overrides. Null uses the registered localizer or built-in resources.
    /// </summary>
    [Parameter]
    public DmnDiagramLabels? Labels { get; set; }

    /// <summary>Optional accessible diagram name overriding the localized default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Additional wrapper CSS classes.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>The owner may accept, modify, or ignore this request.</summary>
    [Parameter]
    public EventCallback<DmnDiagramSelectionRequest> SelectionRequested { get; set; }

    /// <summary>Reports inspect, rename, and delete gestures without performing edits.</summary>
    [Parameter]
    public EventCallback<DmnDiagramGestureRequest> GestureRequested { get; set; }

    /// <summary>Moves focus to the current or first diagram item, when one is rendered.</summary>
    public async Task<bool> FocusAsync()
    {
        return _focusedKey is { } key && await FocusItemAsync(key);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Diagram);
        if (Labels is null)
        {
            _localizedLabels = Services.GetService(typeof(IStringLocalizer<DmnStrings>)) is IStringLocalizer<DmnStrings> localizer
                ? DmnDiagramLabels.FromLocalizer(localizer)
                : new DmnDiagramLabels();
        }

        _targets.Clear();
        _readingOrder.Clear();
        _positionedShapes.Clear();
        _unpositionedShapes.Clear();
        _listedShapes.Clear();
        _positionedEdges.Clear();
        _unpositionedEdges.Clear();
        _listedEdges.Clear();
        _geometryIssues.Clear();
        _listedInputsByDecision.Clear();
        _mappedListedInputKeys.Clear();

        foreach (var shape in Shapes)
        {
            AddShape(shape);
        }

        foreach (var edge in Edges)
        {
            AddEdge(edge);
        }

        MapListedInputs();

        foreach (var key in _elementReferences.Keys.Where(key => !_targets.ContainsKey(key)).ToArray())
        {
            _elementReferences.Remove(key);
        }

        if (_focusedKey is not { } focused || !_targets.ContainsKey(focused))
        {
            _focusedKey = InitialFocus();
        }

        var viewport = Diagram.Viewport ?? DmnDiagramGeometry.AutomaticViewport(_positionedShapes, _positionedEdges);
        if (viewport is { } value && (!DmnDiagramGeometry.HasBounds(value) || value.Width <= 0 || value.Height <= 0))
        {
            throw new InvalidOperationException("The diagram display viewport must have finite, positive dimensions.");
        }

        _viewBox = viewport is { } bounds ? DmnDiagramGeometry.ViewBox(bounds) : null;
    }

    private ImmutableArray<DmnDiagramShape> Shapes => Diagram.Shapes.IsDefault ? [] : Diagram.Shapes;

    private ImmutableArray<DmnDiagramEdge> Edges => Diagram.Edges.IsDefault ? [] : Diagram.Edges;

    private bool HasPositionedElements => _positionedShapes.Count > 0 || _positionedEdges.Count > 0;

    private bool HasUnpositionedElements => _unpositionedShapes.Count > 0 || _unpositionedEdges.Count > 0;

    private DmnDiagramLabels EffectiveLabels => Labels ?? _localizedLabels;

    private string WrapperClass => string.IsNullOrWhiteSpace(Class) ? "dmn-diagram" : $"dmn-diagram {Class}";

    private string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel)
        ? string.IsNullOrWhiteSpace(Diagram.Name) ? EffectiveLabels.Diagram : $"{EffectiveLabels.Diagram}: {Diagram.Name}"
        : AriaLabel;

    private string InformationMarker => $"{_markerPrefix}-information";

    private string KnowledgeMarker => $"{_markerPrefix}-knowledge";

    private string AuthorityMarker => $"{_markerPrefix}-authority";

    private string AssociationMarker => $"{_markerPrefix}-association";

    private void AddShape(DmnDiagramShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        var key = KeyOf(shape);
        AddTarget(key, shape.ShapeId, shape.SemanticId);

        if (shape.Kind == DmnDiagramShapeKind.InputData && shape.IsListedInputData == true)
        {
            _listedShapes.Add(shape);
        }
        else if (DmnDiagramGeometry.HasBounds(shape.Bounds))
        {
            _positionedShapes.Add(shape);
        }
        else
        {
            _unpositionedShapes.Add(shape);
        }

        if (shape.Kind == DmnDiagramShapeKind.DecisionService
            && shape.IsCollapsed != true
            && shape.RequiresDecisionServiceDivider == true
            && shape.DecisionServiceDividerWaypoints.IsDefaultOrEmpty)
        {
            _geometryIssues.Add($"{AccessibleName(shape)}: {EffectiveLabels.MissingDivider}.");
        }
        else if (shape.Kind == DmnDiagramShapeKind.DecisionService
            && !shape.DecisionServiceDividerWaypoints.IsDefaultOrEmpty
            && !DmnDiagramGeometry.HasWaypoints(shape.DecisionServiceDividerWaypoints))
        {
            _geometryIssues.Add($"{AccessibleName(shape)}: {EffectiveLabels.InvalidDivider}.");
        }

        if (shape.LabelBounds is not null && !DmnDiagramGeometry.HasBounds(shape.LabelBounds))
        {
            _geometryIssues.Add($"{AccessibleName(shape)}: {EffectiveLabels.InvalidLabelBounds}.");
        }
    }

    private void MapListedInputs()
    {
        var inputs = _listedShapes.ToDictionary(shape => shape.Key, StringComparer.Ordinal);
        var decisions = Shapes.Where(shape => shape.Kind == DmnDiagramShapeKind.Decision)
            .ToDictionary(shape => shape.Key, StringComparer.Ordinal);
        var listedEdgeKeys = new HashSet<string>(StringComparer.Ordinal);
        var listedPairs = new HashSet<(string InputKey, string DecisionKey)>();

        foreach (var edge in Edges)
        {
            if (edge.Kind != DmnDiagramEdgeKind.InformationRequirement
                || edge.SourceShapeKey is not { } sourceKey
                || edge.TargetShapeKey is not { } targetKey
                || !inputs.TryGetValue(sourceKey, out var input)
                || !decisions.ContainsKey(targetKey))
            {
                continue;
            }

            if (!_listedInputsByDecision.TryGetValue(targetKey, out var items))
            {
                items = [];
                _listedInputsByDecision.Add(targetKey, items);
            }

            if (listedPairs.Add((input.Key, targetKey)))
            {
                items.Add(input);
            }

            _mappedListedInputKeys.Add(input.Key);
            listedEdgeKeys.Add(edge.Key);
            _listedEdges.Add(edge);
        }

        _positionedEdges.RemoveAll(edge => listedEdgeKeys.Contains(edge.Key));
        _unpositionedEdges.RemoveAll(edge => listedEdgeKeys.Contains(edge.Key));
    }

    private void AddEdge(DmnDiagramEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        var key = KeyOf(edge);
        AddTarget(key, edge.EdgeId, edge.SemanticId);

        if (DmnDiagramGeometry.HasWaypoints(edge.Waypoints))
        {
            _positionedEdges.Add(edge);
        }
        else
        {
            _unpositionedEdges.Add(edge);
        }

        if (edge.LabelBounds is not null && !DmnDiagramGeometry.HasBounds(edge.LabelBounds))
        {
            _geometryIssues.Add($"{AccessibleName(edge)}: {EffectiveLabels.InvalidLabelBounds}.");
        }
    }

    private void AddTarget(ItemKey key, string? diagramElementId, string? semanticId)
    {
        if (string.IsNullOrWhiteSpace(key.Key))
        {
            throw new ArgumentException("Every diagram element must have a nonempty stable presentation key.", nameof(key));
        }

        var target = new DmnDiagramElementReference(key.Kind, key.Key, diagramElementId, semanticId);
        if (!_targets.TryAdd(key, target))
        {
            throw new ArgumentException($"Duplicate diagram {key.Kind} key '{key.Key}'.", nameof(key));
        }

        _readingOrder.Add(key);
    }

    private ItemKey? InitialFocus()
    {
        foreach (var shape in Shapes)
        {
            if (shape.IsSelected)
            {
                return KeyOf(shape);
            }
        }

        foreach (var edge in Edges)
        {
            if (edge.IsSelected)
            {
                return KeyOf(edge);
            }
        }

        return _readingOrder.Count == 0 ? null : _readingOrder[0];
    }

    private static ItemKey KeyOf(DmnDiagramShape shape) => new(DmnDiagramElementKind.Shape, shape.Key);

    private static ItemKey KeyOf(DmnDiagramEdge edge) => new(DmnDiagramElementKind.Edge, edge.Key);

    private int TabIndex(ItemKey key) => _focusedKey == key ? 0 : -1;

    private void HandleFocus(ItemKey key)
    {
        if (_targets.ContainsKey(key))
        {
            _focusedKey = key;
        }
    }

    private async Task<bool> FocusItemAsync(ItemKey key)
    {
        if (!_targets.ContainsKey(key) || !_elementReferences.TryGetValue(key, out var element))
        {
            return false;
        }

        _focusedKey = key;
        await element.FocusAsync();
        return true;
    }

    private async Task HandleClickAsync(ItemKey key, MouseEventArgs args)
    {
        if (args.Button != 0 || !_targets.ContainsKey(key))
        {
            return;
        }

        await FocusItemAsync(key);
        await RequestSelectionAsync(key, SelectionMode(args.CtrlKey, args.MetaKey, args.ShiftKey));
    }

    private Task HandleCanvasClickAsync(MouseEventArgs args)
    {
        return args.Button == 0
            ? SelectionRequested.InvokeAsync(new DmnDiagramSelectionRequest(null, DmnDiagramSelectionMode.Replace))
            : Task.CompletedTask;
    }

    private Task HandleDoubleClickAsync(ItemKey key, MouseEventArgs args)
    {
        return args.Button == 0
            ? RequestGestureAsync(key, DmnDiagramGestureKind.Inspect)
            : Task.CompletedTask;
    }

    private async Task HandleKeyDownAsync(ItemKey key, KeyboardEventArgs args)
    {
        if (!_targets.ContainsKey(key))
        {
            return;
        }

        if (args.Key is " " or "Spacebar")
        {
            await RequestSelectionAsync(key, SelectionMode(args.CtrlKey, args.MetaKey, args.ShiftKey));
            return;
        }

        if (args.Key == "Enter" && !args.Repeat)
        {
            await RequestSelectionAsync(key, SelectionMode(args.CtrlKey, args.MetaKey, args.ShiftKey));
            await RequestGestureAsync(key, DmnDiagramGestureKind.Inspect);
            return;
        }

        if (!args.CtrlKey && !args.MetaKey && !args.AltKey && !args.Repeat)
        {
            if (args.Key == "Delete")
            {
                await RequestGestureAsync(key, DmnDiagramGestureKind.Delete);
                return;
            }

            if (args.Key == "F2")
            {
                await RequestGestureAsync(key, DmnDiagramGestureKind.Rename);
                return;
            }
        }

        if (args.CtrlKey || args.MetaKey || args.AltKey)
        {
            return;
        }

        var index = _readingOrder.IndexOf(key);
        var next = args.Key switch
        {
            "ArrowRight" or "ArrowDown" when index < _readingOrder.Count - 1 => index + 1,
            "ArrowLeft" or "ArrowUp" when index > 0 => index - 1,
            "Home" => 0,
            "End" => _readingOrder.Count - 1,
            _ => index,
        };

        if (next != index && next >= 0 && next < _readingOrder.Count)
        {
            var destination = _readingOrder[next];
            await FocusItemAsync(destination);
            await RequestSelectionAsync(destination, args.ShiftKey ? DmnDiagramSelectionMode.Extend : DmnDiagramSelectionMode.Replace);
        }
    }

    private Task RequestSelectionAsync(ItemKey key, DmnDiagramSelectionMode mode) =>
        _targets.TryGetValue(key, out var target)
            ? SelectionRequested.InvokeAsync(new DmnDiagramSelectionRequest(target, mode))
            : Task.CompletedTask;

    private Task RequestGestureAsync(ItemKey key, DmnDiagramGestureKind kind) =>
        (kind == DmnDiagramGestureKind.Inspect || !ReadOnly) && _targets.TryGetValue(key, out var target)
            ? GestureRequested.InvokeAsync(new DmnDiagramGestureRequest(target, kind))
            : Task.CompletedTask;

    private static DmnDiagramSelectionMode SelectionMode(bool control, bool meta, bool shift) => shift
        ? DmnDiagramSelectionMode.Extend
        : control || meta ? DmnDiagramSelectionMode.Toggle : DmnDiagramSelectionMode.Replace;

    private string AccessibleName(DmnDiagramShape shape)
    {
        var name = $"{ShapeName(shape.Kind)}: {DisplayName(shape.Label, shape.Name, shape.SemanticId, shape.ShapeId)}";
        return shape.Kind == DmnDiagramShapeKind.DecisionService && shape.IsCollapsed == true
            ? $"{name}. {EffectiveLabels.Collapsed}"
            : name;
    }

    private string AccessibleName(DmnDiagramEdge edge) =>
        $"{EdgeName(edge.Kind)}: {DisplayName(edge.Label, edge.Name, edge.SemanticId, edge.EdgeId)}";

    private string ListedAccessibleName(DmnDiagramShape shape) =>
        _mappedListedInputKeys.Contains(shape.Key)
            ? AccessibleName(shape)
            : $"{AccessibleName(shape)}. {EffectiveLabels.ListedInputWithoutDecision}";

    private string DisplayName(string? name, string? label, string? semanticId, string? diagramElementId) =>
        new[] { name, label, semanticId, diagramElementId }.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? EffectiveLabels.Unnamed;

    private string ShapeName(DmnDiagramShapeKind kind) => kind switch
    {
        DmnDiagramShapeKind.Decision => EffectiveLabels.Decision,
        DmnDiagramShapeKind.InputData => EffectiveLabels.InputData,
        DmnDiagramShapeKind.BusinessKnowledgeModel => EffectiveLabels.BusinessKnowledgeModel,
        DmnDiagramShapeKind.KnowledgeSource => EffectiveLabels.KnowledgeSource,
        DmnDiagramShapeKind.DecisionService => EffectiveLabels.DecisionService,
        DmnDiagramShapeKind.TextAnnotation => EffectiveLabels.TextAnnotation,
        _ => EffectiveLabels.UnknownShape,
    };

    private string EdgeName(DmnDiagramEdgeKind kind) => kind switch
    {
        DmnDiagramEdgeKind.InformationRequirement => EffectiveLabels.InformationRequirement,
        DmnDiagramEdgeKind.KnowledgeRequirement => EffectiveLabels.KnowledgeRequirement,
        DmnDiagramEdgeKind.AuthorityRequirement => EffectiveLabels.AuthorityRequirement,
        DmnDiagramEdgeKind.Association => EffectiveLabels.Association,
        _ => EffectiveLabels.UnknownEdge,
    };

    private static string ShapeToken(DmnDiagramShapeKind kind) => kind switch
    {
        DmnDiagramShapeKind.Decision => "decision",
        DmnDiagramShapeKind.InputData => "input-data",
        DmnDiagramShapeKind.BusinessKnowledgeModel => "business-knowledge-model",
        DmnDiagramShapeKind.KnowledgeSource => "knowledge-source",
        DmnDiagramShapeKind.DecisionService => "decision-service",
        DmnDiagramShapeKind.TextAnnotation => "text-annotation",
        _ => "unknown",
    };

    private static string EdgeToken(DmnDiagramEdgeKind kind) => kind switch
    {
        DmnDiagramEdgeKind.InformationRequirement => "information-requirement",
        DmnDiagramEdgeKind.KnowledgeRequirement => "knowledge-requirement",
        DmnDiagramEdgeKind.AuthorityRequirement => "authority-requirement",
        DmnDiagramEdgeKind.Association => "association",
        _ => "unknown",
    };

    private string? MarkerEnd(DmnDiagramEdge edge) => edge.Kind switch
    {
        DmnDiagramEdgeKind.InformationRequirement => Marker(InformationMarker),
        DmnDiagramEdgeKind.KnowledgeRequirement => Marker(KnowledgeMarker),
        DmnDiagramEdgeKind.AuthorityRequirement => Marker(AuthorityMarker),
        DmnDiagramEdgeKind.Association when edge.AssociationDirection is DmnDiagramAssociationDirection.One
            or DmnDiagramAssociationDirection.Both => Marker(AssociationMarker),
        _ => null,
    };

    private string? MarkerStart(DmnDiagramEdge edge) =>
        edge.Kind == DmnDiagramEdgeKind.Association && edge.AssociationDirection == DmnDiagramAssociationDirection.Both
            ? Marker(AssociationMarker)
            : null;

    private static string Marker(string id) => $"url(#{id})";

    private static string ShapeText(DmnDiagramShape shape) => shape.Label ?? shape.Name ?? string.Empty;

    private static string EdgeText(DmnDiagramEdge edge) => edge.Label ?? edge.Name ?? string.Empty;

    private static double TextX(DmnDiagramShape shape)
    {
        if (DmnDiagramGeometry.HasBounds(shape.LabelBounds))
        {
            return shape.LabelBounds!.Value.X + (shape.LabelBounds.Value.Width / 2);
        }

        var bounds = shape.Bounds!.Value;
        return shape.Kind == DmnDiagramShapeKind.TextAnnotation
            ? bounds.X + Math.Min(10, bounds.Width)
            : bounds.X + (bounds.Width / 2);
    }

    private double TextY(DmnDiagramShape shape)
    {
        if (DmnDiagramGeometry.HasBounds(shape.LabelBounds))
        {
            return shape.LabelBounds!.Value.Y + (shape.LabelBounds.Value.Height / 2);
        }

        var bounds = shape.Bounds!.Value;
        if (shape.Kind == DmnDiagramShapeKind.Decision && ListedInputs(shape).Count > 0)
        {
            return bounds.Y + (bounds.Height * 0.21);
        }

        return shape.Kind == DmnDiagramShapeKind.DecisionService && shape.IsCollapsed != true
            ? bounds.Y + Math.Min(12, bounds.Height / 2)
            : bounds.Y + (bounds.Height / 2);
    }

    private List<DmnDiagramShape> ListedInputs(DmnDiagramShape shape) =>
        _listedInputsByDecision.TryGetValue(shape.Key, out var inputs) ? inputs : EmptyListedInputs;

    private readonly record struct ItemKey(DmnDiagramElementKind Kind, string Key);
}
