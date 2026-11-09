using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>
/// Resizes an existing shape, optionally moving its origin when a top or left edge is dragged, while
/// retaining all other geometry. Decisions, input data, business knowledge models and knowledge
/// sources have a fixed notation size and refuse; decision services and text annotations resize.
/// </summary>
public sealed record DmnDiagramResizeShapeCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Shape,
    double Width,
    double Height,
    double? X = null,
    double? Y = null) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.ValidExtent(Width) || !DiagramCommandSupport.ValidExtent(Height)
            || X is { } x && !DiagramCommandSupport.ValidCoordinate(x)
            || Y is { } y && !DiagramCommandSupport.ValidCoordinate(y))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Shape coordinates must be finite, and dimensions must be finite and nonnegative.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, Shape, out var shape, out var shapeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        if (shape.Bounds is not { } bounds)
        {
            return DmnEditResult.Reject("DMN_DRD_MISSING_BOUNDS", "Set explicit bounds before resizing a shape without geometry.");
        }

        if (document.DrgElements.Any(item => item is DmnDecision or DmnInputData or DmnBusinessKnowledgeModel or DmnKnowledgeSource
            && DiagramCommandSupport.RefersTo(shape.DmnElementRef, item.Id, document.Definitions.Namespace)))
        {
            return DmnEditResult.Reject("DMN_DRD_FIXED_SIZE", "Decisions, input data, business knowledge models and knowledge sources cannot be resized.");
        }

        var next = bounds with { X = X ?? bounds.X, Y = Y ?? bounds.Y, Width = Width, Height = Height };
        if (next == bounds) return DmnEditResult.NoChange(document);
        var updated = shape with { Bounds = next };
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(shapeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
