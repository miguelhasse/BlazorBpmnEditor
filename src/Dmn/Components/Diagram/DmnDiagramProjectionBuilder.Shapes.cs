using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed partial class DmnDiagramProjectionBuilder
{
    private void ProjectServiceMembers()
    {
        for (var index = 0; index < _shapes.Count; index++)
        {
            var shape = _shapes[index];
            if (!_targets.TryGetValue(shape.Key, out var target)
                || target.SemanticHandle is not { } handle
                || Editing.DiagramCommandSupport.FindSemantic(_document, handle) is not DmnDecisionService service) continue;
            var outputs = MemberKeys(service.OutputDecisions);
            _shapes[index] = shape with
            {
                OutputDecisionKeys = outputs,
                InternalDecisionKeys = MemberKeys(service.EncapsulatedDecisions).Except(outputs).ToImmutableArray(),
            };
        }
    }

    private ImmutableArray<string> MemberKeys(ImmutableArray<DmnElementReference> references) =>
        Items(references).Select(reference => Editing.DiagramCommandSupport.ResolveReference(_document, reference))
            .OfType<DmnDecision>().SelectMany(decision => _shapesBySemantic.GetValueOrDefault(decision) ?? [])
            .Where(shape => shape.Bounds is not null && _targets[shape.Key].DiagramElementHandle is not null)
            .Select(shape => shape.Key).Distinct(StringComparer.Ordinal).ToImmutableArray();

    private void AddDiagramShape(DmnShape source)
    {
        var key = PresentationKey(source, diagramElement: true);
        var semantic = ResolveSemanticQName(source.DmnElementRef, source, key);
        var kind = ShapeKind(semantic);
        if (semantic is not null && !IsShapeElement(semantic))
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                "The diagram shape refers to a semantic element that is not a DRD node or shape artifact.",
                source.Handle, key, source.DmnElementRef?.LexicalValue);
        }
        else if (semantic is not null)
        {
            _representedShapes.Add(semantic);
        }

        var requiresDivider = semantic is DmnDecisionService service
            ? RequiresDivider(service, key)
            : null;
        var divider = DividerWaypoints(source, key);
        if (requiresDivider == true && source.IsCollapsed != true && source.DividerLine is null)
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingRequiredDivider,
                "The expanded decision service requires a divider, but none was supplied.", source.Handle, key);
        }

        if (source.DividerLine is not null && kind != DmnDiagramShapeKind.DecisionService)
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                "A decision-service divider is attached to a non-service or unresolved shape.", source.Handle, key);
        }

        var shape = new DmnDiagramShape
        {
            Key = key,
            Kind = kind,
            ShapeId = source.Id,
            SemanticId = semantic?.Id,
            Name = semantic is null ? source.DmnElementRef?.LexicalValue : SemanticName(semantic),
            Label = source.Label?.Text,
            Bounds = ShapeBounds(source, key),
            LabelBounds = LabelBounds(source, key),
            IsSelected = IsSelected(semantic, source),
            IsListedInputData = source.IsListedInputData,
            IsCollapsed = source.IsCollapsed,
            RequiresDecisionServiceDivider = requiresDivider,
            DecisionServiceDividerWaypoints = divider,
            LogicKind = LogicKind(semantic),
        };
        AddTarget(key, semantic, source);
        AddShape(shape, semantic);
        _shapesByDi.TryAdd(source, shape);
    }

    private void AddUnplacedShape(DmnElement semantic)
    {
        var key = PresentationKey(semantic, diagramElement: false);
        var shape = new DmnDiagramShape
        {
            Key = key,
            Kind = ShapeKind(semantic),
            SemanticId = semantic.Id,
            Name = SemanticName(semantic),
            IsSelected = IsSelected(semantic, null),
            RequiresDecisionServiceDivider = semantic is DmnDecisionService service ? RequiresDivider(service, key) : null,
            LogicKind = LogicKind(semantic),
        };
        AddTarget(key, semantic, null);
        AddShape(shape, semantic);
        Report(DmnDiagramProjectionDiagnosticCode.UnplacedElement,
            "The semantic element has no shape in the active diagram.", semantic.Handle, key,
            severity: DmnDiagramProjectionDiagnosticSeverity.Information);
    }

    private static DmnDiagramDecisionLogicKind LogicKind(DmnElement? semantic) => semantic switch
    {
        DmnDecision { Logic: DmnDecisionTable } => DmnDiagramDecisionLogicKind.DecisionTable,
        DmnDecision { Logic: DmnLiteralExpression } => DmnDiagramDecisionLogicKind.LiteralExpression,
        DmnDecision { Logic: not null } => DmnDiagramDecisionLogicKind.Other,
        _ => DmnDiagramDecisionLogicKind.None,
    };

    private void AddUnsupportedDiagramElement(DmnDiagramElement source)
    {
        var key = PresentationKey(source, diagramElement: true);
        var semantic = ResolveSemanticQName(source.DmnElementRef, source, key);
        var shape = new DmnDiagramShape
        {
            Key = key,
            Kind = DmnDiagramShapeKind.Unknown,
            ShapeId = source.Id,
            SemanticId = semantic?.Id,
            Name = semantic is null ? source.DmnElementRef?.LexicalValue : SemanticName(semantic),
            Label = source.Label?.Text,
            LabelBounds = LabelBounds(source, key),
            IsSelected = IsSelected(semantic, source),
        };
        AddTarget(key, semantic, source);
        _shapes.Add(shape);
        Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
            "The unsupported diagram element is available for inspection without inventing geometry.",
            source.Handle, key);
    }

    private void AddShape(DmnDiagramShape shape, DmnElement? semantic)
    {
        _shapes.Add(shape);
        if (semantic is null)
        {
            return;
        }

        if (!_shapesBySemantic.TryGetValue(semantic, out var shapes))
        {
            shapes = [];
            _shapesBySemantic.Add(semantic, shapes);
        }

        shapes.Add(shape);
    }

    private bool? RequiresDivider(DmnDecisionService service, string key)
    {
        var outputs = new HashSet<DmnElement>(ReferenceEqualityComparer.Instance);
        var encapsulated = new List<DmnElement>();
        var unresolvedOutput = false;
        var unresolvedEncapsulated = false;

        foreach (var reference in Items(service.OutputDecisions))
        {
            var decision = ResolveServiceDecision(reference, service, key, "output decision reference");
            if (decision is null) unresolvedOutput = true;
            else outputs.Add(decision);
        }

        foreach (var reference in Items(service.EncapsulatedDecisions))
        {
            var decision = ResolveServiceDecision(reference, service, key, "encapsulated decision reference");
            if (decision is null) unresolvedEncapsulated = true;
            else encapsulated.Add(decision);
        }

        if (unresolvedEncapsulated || (encapsulated.Count > 0 && unresolvedOutput))
        {
            return null;
        }

        return encapsulated.Any(decision => !outputs.Contains(decision));
    }

    private DmnDecision? ResolveServiceDecision(
        DmnElementReference reference,
        DmnDecisionService service,
        string key,
        string purpose)
    {
        var element = ResolveHref(reference, service, key, purpose);
        if (element is null || element is DmnDecision)
        {
            return element as DmnDecision;
        }

        Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
            $"The {purpose} does not identify a decision.", reference.Handle, key, reference.Href);
        return null;
    }

    private static bool IsShapeElement(DmnElement element) =>
        element is DmnDrgElement or DmnArtifact and not DmnAssociation;

    private static DmnDiagramShapeKind ShapeKind(DmnElement? element) => element switch
    {
        DmnDecision => DmnDiagramShapeKind.Decision,
        DmnInputData => DmnDiagramShapeKind.InputData,
        DmnBusinessKnowledgeModel => DmnDiagramShapeKind.BusinessKnowledgeModel,
        DmnKnowledgeSource => DmnDiagramShapeKind.KnowledgeSource,
        DmnDecisionService => DmnDiagramShapeKind.DecisionService,
        DmnTextAnnotation => DmnDiagramShapeKind.TextAnnotation,
        _ => DmnDiagramShapeKind.Unknown,
    };

    private static string? SemanticName(DmnElement element) => element switch
    {
        DmnNamedElement named => named.Name ?? named.Label,
        DmnTextAnnotation annotation => annotation.Text ?? annotation.Label,
        _ => element.Label,
    };
}
