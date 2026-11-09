using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Replaces an edge's explicitly supplied ordered waypoints without rerouting other edges.</summary>
/// <remarks>Retain existing point handles with record updates to preserve their source content.</remarks>
public sealed record DmnDiagramSetWaypointsCommand(
    DmnElementHandle Diagram,
    DmnElementHandle Edge,
    ImmutableArray<DmnPoint> Waypoints) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!DiagramCommandSupport.ValidPoints(Waypoints))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Waypoints must be initialized and contain only finite coordinates.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex)
            || !DiagramCommandSupport.TryDiagramElement<DmnEdge>(diagram, Edge, out var edge, out var edgeIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        if (edge.Waypoints.SequenceEqual(Waypoints)) return DmnEditResult.NoChange(document);
        var updated = edge with { Waypoints = Waypoints };
        var candidate = DiagramCommandSupport.ReplaceDiagram(document, diagramIndex, diagram with { Elements = diagram.Elements.SetItem(edgeIndex, updated) });
        return DiagramCommandSupport.Commit(document, candidate);
    }
}
