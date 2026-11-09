using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Edits a depiction's existing text override without changing its semantic name.</summary>
public sealed record DmnDiagramSetLabelTextCommand(
    DmnElementHandle Diagram, DmnElementHandle Element, string Text) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var index)
            || !DiagramCommandSupport.TryDiagramElement<DmnDiagramElement>(diagram, Element, out var element, out var elementIndex)
            || element.Label is not { } label)
            return DiagramCommandSupport.Missing();
        if (label.Text == Text) return DmnEditResult.NoChange(document);
        return DiagramCommandSupport.Commit(document, DiagramCommandSupport.ReplaceDiagram(document, index,
            diagram with { Elements = diagram.Elements.SetItem(elementIndex, element with { Label = label with { Text = Text } }) }));
    }
}
