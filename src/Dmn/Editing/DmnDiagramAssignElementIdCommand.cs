using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Assigns an explicit XML id to a previously idless DRD element or relationship.</summary>
/// <remarks>Existing ids are immutable; references are never rewritten implicitly.</remarks>
public sealed record DmnDiagramAssignElementIdCommand(DmnElementHandle Element, string Id) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var element = DiagramCommandSupport.FindSemantic(document, Element);
        if (element is not (DmnDrgElement or DmnArtifact or DmnRequirement)) return DiagramCommandSupport.Missing();
        var failure = DiagramCommandSupport.CheckIdAssignment(document, element.Id, Id);
        if (failure is not null) return failure;
        var candidate = DiagramCommandSupport.ReplaceSemantic(document, element with { Id = Id });
        return candidate is null ? DiagramCommandSupport.Missing() : DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
    }
}
