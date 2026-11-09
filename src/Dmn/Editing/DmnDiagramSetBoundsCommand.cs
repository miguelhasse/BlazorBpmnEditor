using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Explicitly sets or creates all four shape bounds without inferring geometry.</summary>
public sealed record DmnDiagramSetBoundsCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Shape,
    double X,
    double Y,
    double Width,
    double Height) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.ValidCoordinate(X) || !DiagramCommandSupport.ValidCoordinate(Y)
            || !DiagramCommandSupport.ValidExtent(Width) || !DiagramCommandSupport.ValidExtent(Height))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Bounds must be finite and dimensions nonnegative.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, Shape, out var shape, out var shapeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var bounds = shape.Bounds ?? new DmnBounds();
        if (shape.Bounds is not null && bounds.X == X && bounds.Y == Y && bounds.Width == Width && bounds.Height == Height)
        {
            return DmnEditResult.NoChange(document);
        }

        var updated = shape with { Bounds = bounds with { X = X, Y = Y, Width = Width, Height = Height } };
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(shapeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
