using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes explicitly edited label bounds, retaining label identity and content.</summary>
public sealed record DmnDiagramSetLabelBoundsCommand(
    DmnElementHandle Diagram, DmnElementHandle Element,
    double X, double Y, double Width, double Height) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!double.IsFinite(X) || !double.IsFinite(Y) || !double.IsFinite(Width) || !double.IsFinite(Height)
            || Width < 0 || Height < 0)
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Label bounds must be finite with nonnegative dimensions.");
        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var index)
            || !DiagramCommandSupport.TryDiagramElement<DmnDiagramElement>(diagram, Element, out var element, out var elementIndex))
            return DiagramCommandSupport.Missing();
        var label = element.Label ?? new DmnDiagramLabel();
        var bounds = (label.Bounds ?? new DmnBounds()) with { X = X, Y = Y, Width = Width, Height = Height };
        var updated = element with { Label = label with { Bounds = bounds } };
        return DiagramCommandSupport.Commit(document, DiagramCommandSupport.ReplaceDiagram(document, index,
            diagram with { Elements = diagram.Elements.SetItem(elementIndex, updated) }));
    }
}
