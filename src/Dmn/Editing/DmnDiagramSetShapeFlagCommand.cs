using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Changes one explicit shape-notation flag on a resolved semantic depiction.</summary>
public sealed record DmnDiagramSetShapeFlagCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Shape,
    DiagramShapeProperty Property,
    bool? Value) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Enum.IsDefined(Property))
        {
            return DmnEditResult.Reject("DMN_DRD_SHAPE_KIND", "The requested shape notation is unsupported.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, Shape, out var shape, out var shapeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var matches = document.DrgElements.Where(item =>
            DiagramCommandSupport.RefersTo(shape.DmnElementRef, item.Id, document.Definitions.Namespace)).Take(2).ToArray();
        if (matches.Length != 1
            || (Property == DiagramShapeProperty.IsCollapsed && matches[0] is not DmnDecisionService)
            || (Property == DiagramShapeProperty.IsListedInputData && matches[0] is not DmnInputData))
        {
            return DmnEditResult.Reject("DMN_DRD_SHAPE_KIND", "The shape is unresolved or does not support this notation.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (!DiagramReferenceSafety.HasSingleId(export.Bytes!, matches[0].Id!))
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "The depicted semantic XML id must be unique.");
        }

        var updated = Property == DiagramShapeProperty.IsCollapsed
            ? shape with { IsCollapsed = Value }
            : shape with { IsListedInputData = Value };
        if (Equals(shape, updated)) return DmnEditResult.NoChange(document);
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(shapeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
