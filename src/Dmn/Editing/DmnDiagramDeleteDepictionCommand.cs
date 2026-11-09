using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Removes one diagram depiction without deleting its semantic element.</summary>
public sealed record DmnDiagramDeleteDepictionCommand(DmnElementHandle Diagram, DmnElementHandle DiagramElement) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnDiagramElement>(diagram, DiagramElement, out _, out var elementIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var candidate = DiagramCommandSupport.ReplaceDiagram(
            document, diagramIndex, diagram with { Elements = diagram.Elements.RemoveAt(elementIndex) });
        return DiagramCommandSupport.Commit(document, candidate, checkRemovedReferences: true);
    }
}
