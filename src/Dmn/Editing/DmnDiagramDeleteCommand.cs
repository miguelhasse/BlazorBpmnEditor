using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Deletes an explicit diagram, retaining semantic elements and all other diagrams.</summary>
public sealed record DmnDiagramDeleteCommand(DmnElementHandle Diagram) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out _, out var index))
        {
            return DiagramCommandSupport.Missing();
        }

        var interchange = document.DiagramInterchange!;
        return DiagramCommandSupport.Commit(document, document with
        {
            DiagramInterchange = interchange with { Diagrams = interchange.Diagrams.RemoveAt(index) },
        }, checkRemovedReferences: true);
    }
}
