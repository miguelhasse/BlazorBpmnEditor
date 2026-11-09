using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Adds or removes one local decision-service member without changing other references.</summary>
public sealed record DmnDiagramSetServiceMembershipCommand(
    DmnElementHandle Service,
    DmnElementHandle Member,
    DiagramServiceMembershipKind Kind,
    bool Include) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Kind))
        {
            return DmnEditResult.Reject("DMN_DRD_MEMBERSHIP_KIND", "The service membership kind is not supported.");
        }

        var service = DiagramCommandSupport.FindSemantic(document, Service) as DmnDecisionService;
        var member = DiagramCommandSupport.FindSemantic(document, Member);
        if (service is null || member is null) return DiagramCommandSupport.Missing();
        if (Kind == DiagramServiceMembershipKind.InputData ? member is not DmnInputData : member is not DmnDecision)
        {
            return DmnEditResult.Reject("DMN_DRD_MEMBERSHIP_KIND", "The selected member does not match the service membership kind.");
        }

        if (!DiagramCommandSupport.IsValidId(member.Id))
        {
            return DmnEditResult.Reject("DMN_DRD_ID_REQUIRED", "A service member needs an explicit XML id.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (!DiagramReferenceSafety.HasSingleId(export.Bytes!, member.Id!))
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "The service member's XML id must be unique.");
        }

        var references = References(service);
        var matches = references.Where(reference => DiagramCommandSupport.ReferencesId(reference, member.Id!)).ToArray();
        if (matches.Length > 1)
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_REFERENCE", "This member has duplicate service references.");
        }

        if (Include && matches.Length == 1 || !Include && matches.Length == 0) return DmnEditResult.NoChange(document);
        if (Include)
        {
            var cycle = DiagramRequirementSafety.Check(document, DmnRelationshipKind.KnowledgeRequirement, member, service, export.Bytes!);
            if (cycle is not null) return cycle;
        }

        var updatedReferences = Include
            ? references.Add(new DmnElementReference { Href = $"#{member.Id}" })
            : references.Remove(matches[0]);
        var updated = Kind switch
        {
            DiagramServiceMembershipKind.OutputDecision => service with { OutputDecisions = updatedReferences },
            DiagramServiceMembershipKind.EncapsulatedDecision => service with { EncapsulatedDecisions = updatedReferences },
            DiagramServiceMembershipKind.InputDecision => service with { InputDecisions = updatedReferences },
            DiagramServiceMembershipKind.InputData => service with { InputData = updatedReferences },
            _ => throw new InvalidOperationException("The membership kind was already checked."),
        };
        var index = document.DrgElements.IndexOf(service);
        return DiagramCommandSupport.Commit(document, document with
        {
            DrgElements = document.DrgElements.SetItem(index, updated),
        }, checkRemovedReferences: !Include);
    }

    private ImmutableArray<DmnElementReference> References(DmnDecisionService service) => Kind switch
    {
        DiagramServiceMembershipKind.OutputDecision => service.OutputDecisions,
        DiagramServiceMembershipKind.EncapsulatedDecision => service.EncapsulatedDecisions,
        DiagramServiceMembershipKind.InputDecision => service.InputDecisions,
        DiagramServiceMembershipKind.InputData => service.InputData,
        _ => throw new InvalidOperationException("The membership kind was already checked."),
    };
}
