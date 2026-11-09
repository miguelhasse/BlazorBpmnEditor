using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Reconnects an existing depicted relationship without replacing its identity or geometry.</summary>
/// <remarks>
/// Explicit DI endpoints are remapped in every depiction; missing or ambiguous replacement shapes
/// cause refusal. Source-backed requirements cannot change ownership or source-reference XML kind.
/// Use a separate geometry command when new waypoints are desired.
/// </remarks>
public sealed record DmnDiagramReconnectCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Edge,
    DmnElementHandle Source,
    DmnElementHandle Target) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out _)
            || !DiagramCommandSupport.TryDiagramElement<DmnEdge>(diagram, Edge, out var edge, out _))
        {
            return DiagramCommandSupport.Missing();
        }

        var matches = DmnModelTraversal.SemanticNodes(document).OfType<DmnElement>()
            .Where(item => DiagramCommandSupport.RefersTo(edge.DmnElementRef, item.Id, document.Definitions.Namespace))
            .Take(2).ToArray();
        var source = DiagramCommandSupport.FindSemantic(document, Source);
        var target = DiagramCommandSupport.FindSemantic(document, Target);
        if (matches.Length != 1 || source is null || target is null) return DiagramCommandSupport.Missing();
        var relationship = matches[0];
        var kind = relationship switch
        {
            DmnAssociation => DmnRelationshipKind.Association,
            DmnRequirement { Kind: DmnRequirementKind.Information } => DmnRelationshipKind.InformationRequirement,
            DmnRequirement { Kind: DmnRequirementKind.Knowledge } => DmnRelationshipKind.KnowledgeRequirement,
            DmnRequirement { Kind: DmnRequirementKind.Authority } => DmnRelationshipKind.AuthorityRequirement,
            _ => (DmnRelationshipKind?)null,
        };
        if (kind is null) return DiagramCommandSupport.Missing();
        var rule = DmnRelationshipRules.Check(kind.Value, DiagramCommandSupport.EndpointKind(source), DiagramCommandSupport.EndpointKind(target));
        if (!rule.IsAllowed) return DmnEditResult.Reject(rule.Code!, rule.Reason!);
        if (!DiagramCommandSupport.IsValidId(source.Id) || !DiagramCommandSupport.IsValidId(target.Id))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "Both relationship endpoints need explicit XML ids.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        var counts = DiagramReferenceSafety.CountIds(export.Bytes!);
        if (counts.GetValueOrDefault(source.Id!) != 1 || counts.GetValueOrDefault(target.Id!) != 1
            || relationship.Id is null || counts.GetValueOrDefault(relationship.Id) != 1)
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "Relationship and endpoint XML ids must be unique.");
        }

        var endpoints = DiagramCommandSupport.RelationshipEndpoints(document, relationship);
        if (endpoints.Source is null || endpoints.Target is null)
        {
            return DmnEditResult.Reject("DMN_DRD_UNRESOLVED_DEPENDENCY", "Existing relationship endpoints must resolve unambiguously.");
        }

        if (endpoints.Source.Id is null || counts.GetValueOrDefault(endpoints.Source.Id) != 1
            || endpoints.Target.Id is null || counts.GetValueOrDefault(endpoints.Target.Id) != 1
            || edge.Id is not null && counts.GetValueOrDefault(edge.Id) != 1)
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "Existing relationship endpoints and the selected depiction must have unambiguous XML ids.");
        }

        if (endpoints.Source.Handle == Source && endpoints.Target.Handle == Target) return DmnEditResult.NoChange(document);
        DmnDocument candidate;
        if (relationship is DmnAssociation association)
        {
            if (association.Source is null || association.Target is null) return DiagramCommandSupport.Missing();
            candidate = DiagramCommandSupport.ReplaceSemantic(document, association with
            {
                Source = endpoints.Source.Handle == Source ? association.Source : association.Source with { Href = $"#{source.Id}" },
                Target = endpoints.Target.Handle == Target ? association.Target : association.Target with { Href = $"#{target.Id}" },
            })!;
        }
        else
        {
            var requirement = (DmnRequirement)relationship;
            var owner = (DmnDrgElement)endpoints.Target;
            var destination = (DmnDrgElement)target;
            var sourceKind = source switch
            {
                DmnDecision => DmnRequirementSourceKind.Decision,
                DmnInputData => DmnRequirementSourceKind.Input,
                DmnKnowledgeSource => DmnRequirementSourceKind.Authority,
                _ => DmnRequirementSourceKind.Knowledge,
            };
            if (requirement.Source is null) return DiagramCommandSupport.Missing();
            if (owner.Handle != destination.Handle && requirement.SourceIdentity is not null
                || sourceKind != requirement.SourceKind && requirement.Source.SourceIdentity is not null)
            {
                return DmnEditResult.Reject("DMN_DRD_UNSAFE_REPARENT", "Preserved requirement XML cannot change parent or source-reference kind.");
            }

            if (destination.Requirements.Any(item => item.Handle != requirement.Handle && item.Kind == requirement.Kind
                && DiagramCommandSupport.ReferencesId(item.Source, source.Id!)))
            {
                return DmnEditResult.Reject("DMN_DRD_DUPLICATE_RELATIONSHIP", "This requirement already connects the selected elements.");
            }

            var withoutRequirement = owner with { Requirements = owner.Requirements.Remove(requirement) };
            candidate = DiagramCommandSupport.ReplaceSemantic(document, withoutRequirement)!;
            var cycle = DiagramRequirementSafety.Check(candidate, kind.Value, source, target, export.Bytes!);
            if (cycle is not null) return cycle;
            var updated = requirement with
            {
                SourceKind = sourceKind,
                Source = endpoints.Source.Handle == Source ? requirement.Source : requirement.Source with { Href = $"#{source.Id}" },
            };
            var newOwner = (DmnDrgElement)DiagramCommandSupport.FindSemantic(candidate, Target)!;
            // Retain original source order when ownership does not change.
            var requirements = owner.Handle == Target
                ? owner.Requirements.SetItem(owner.Requirements.IndexOf(requirement), updated)
                : newOwner.Requirements.Add(updated);
            candidate = DiagramCommandSupport.ReplaceSemantic(candidate, newOwner with { Requirements = requirements })!;
        }

        var diagrams = candidate.DiagramInterchange!.Diagrams;
        for (var index = 0; index < diagrams.Length; index++)
        {
            var current = diagrams[index];
            var elements = current.Elements;
            for (var position = 0; position < elements.Length; position++)
            {
                if (elements[position] is not DmnEdge depiction
                    || !DiagramCommandSupport.RefersTo(depiction.DmnElementRef, relationship.Id, document.Definitions.Namespace)) continue;
                var sourceReference = RemapEndpoint(depiction.SourceElement, source, current, counts, document);
                var targetReference = RemapEndpoint(depiction.TargetElement, target, current, counts, document);
                if (depiction.SourceElement is not null && sourceReference is null
                    || depiction.TargetElement is not null && targetReference is null)
                {
                    return DmnEditResult.Reject("DMN_DRD_EDGE_ENDPOINT", "Each explicit DI endpoint needs one uniquely identified replacement shape in its diagram.");
                }

                elements = elements.SetItem(position, depiction with { SourceElement = sourceReference, TargetElement = targetReference });
            }

            diagrams = diagrams.SetItem(index, current with { Elements = elements });
        }

        candidate = candidate with { DiagramInterchange = candidate.DiagramInterchange with { Diagrams = diagrams } };
        return DiagramCommandSupport.Commit(document, candidate);
    }

    private static DmnQualifiedName? RemapEndpoint(
        DmnQualifiedName? original,
        DmnElement semantic,
        Model.Di.DmnDiagram diagram,
        Dictionary<string, int> counts,
        DmnDocument document)
    {
        if (original is null) return null;
        if (DiagramCommandSupport.ValidEndpoint(diagram, original, semantic, document.Definitions.Namespace, counts)) return original;
        var shapes = diagram.Elements.OfType<DmnShape>()
            .Where(item => DiagramCommandSupport.RefersTo(item.DmnElementRef, semantic.Id, document.Definitions.Namespace))
            .Take(2).ToArray();
        if (shapes.Length != 1 || !DiagramCommandSupport.IsValidId(shapes[0].Id)
            || counts.GetValueOrDefault(shapes[0].Id!) != 1) return null;
        return DiagramCommandSupport.CreateReference(document, diagram, shapes[0].Id);
    }
}
