using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes a DRD node name, annotation text, or relationship label.</summary>
public sealed record DmnDiagramRenameElementCommand(DmnElementHandle Element, string? Name) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        for (var index = 0; index < document.DrgElements.Length; index++)
        {
            var drg = document.DrgElements[index];
            if (drg.Handle == Element)
            {
                DmnDrgElement? renamed = drg switch
                {
                    DmnDecision value => value with { Name = Name },
                    DmnInputData value => value with { Name = Name },
                    DmnBusinessKnowledgeModel value => value with { Name = Name },
                    DmnKnowledgeSource value => value with { Name = Name },
                    DmnDecisionService value => value with { Name = Name },
                    _ => null,
                };
                if (renamed is null) return DiagramCommandSupport.Missing();
                if (Equals(drg, renamed)) return DmnEditResult.NoChange(document);
                return DiagramCommandSupport.Commit(document, document with { DrgElements = document.DrgElements.SetItem(index, renamed) });
            }

            for (var requirementIndex = 0; requirementIndex < drg.Requirements.Length; requirementIndex++)
            {
                var requirement = drg.Requirements[requirementIndex];
                if (requirement.Handle != Element) continue;
                if (requirement.Label == Name) return DmnEditResult.NoChange(document);
                var updated = drg with { Requirements = drg.Requirements.SetItem(requirementIndex, requirement with { Label = Name }) };
                return DiagramCommandSupport.Commit(document, document with { DrgElements = document.DrgElements.SetItem(index, updated) });
            }
        }

        for (var index = 0; index < document.Artifacts.Length; index++)
        {
            var artifact = document.Artifacts[index];
            if (artifact.Handle != Element) continue;
            DmnArtifact? renamed = artifact switch
            {
                DmnTextAnnotation value => value with { Text = Name },
                DmnAssociation value => value with { Label = Name },
                _ => null,
            };
            if (renamed is null) return DiagramCommandSupport.Missing();
            if (Equals(artifact, renamed)) return DmnEditResult.NoChange(document);
            return DiagramCommandSupport.Commit(document, document with { Artifacts = document.Artifacts.SetItem(index, renamed) });
        }

        return DiagramCommandSupport.Missing();
    }
}
