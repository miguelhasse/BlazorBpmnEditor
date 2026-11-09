using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Moves an existing shape while retaining its size and all other geometry.</summary>
public sealed record DmnDiagramMoveShapeCommand(DmnElementHandle Diagram, DmnElementHandle Shape, double X, double Y) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.ValidCoordinate(X) || !DiagramCommandSupport.ValidCoordinate(Y))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Shape coordinates must be finite.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, Shape, out var shape, out var shapeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        if (shape.Bounds is not { } bounds)
        {
            return DmnEditResult.Reject("DMN_DRD_MISSING_BOUNDS", "Set explicit bounds before moving a shape without geometry.");
        }

        if (bounds.X == X && bounds.Y == Y) return DmnEditResult.NoChange(document);
        var updated = shape with { Bounds = bounds with { X = X, Y = Y } };
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(shapeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
