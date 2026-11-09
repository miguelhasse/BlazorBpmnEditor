using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed partial class DmnDiagramProjectionBuilder
{
    private void AddDiagramEdge(DmnEdge source)
    {
        var key = PresentationKey(source, diagramElement: true);
        var semantic = ResolveSemanticQName(source.DmnElementRef, source, key);
        if (semantic is not null && !IsRelationship(semantic))
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                "The diagram edge refers to a semantic element that is not a DRD relationship.",
                source.Handle, key, source.DmnElementRef?.LexicalValue);
        }
        else if (semantic is not null)
        {
            _representedEdges.Add(semantic);
        }

        var (from, to) = RelationshipEndpoints(semantic, key);
        var edge = new DmnDiagramEdge
        {
            Key = key,
            Kind = EdgeKind(semantic, key),
            EdgeId = source.Id,
            SemanticId = semantic?.Id,
            Name = semantic is null ? source.DmnElementRef?.LexicalValue : SemanticName(semantic),
            Label = source.Label?.Text,
            LabelBounds = LabelBounds(source, key),
            IsSelected = IsSelected(semantic, source),
            AssociationDirection = AssociationDirection(semantic, key),
            SourceShapeKey = EndpointKey(from, source.SourceElement, source, key, "source"),
            TargetShapeKey = EndpointKey(to, source.TargetElement, source, key, "target"),
            Waypoints = EdgeWaypoints(source, key),
        };
        AddTarget(key, semantic, source);
        _edges.Add(edge);
    }

    private void AddUnplacedEdge(DmnElement semantic)
    {
        var key = PresentationKey(semantic, diagramElement: false);
        var (from, to) = RelationshipEndpoints(semantic, key);
        var edge = new DmnDiagramEdge
        {
            Key = key,
            Kind = EdgeKind(semantic, key),
            SemanticId = semantic.Id,
            Name = SemanticName(semantic),
            IsSelected = IsSelected(semantic, null),
            AssociationDirection = AssociationDirection(semantic, key),
            SourceShapeKey = EndpointKey(from, null, null, key, "source"),
            TargetShapeKey = EndpointKey(to, null, null, key, "target"),
        };
        AddTarget(key, semantic, null);
        _edges.Add(edge);
        Report(DmnDiagramProjectionDiagnosticCode.UnplacedElement,
            "The semantic relationship has no edge in the active diagram.", semantic.Handle, key,
            severity: DmnDiagramProjectionDiagnosticSeverity.Information);
    }

    private (DmnElement? Source, DmnElement? Target) RelationshipEndpoints(DmnElement? semantic, string key)
    {
        if (semantic is DmnAssociation association)
        {
            return (
                ResolveHref(association.Source, association, key, "association source"),
                ResolveHref(association.Target, association, key, "association target"));
        }

        if (semantic is not DmnRequirement requirement)
        {
            return (null, null);
        }

        var source = ResolveHref(requirement.Source, requirement, key, "requirement source");
        if (source is not null && !ValidRequirementSource(requirement, source))
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                "The requirement source does not match the declared requirement and source kinds.",
                requirement.Source?.Handle ?? requirement.Handle, key, requirement.Source?.Href);
            source = null;
        }

        if (!_requirementOwners.TryGetValue(requirement, out var owners) || owners.Count != 1)
        {
            Report(DmnDiagramProjectionDiagnosticCode.AmbiguousRequirementOwner,
                "The requirement does not have exactly one semantic owner.", requirement.Handle, key);
            return (source, null);
        }

        return (source, owners[0]);
    }

    private string? EndpointKey(
        DmnElement? semantic,
        DmnQualifiedName? explicitReference,
        DmnEdge? source,
        string key,
        string endpoint)
    {
        if (explicitReference is not null && source is not null)
        {
            var resolved = ResolveQName(explicitReference, source, key, $"{endpoint} diagram endpoint");
            if (resolved is null)
            {
                return null;
            }

            if (resolved is not DmnShape diShape)
            {
                Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                    $"The {endpoint} diagram endpoint does not identify a shape.",
                    source.Handle, key, explicitReference.LexicalValue);
                return null;
            }

            if (!_shapesByDi.TryGetValue(diShape, out var shape))
            {
                Report(DmnDiagramProjectionDiagnosticCode.MissingEndpointShape,
                    $"The {endpoint} diagram endpoint is not a shape in the active diagram.",
                    source.Handle, key, explicitReference.LexicalValue);
                return null;
            }

            if (semantic is null)
            {
                return null;
            }

            if (!_shapesBySemantic.TryGetValue(semantic, out var candidates) || !candidates.Contains(shape))
            {
                Report(DmnDiagramProjectionDiagnosticCode.EndpointMismatch,
                    $"The {endpoint} diagram endpoint does not represent the semantic endpoint.",
                    source.Handle, key, explicitReference.LexicalValue);
                return null;
            }

            return shape.Key;
        }

        if (semantic is null)
        {
            return null;
        }

        if (!_shapesBySemantic.TryGetValue(semantic, out var shapes) || shapes.Count == 0)
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingEndpointShape,
                $"The {endpoint} semantic endpoint has no shape in the active view.", semantic.Handle, key);
            return null;
        }

        if (shapes.Count > 1)
        {
            Report(DmnDiagramProjectionDiagnosticCode.AmbiguousEndpoint,
                $"The {endpoint} semantic endpoint has multiple shapes; no shape was chosen.",
                semantic.Handle, key);
            return null;
        }

        return shapes[0].Key;
    }

    private DmnDiagramEdgeKind EdgeKind(DmnElement? element, string key)
    {
        if (element is DmnAssociation)
        {
            return DmnDiagramEdgeKind.Association;
        }

        if (element is not DmnRequirement requirement)
        {
            return DmnDiagramEdgeKind.Unknown;
        }

        var kind = requirement.Kind switch
        {
            DmnRequirementKind.Information => DmnDiagramEdgeKind.InformationRequirement,
            DmnRequirementKind.Knowledge => DmnDiagramEdgeKind.KnowledgeRequirement,
            DmnRequirementKind.Authority => DmnDiagramEdgeKind.AuthorityRequirement,
            _ => DmnDiagramEdgeKind.Unknown,
        };
        if (kind == DmnDiagramEdgeKind.Unknown)
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
                "The requirement kind is not a supported DRD relationship.", requirement.Handle, key);
        }

        return kind;
    }

    private DmnDiagramAssociationDirection AssociationDirection(DmnElement? element, string key)
    {
        if (element is not DmnAssociation association || association.AssociationDirection is null or "None")
        {
            return DmnDiagramAssociationDirection.None;
        }

        if (association.AssociationDirection == "One")
        {
            return DmnDiagramAssociationDirection.One;
        }

        if (association.AssociationDirection == "Both")
        {
            return DmnDiagramAssociationDirection.Both;
        }

        Report(DmnDiagramProjectionDiagnosticCode.InvalidAssociationDirection,
            "The association direction is not a standard value; no arrowhead was assumed.",
            association.Handle, key, association.AssociationDirection);
        return DmnDiagramAssociationDirection.None;
    }

    private static bool IsRelationship(DmnElement element) => element is DmnRequirement or DmnAssociation;

    private static bool ValidRequirementSource(DmnRequirement requirement, DmnElement element) =>
        (requirement.Kind, requirement.SourceKind, element) switch
        {
            (DmnRequirementKind.Information, DmnRequirementSourceKind.Input, DmnInputData) => true,
            (DmnRequirementKind.Information, DmnRequirementSourceKind.Decision, DmnDecision) => true,
            (DmnRequirementKind.Knowledge, DmnRequirementSourceKind.Knowledge, DmnBusinessKnowledgeModel or DmnDecisionService) => true,
            (DmnRequirementKind.Authority, DmnRequirementSourceKind.Authority, DmnKnowledgeSource) => true,
            (DmnRequirementKind.Authority, DmnRequirementSourceKind.Decision, DmnDecision) => true,
            (DmnRequirementKind.Authority, DmnRequirementSourceKind.Input, DmnInputData) => true,
            _ => false,
        };
}
