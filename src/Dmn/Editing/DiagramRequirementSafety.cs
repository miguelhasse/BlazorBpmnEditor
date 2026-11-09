using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DiagramRequirementSafety
{
    internal static DmnEditResult? Check(
        DmnDocument document,
        DmnRelationshipKind kind,
        DmnElement source,
        DmnElement target,
        byte[] currentXml)
    {
        if (kind == DmnRelationshipKind.Association) return null;
        if (source.Handle == target.Handle)
        {
            return DmnEditResult.Reject("DMN_DRD_CYCLE", "A requirement cannot connect an element to itself.");
        }

        if (kind == DmnRelationshipKind.AuthorityRequirement) return null;
        var dependencies = new List<DmnRequirementDependency>();
        var idCounts = DiagramReferenceSafety.CountIds(currentXml);
        foreach (var owner in document.DrgElements)
        {
            foreach (var requirement in owner.Requirements)
            {
                if (requirement.Kind is not (DmnRequirementKind.Information or DmnRequirementKind.Knowledge)) continue;
                var required = ResolveLocal(document, requirement.Source, idCounts);
                if (required is null) return Unresolved();
                dependencies.Add(new DmnRequirementDependency(required.Handle.ToString(), owner.Handle.ToString()));
            }

            if (owner is not DmnDecisionService service) continue;
            foreach (var reference in service.OutputDecisions.Concat(service.EncapsulatedDecisions)
                .Concat(service.InputDecisions).Concat(service.InputData))
            {
                var required = ResolveLocal(document, reference, idCounts);
                if (required is null) return Unresolved();
                dependencies.Add(new DmnRequirementDependency(required.Handle.ToString(), service.Handle.ToString()));
            }
        }

        return DmnRequirementGraph.WouldCreateCycle(dependencies, source.Handle.ToString(), target.Handle.ToString())
            ? DmnEditResult.Reject("DMN_DRD_CYCLE", "The requirement would introduce a decision-requirements cycle.")
            : null;
    }

    private static DmnDrgElement? ResolveLocal(
        DmnDocument document,
        DmnElementReference? reference,
        Dictionary<string, int> idCounts)
    {
        var href = reference?.Href;
        if (href is null || href.Length < 2 || href[0] != '#') return null;
        var id = Uri.UnescapeDataString(href[1..]);
        if (idCounts.GetValueOrDefault(id) != 1) return null;
        var matches = document.DrgElements.Where(item => item.Id == id).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static DmnEditResult Unresolved() =>
        DmnEditResult.Reject(
            "DMN_DRD_UNRESOLVED_DEPENDENCY",
            "Requirement cycles cannot be checked while a dependency or imported service member is unresolved or ambiguous.");
}
