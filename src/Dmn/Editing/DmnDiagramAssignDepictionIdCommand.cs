using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Assigns an explicit XML id to a previously idless shape or edge.</summary>
/// <remarks>Existing ids are immutable; references are never rewritten implicitly.</remarks>
public sealed record DmnDiagramAssignDepictionIdCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Depiction,
    string Id) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnDiagramElement>(diagram, Depiction, out var depiction, out var depictionIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var failure = DiagramCommandSupport.CheckIdAssignment(document, depiction.Id, Id);
        if (failure is not null) return failure;
        var updated = depiction with { Id = Id };
        var candidate = DiagramCommandSupport.ReplaceDiagram(
            document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(depictionIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
    }
}
