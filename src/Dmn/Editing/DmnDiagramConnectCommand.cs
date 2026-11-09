using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Connects two existing semantic elements and optionally adds an explicit edge depiction.</summary>
/// <param name="Kind">The information, knowledge, authority, or association relationship.</param>
/// <param name="Source">The required element or association source.</param>
/// <param name="Target">The requiring element or association target.</param>
/// <param name="Relationship">A new requirement or association shell, with optional explicit id and no endpoints.</param>
/// <param name="Diagram">The destination diagram when an edge is supplied.</param>
/// <param name="Edge">Optional explicit edge and waypoints; its semantic reference is filled when absent.</param>
public sealed record DmnDiagramConnectCommand(
    DmnRelationshipKind Kind,
    DmnElementHandle Source,
    DmnElementHandle Target,
    DmnElement Relationship,
    DmnElementHandle? Diagram = null,
    DmnEdge? Edge = null) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Kind))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_RELATIONSHIP", "The relationship kind is not supported.");
        }

        if ((Diagram is null) != (Edge is null))
        {
            return DmnEditResult.Reject("DMN_DRD_DIAGRAM_REQUIRED", "An edge and its destination diagram must be supplied together.");
        }

        var source = DiagramCommandSupport.FindSemantic(document, Source);
        var target = DiagramCommandSupport.FindSemantic(document, Target);
        if (source is null || target is null) return DiagramCommandSupport.Missing();
        var rule = DmnRelationshipRules.Check(Kind, DiagramCommandSupport.EndpointKind(source), DiagramCommandSupport.EndpointKind(target));
        if (!rule.IsAllowed) return DmnEditResult.Reject(rule.Code!, rule.Reason!);
        if (!DiagramCommandSupport.IsValidId(source.Id) || !DiagramCommandSupport.IsValidId(target.Id))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "Both relationship endpoints need explicit XML ids.");
        }

        var current = DmnXmlWriter.Write(document);
        if (!current.Success) return DmnEditResult.Unsafe(current.Diagnostics);
        if (!DiagramReferenceSafety.HasSingleId(current.Bytes!, source.Id!)
            || !DiagramReferenceSafety.HasSingleId(current.Bytes!, target.Id!))
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "Relationship endpoint XML ids must be unique.");
        }

        var cycle = DiagramRequirementSafety.Check(document, Kind, source, target, current.Bytes!);
        if (cycle is not null) return cycle;
        var candidate = CreateRelationship(document, source, target);
        if (!candidate.IsSuccess) return candidate;
        var edited = candidate.Document!;
        if (Edge is null) return DiagramCommandSupport.Commit(document, edited, checkAddedIds: true);
        if (!DiagramCommandSupport.TryDiagram(edited, Diagram!.Value, out var diagram, out var index))
        {
            return DiagramCommandSupport.Missing();
        }

        if (!DiagramCommandSupport.ValidDepiction(Edge))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Edge geometry must be finite with nonnegative dimensions.");
        }

        var semanticReference = Edge.DmnElementRef ?? DiagramCommandSupport.CreateReference(edited, diagram, Relationship.Id);
        if (!DiagramCommandSupport.RefersTo(semanticReference, Relationship.Id, edited.Definitions.Namespace))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "An edge depiction requires the relationship's XML id and model namespace.");
        }

        var idCounts = DiagramReferenceSafety.CountIds(current.Bytes!);
        if (!DiagramCommandSupport.ValidEndpoint(diagram, Edge.SourceElement, source, edited.Definitions.Namespace, idCounts)
            || !DiagramCommandSupport.ValidEndpoint(diagram, Edge.TargetElement, target, edited.Definitions.Namespace, idCounts))
        {
            return DmnEditResult.Reject("DMN_DRD_EDGE_ENDPOINT", "An explicit edge endpoint does not resolve to the selected semantic element.");
        }

        var edge = Edge with { DmnElementRef = semanticReference };
        edited = DiagramCommandSupport.ReplaceDiagram(edited, index, diagram with { Elements = diagram.Elements.Add(edge) });
        return DiagramCommandSupport.Commit(document, edited, checkAddedIds: true);
    }

    private DmnEditResult CreateRelationship(DmnDocument document, DmnElement source, DmnElement target)
    {
        if (Kind == DmnRelationshipKind.Association)
        {
            if (Relationship is not DmnAssociation { Source: null, Target: null } association)
            {
                return DmnEditResult.Reject("DMN_DRD_INVALID_RELATIONSHIP", "An association needs a new shell without endpoints.");
            }

            var connected = association with
            {
                Source = new DmnElementReference { Href = $"#{source.Id}" },
                Target = new DmnElementReference { Href = $"#{target.Id}" },
            };
            return DmnEditResult.Success(document with { Artifacts = document.Artifacts.Add(connected) });
        }

        if (Relationship is not DmnRequirement { Source: null } requirement || target is not DmnDrgElement owner)
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_RELATIONSHIP", "A requirement needs a new shell and a DRG target.");
        }

        var requirementKind = Kind switch
        {
            DmnRelationshipKind.InformationRequirement => DmnRequirementKind.Information,
            DmnRelationshipKind.KnowledgeRequirement => DmnRequirementKind.Knowledge,
            DmnRelationshipKind.AuthorityRequirement => DmnRequirementKind.Authority,
            _ => throw new InvalidOperationException("The relationship kind was already checked."),
        };
        if (owner.Requirements.Any(item => item.Kind == requirementKind && DiagramCommandSupport.ReferencesId(item.Source, source.Id!)))
        {
            return DmnEditResult.Reject("DMN_DRD_DUPLICATE_RELATIONSHIP", "This requirement already connects the selected elements.");
        }

        var sourceKind = source switch
        {
            DmnDecision => DmnRequirementSourceKind.Decision,
            DmnInputData => DmnRequirementSourceKind.Input,
            DmnBusinessKnowledgeModel or DmnDecisionService => DmnRequirementSourceKind.Knowledge,
            DmnKnowledgeSource => DmnRequirementSourceKind.Authority,
            _ => throw new InvalidOperationException("The relationship endpoint was already checked."),
        };
        var connectedRequirement = requirement with
        {
            Kind = requirementKind,
            SourceKind = sourceKind,
            Source = new DmnElementReference { Href = $"#{source.Id}" },
        };
        var index = document.DrgElements.IndexOf(owner);
        var updated = owner with { Requirements = owner.Requirements.Add(connectedRequirement) };
        return DmnEditResult.Success(document with { DrgElements = document.DrgElements.SetItem(index, updated) });
    }

}
