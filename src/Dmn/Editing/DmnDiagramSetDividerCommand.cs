using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Sets an explicit decision-service divider line without synthesizing points.</summary>
public sealed record DmnDiagramSetDividerCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Shape,
    ImmutableArray<DmnPoint> Waypoints) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.ValidPoints(Waypoints))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Divider points must be initialized and contain only finite coordinates.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnShape>(diagram, Shape, out var shape, out var shapeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var services = document.DrgElements.OfType<DmnDecisionService>().Where(service =>
            DiagramCommandSupport.RefersTo(shape.DmnElementRef, service.Id, document.Definitions.Namespace)).Take(2).ToArray();
        if (services.Length != 1)
        {
            return DmnEditResult.Reject("DMN_DRD_SHAPE_KIND", "A divider can only be edited on a resolved decision-service shape.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (!DiagramReferenceSafety.HasSingleId(export.Bytes!, services[0].Id!))
        {
            return DmnEditResult.Reject("DMN_DRD_AMBIGUOUS_ID", "The depicted service XML id must be unique.");
        }

        var divider = shape.DividerLine ?? new DmnDividerLine();
        if (shape.DividerLine is not null && divider.Waypoints.SequenceEqual(Waypoints)) return DmnEditResult.NoChange(document);
        var updated = shape with { DividerLine = divider with { Waypoints = Waypoints } };
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(shapeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
