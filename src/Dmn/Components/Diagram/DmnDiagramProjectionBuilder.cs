using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed partial class DmnDiagramProjectionBuilder
{
    private readonly DmnDocument _document;
    private readonly DmnElementHandle? _requestedDiagram;
    private readonly DmnEditorSelection? _selection;
    private readonly Dictionary<string, List<DmnNode?>> _identifiers = new(StringComparer.Ordinal);
    private readonly Dictionary<DmnElementHandle, int> _handleCounts = [];
    private readonly Dictionary<string, DmnDiagramProjectionTarget> _targets = new(StringComparer.Ordinal);
    private readonly List<DmnDiagramProjectionDiagnostic> _diagnostics = [];
    private readonly List<DmnDiagramShape> _shapes = [];
    private readonly List<DmnDiagramEdge> _edges = [];
    private readonly List<DmnElement> _relationships = [];
    private readonly Dictionary<DmnRequirement, List<DmnDrgElement>> _requirementOwners = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<DmnElement> _representedShapes = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<DmnElement> _representedEdges = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DmnElement, List<DmnDiagramShape>> _shapesBySemantic = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DmnShape, DmnDiagramShape> _shapesByDi = new(ReferenceEqualityComparer.Instance);
    private DmnDiagramModel? _activeDiagram;
    private bool _identityIndexIncomplete;

    public DmnDiagramProjectionBuilder(
        DmnDocument document,
        DmnElementHandle? requestedDiagram,
        DmnEditorSelection? selection)
    {
        _document = document;
        _requestedDiagram = requestedDiagram;
        _selection = selection;
    }

    public DmnDiagramProjection Build()
    {
        IndexIdentities();
        CollectRelationships();
        _activeDiagram = SelectDiagram();

        foreach (var shape in Items(_activeDiagram?.Elements).OfType<DmnShape>())
        {
            AddDiagramShape(shape);
        }

        var diagramElements = Items(_activeDiagram?.Elements);
        for (var index = 0; index < diagramElements.Length; index++)
        {
            if (diagramElements[index] is null)
            {
                Report(DmnDiagramProjectionDiagnosticCode.InvalidDiagramElement,
                    $"Diagram element at index {index} is null and cannot be projected.", _activeDiagram?.Handle);
            }
        }

        foreach (var element in Items(_activeDiagram?.Elements)
            .OfType<DmnDiagramElement>().Where(static element => element is not DmnShape and not DmnEdge))
        {
            AddUnsupportedDiagramElement(element);
        }

        foreach (var element in Items(_document.DrgElements).Cast<DmnElement>()
            .Concat(Items(_document.Artifacts).Where(static artifact => artifact is not DmnAssociation)))
        {
            if (!_representedShapes.Contains(element))
            {
                AddUnplacedShape(element);
            }
        }

        foreach (var edge in Items(_activeDiagram?.Elements).OfType<DmnEdge>())
        {
            AddDiagramEdge(edge);
        }

        ProjectServiceMembers();

        foreach (var relationship in _relationships)
        {
            if (!_representedEdges.Contains(relationship))
            {
                AddUnplacedEdge(relationship);
            }
        }

        return new DmnDiagramProjection(
            new DmnDiagramView
            {
                DiagramId = _activeDiagram?.Id,
                Name = _activeDiagram?.Name,
                UseAlternativeInputDataShape = _activeDiagram?.UseAlternativeInputDataShape == true,
                Shapes = _shapes.ToImmutableArray(),
                Edges = _edges.ToImmutableArray(),
            },
            _activeDiagram?.Handle,
            _targets.ToImmutableDictionary(StringComparer.Ordinal),
            _diagnostics.ToImmutableArray());
    }

    private static ImmutableArray<T> Items<T>(ImmutableArray<T> items) => items.IsDefault ? [] : items;

    private static ImmutableArray<T> Items<T>(ImmutableArray<T>? items) =>
        items is { IsDefault: false } value ? value : [];

    private void CollectRelationships()
    {
        foreach (var owner in Items(_document.DrgElements))
        {
            foreach (var requirement in Items(owner.Requirements))
            {
                _relationships.Add(requirement);
                if (!_requirementOwners.TryGetValue(requirement, out var owners))
                {
                    owners = [];
                    _requirementOwners.Add(requirement, owners);
                }

                owners.Add(owner);
            }
        }

        _relationships.AddRange(Items(_document.Artifacts).OfType<DmnAssociation>());
    }

    private DmnDiagramModel? SelectDiagram()
    {
        var diagrams = Items(_document.DiagramInterchange?.Diagrams).ToArray();
        for (var index = 0; index < diagrams.Length; index++)
        {
            if (diagrams[index] is null)
            {
                Report(DmnDiagramProjectionDiagnosticCode.InvalidDiagram,
                    $"Diagram at index {index} is null and cannot be selected.", _document.DiagramInterchange?.Handle);
            }
        }

        if (_requestedDiagram is not { } requested)
        {
            if (diagrams.Length > 0)
            {
                var first = diagrams[0];
                if (first is null)
                {
                    return null;
                }

                if (diagrams.Count(diagram => diagram is not null && diagram.Handle == first.Handle) == 1)
                {
                    return first;
                }

                Report(DmnDiagramProjectionDiagnosticCode.AmbiguousDiagramHandle,
                    "The first diagram's handle is not unique; no diagram was selected.",
                    first.Handle, severity: DmnDiagramProjectionDiagnosticSeverity.Error);
                return null;
            }

            Report(DmnDiagramProjectionDiagnosticCode.NoDiagram,
                "The document has no DMNDI diagram; semantic elements remain unplaced.",
                severity: DmnDiagramProjectionDiagnosticSeverity.Information);
            return null;
        }

        var matches = diagrams.Where(diagram => diagram is not null && diagram.Handle == requested).ToArray();
        if (matches.Length == 1)
        {
            return matches[0];
        }

        Report(
            matches.Length == 0
                ? DmnDiagramProjectionDiagnosticCode.DiagramNotFound
                : DmnDiagramProjectionDiagnosticCode.AmbiguousDiagramHandle,
            matches.Length == 0
                ? "The requested diagram handle does not exist; no other diagram was selected."
                : "The requested diagram handle is not unique; no diagram was selected.",
            requested,
            severity: DmnDiagramProjectionDiagnosticSeverity.Error);
        return null;
    }

    private string PresentationKey(DmnNode node, bool diagramElement)
    {
        var stem = $"{(diagramElement ? "di" : "semantic")}:{node.Handle}";
        var key = stem;
        var suffix = 2;
        while (_targets.ContainsKey(key))
        {
            key = $"{stem}:{suffix++}";
        }

        return key;
    }

    private void AddTarget(string key, DmnElement? semantic, DmnDiagramElement? diagramElement)
    {
        _targets.Add(key, new DmnDiagramProjectionTarget(semantic?.Handle, diagramElement?.Handle, diagramElement));
    }

    private bool IsSelected(DmnElement? semantic, DmnDiagramElement? diagramElement)
    {
        if (_selection?.DiagramElement is { } selectedDiagramElement)
        {
            return diagramElement is not null
                && diagramElement.Handle == selectedDiagramElement
                && (!_selection.Diagram.HasValue || _selection.Diagram == _activeDiagram?.Handle)
                && IsUniqueHandle(selectedDiagramElement);
        }

        return semantic is not null
            && _selection?.Element == semantic.Handle
            && IsUniqueHandle(semantic.Handle);
    }

    private bool IsUniqueHandle(DmnElementHandle handle) =>
        _handleCounts.TryGetValue(handle, out var count) && count == 1;

    private void Report(
        DmnDiagramProjectionDiagnosticCode code,
        string message,
        DmnElementHandle? subject = null,
        string? presentationKey = null,
        string? reference = null,
        int? waypointIndex = null,
        DmnDiagramProjectionDiagnosticSeverity severity = DmnDiagramProjectionDiagnosticSeverity.Warning)
    {
        _diagnostics.Add(new DmnDiagramProjectionDiagnostic(
            code, severity, message, subject, presentationKey, reference, waypointIndex));
    }
}
