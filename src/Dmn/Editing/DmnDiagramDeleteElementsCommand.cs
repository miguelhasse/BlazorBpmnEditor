using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Atomically deletes selected semantics with every connector and membership that depends on them.</summary>
/// <remarks>
/// Requirements and associations attached to a deleted element, decision-service membership references
/// to it, and all their depictions are removed in the same edit, as DMN connectors cannot exist without
/// both endpoints. References from preserved or unknown content still cause refusal.
/// </remarks>
public sealed record DmnDiagramDeleteElementsCommand : IDmnEditCommand
{
    /// <summary>Copies the semantic handles to delete.</summary>
    public DmnDiagramDeleteElementsCommand(IEnumerable<DmnElementHandle> elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Elements = elements.ToImmutableArray();
    }

    /// <summary>The semantic selection, copied at construction.</summary>
    public ImmutableArray<DmnElementHandle> Elements { get; }

    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var handles = Elements.ToHashSet();
        if (handles.Count == 0) return DmnEditResult.NoChange(document);
        var selected = handles.Select(handle => DiagramCommandSupport.FindSemantic(document, handle)).ToArray();
        if (selected.Any(static item => item is not (DmnDrgElement or DmnArtifact or DmnRequirement)))
        {
            return DiagramCommandSupport.Missing();
        }

        var removedIds = selected.OfType<DmnElement>().Where(static item => item.Id is not null)
            .Select(static item => item.Id!).ToHashSet(StringComparer.Ordinal);
        foreach (var owner in selected.OfType<DmnDrgElement>())
        {
            foreach (var requirement in owner.Requirements)
            {
                handles.Add(requirement.Handle);
                if (requirement.Id is { } id) removedIds.Add(id);
            }
        }

        AddDependentConnectors(document, handles, removedIds);

        var candidate = document with
        {
            DrgElements = document.DrgElements.Where(item => !handles.Contains(item.Handle))
                .Select(owner => WithoutRemoved(owner, handles, removedIds))
                .ToImmutableArray(),
            Artifacts = document.Artifacts.Where(item => !handles.Contains(item.Handle)).ToImmutableArray(),
        };
        if (document.DiagramInterchange is { } interchange)
        {
            candidate = candidate with
            {
                DiagramInterchange = interchange with
                {
                    Diagrams = interchange.Diagrams.Select(diagram => diagram with
                    {
                        Elements = diagram.Elements.Where(item => !removedIds.Any(id =>
                            DiagramCommandSupport.RefersTo(item.DmnElementRef, id, document.Definitions.Namespace))).ToImmutableArray(),
                    }).ToImmutableArray(),
                },
            };
        }

        return DiagramCommandSupport.Commit(document, candidate, checkRemovedReferences: true);
    }

    private static void AddDependentConnectors(DmnDocument document, HashSet<DmnElementHandle> handles, HashSet<string> removedIds)
    {
        bool changed;
        do
        {
            changed = false;
            foreach (var requirement in document.DrgElements.SelectMany(static owner => owner.Requirements))
            {
                if (handles.Contains(requirement.Handle) || !Dangles(requirement.Source, removedIds)) continue;
                changed |= Remove(requirement, handles, removedIds);
            }

            foreach (var association in document.Artifacts.OfType<DmnAssociation>())
            {
                if (handles.Contains(association.Handle)
                    || !Dangles(association.Source, removedIds) && !Dangles(association.Target, removedIds)) continue;
                changed |= Remove(association, handles, removedIds);
            }
        }
        while (changed);
    }

    private static bool Remove(DmnElement element, HashSet<DmnElementHandle> handles, HashSet<string> removedIds)
    {
        handles.Add(element.Handle);
        return element.Id is { } id && removedIds.Add(id);
    }

    private static bool Dangles(DmnElementReference? reference, HashSet<string> removedIds) =>
        reference is not null && removedIds.Any(id => DiagramCommandSupport.ReferencesId(reference, id));

    private static DmnDrgElement WithoutRemoved(DmnDrgElement owner, HashSet<DmnElementHandle> handles, HashSet<string> removedIds)
    {
        var result = owner.Requirements.Any(item => handles.Contains(item.Handle))
            ? owner with { Requirements = owner.Requirements.Where(item => !handles.Contains(item.Handle)).ToImmutableArray() }
            : owner;
        if (result is not DmnDecisionService service) return result;

        ImmutableArray<DmnElementReference> Keep(ImmutableArray<DmnElementReference> references) =>
            references.Any(item => Dangles(item, removedIds))
                ? references.Where(item => !Dangles(item, removedIds)).ToImmutableArray()
                : references;

        var outputs = Keep(service.OutputDecisions);
        var encapsulated = Keep(service.EncapsulatedDecisions);
        var inputDecisions = Keep(service.InputDecisions);
        var inputData = Keep(service.InputData);
        return outputs == service.OutputDecisions && encapsulated == service.EncapsulatedDecisions
            && inputDecisions == service.InputDecisions && inputData == service.InputData
            ? service
            : service with
            {
                OutputDecisions = outputs,
                EncapsulatedDecisions = encapsulated,
                InputDecisions = inputDecisions,
                InputData = inputData,
            };
    }
}
