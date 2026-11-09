using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed partial class DmnDiagramProjectionBuilder
{
    private DmnDiagramBounds? ShapeBounds(DmnShape shape, string key)
    {
        if (shape.Bounds is null)
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingShapeBounds,
                "The diagram shape has no bounds; none were generated.", shape.Handle, key);
            return null;
        }

        return ProjectBounds(shape.Bounds, key, DmnDiagramProjectionDiagnosticCode.InvalidShapeBounds);
    }

    private DmnDiagramBounds? LabelBounds(DmnDiagramElement element, string key)
    {
        if (element.Label is not { } label)
        {
            return null;
        }

        if (label.Bounds is null)
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingLabelBounds,
                "The diagram label has no bounds; none were generated.", label.Handle, key);
            return null;
        }

        return ProjectBounds(label.Bounds, key, DmnDiagramProjectionDiagnosticCode.InvalidLabelBounds);
    }

    private DmnDiagramBounds ProjectBounds(DmnBounds bounds, string key, DmnDiagramProjectionDiagnosticCode code)
    {
        var result = new DmnDiagramBounds(
            bounds.X ?? double.NaN,
            bounds.Y ?? double.NaN,
            bounds.Width ?? double.NaN,
            bounds.Height ?? double.NaN);
        if (!DmnDiagramGeometry.HasBounds(result))
        {
            Report(code, "The bounds are incomplete or not usable for rendering; original values remain available.",
                bounds.Handle, key);
        }

        return result;
    }

    private ImmutableArray<DmnDiagramPoint> EdgeWaypoints(DmnEdge edge, string key)
    {
        var points = Items(edge.Waypoints).ToArray();
        if (points.Length < 2)
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingEdgeWaypoints,
                "The diagram edge has fewer than two waypoints; no route was generated.", edge.Handle, key);
        }

        return ProjectWaypoints(points, edge, key, "edge");
    }

    private ImmutableArray<DmnDiagramPoint> DividerWaypoints(DmnShape shape, string key)
    {
        if (shape.DividerLine is not { } divider)
        {
            return [];
        }

        var points = Items(divider.Waypoints).ToArray();
        if (points.Length < 2)
        {
            Report(DmnDiagramProjectionDiagnosticCode.InvalidDivider,
                "The supplied decision-service divider has fewer than two waypoints; none were generated.",
                divider.Handle, key);
        }

        return ProjectWaypoints(points, divider, key, "divider");
    }

    private ImmutableArray<DmnDiagramPoint> ProjectWaypoints(
        DmnPoint[] points,
        Model.DmnNode owner,
        string key,
        string description)
    {
        var result = ImmutableArray.CreateBuilder<DmnDiagramPoint>(points.Length);
        for (var index = 0; index < points.Length; index++)
        {
            var point = points[index];
            var x = point?.X ?? double.NaN;
            var y = point?.Y ?? double.NaN;
            if (point is null || point.X is null || point.Y is null || !double.IsFinite(x) || !double.IsFinite(y))
            {
                Report(DmnDiagramProjectionDiagnosticCode.InvalidWaypoint,
                    $"The {description} waypoint has a missing or non-finite coordinate; its position was not guessed.",
                    point?.Handle ?? owner.Handle, key, waypointIndex: index);
            }

            result.Add(new DmnDiagramPoint(x, y));
        }

        return result.MoveToImmutable();
    }
}
