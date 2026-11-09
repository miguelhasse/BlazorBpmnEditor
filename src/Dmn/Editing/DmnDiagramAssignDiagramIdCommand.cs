using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Assigns an explicit XML id to a previously idless DMNDI diagram.</summary>
/// <remarks>Existing ids are immutable; references are never rewritten implicitly.</remarks>
public sealed record DmnDiagramAssignDiagramIdCommand(DmnElementHandle Diagram, string Id) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var failure = DiagramCommandSupport.CheckIdAssignment(document, diagram.Id, Id);
        if (failure is not null) return failure;
        return DiagramCommandSupport.Commit(
            document, DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Id = Id }), checkAddedIds: true);
    }
}
