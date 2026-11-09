using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Applies an edit and reconciles directly placed decisions with active service compartments atomically.</summary>
public sealed record DmnDiagramContainerPlacementCommand(
    IDmnEditCommand Command,
    DmnElementHandle Diagram,
    ImmutableArray<DmnElementHandle> Shapes,
    bool IncludeNewShapes = false,
    bool PreventCollisions = false,
    double CollisionClearance = 0,
    bool GrowServices = false) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        var result = Command.Apply(document);
        if (!result.IsSuccess) return result;
        var candidate = result.Document!;
        if (!DiagramCommandSupport.TryDiagram(candidate, Diagram, out var diagram, out _)
            || !DiagramCommandSupport.TryDiagram(document, Diagram, out var previousDiagram, out _))
            return DiagramCommandSupport.Missing();
        if (GrowServices)
        {
            var grown = Grow(document, candidate, previousDiagram);
            if (!grown.IsSuccess) return grown;
            candidate = grown.Document!;
            DiagramCommandSupport.TryDiagram(candidate, Diagram, out diagram, out _);
        }
        var previousHandles = previousDiagram.Elements.Select(element => element.Handle).ToHashSet();
        var shapes = diagram.Elements.OfType<DmnShape>().Where(shape =>
            Shapes.Contains(shape.Handle) || IncludeNewShapes && !previousHandles.Contains(shape.Handle)).ToArray();
        var services = DmnServiceGeometry.Services(candidate, Diagram);
        if (PreventCollisions)
        {
            if (!double.IsFinite(CollisionClearance) || CollisionClearance < 0)
                return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Collision clearance must be finite and nonnegative.");
            var serviceHandles = services.Select(item => item.Shape.Handle).ToHashSet();
            var placedHandles = shapes.Select(shape => shape.Handle).ToHashSet();
            foreach (var shape in shapes.Where(shape => DmnServiceGeometry.HasBounds(shape.Bounds)
                && shape.IsListedInputData != true && !serviceHandles.Contains(shape.Handle)))
            {
                var bounds = shape.Bounds!;
                var expanded = new DmnBounds
                {
                    X = bounds.X - CollisionClearance,
                    Y = bounds.Y - CollisionClearance,
                    Width = bounds.Width + 2 * CollisionClearance,
                    Height = bounds.Height + 2 * CollisionClearance,
                };
                if (diagram.Elements.OfType<DmnShape>().Any(peer => !placedHandles.Contains(peer.Handle)
                    && peer.IsListedInputData != true && !serviceHandles.Contains(peer.Handle) && DmnServiceGeometry.HasBounds(peer.Bounds)
                    && DmnServiceGeometry.Overlaps(expanded, peer.Bounds!)))
                    return DmnEditResult.Reject("DMN_DRD_PLACEMENT_COLLISION", "The requested placement overlaps an existing node.");
            }
        }
        foreach (var shape in shapes)
        {
            var semantics = candidate.DrgElements.Where(element =>
                DiagramCommandSupport.RefersTo(shape.DmnElementRef, element.Id, candidate.Definitions.Namespace)).Take(2).ToArray();
            if (semantics.Length > 1) return DiagramCommandSupport.Missing();
            var semantic = semantics.FirstOrDefault();
            if (semantic is DmnDecisionService && DmnServiceGeometry.HasBounds(shape.Bounds))
            {
                var inputIds = candidate.DrgElements.OfType<DmnInputData>().Select(input => input.Id).ToHashSet();
                if (diagram.Elements.OfType<DmnShape>().Any(input => DmnServiceGeometry.HasBounds(input.Bounds)
                    && input.DmnElementRef is { } reference && reference.NamespaceUri == candidate.Definitions.Namespace
                    && inputIds.Contains(reference.LocalName) && DmnServiceGeometry.Overlaps(shape.Bounds!, input.Bounds!)))
                    return DmnContainerRules.Check(false, true, false, false)!;
            }
            if (semantic is not (DmnDecision or DmnInputData) || !DmnServiceGeometry.HasBounds(shape.Bounds)) continue;
            var bounds = shape.Bounds!;
            var overlaps = services.Where(service => DmnServiceGeometry.Overlaps(service.Shape.Bounds!, bounds)).ToArray();
            var destination = overlaps.FirstOrDefault();
            DiagramServiceMembershipKind? membership = null;
            if (destination.Service is not null)
            {
                membership = DmnServiceGeometry.Compartment(destination.Shape, bounds);
            }
            var invalid = DmnContainerRules.Check(overlaps.Length > 1,
                destination.Service is not null && semantic is DmnInputData,
                destination.Shape?.IsCollapsed == true,
                destination.Service is not null && membership is null);
            if (invalid is not null) return invalid;
            if (semantic is not DmnDecision) continue;
            foreach (var (service, serviceShape) in services)
            {
                var existingOutput = service.OutputDecisions.Any(reference => DiagramCommandSupport.ReferencesId(reference, semantic.Id!));
                var existingInternal = service.EncapsulatedDecisions.Any(reference => DiagramCommandSupport.ReferencesId(reference, semantic.Id!));
                var isDestination = service.Handle == destination.Service?.Handle;
                var previous = previousDiagram.Elements.OfType<DmnShape>().SingleOrDefault(item => item.Handle == shape.Handle);
                var previouslyInside = previous?.Bounds is { } previousBounds
                    && DmnServiceGeometry.Contains(serviceShape.Bounds!, previousBounds);
                // Shared memberships represented elsewhere remain untouched.
                if (!isDestination && !previouslyInside) continue;
                if (!existingOutput && !existingInternal && !isDestination) continue;
                if (diagram.Elements.OfType<DmnShape>().Count(item =>
                    DiagramCommandSupport.RefersTo(item.DmnElementRef, semantic.Id, candidate.Definitions.Namespace)) != 1
                    || services.Count(item => item.Service.Handle == service.Handle) != 1)
                    return DmnEditResult.Reject("DMN_DRD_CONTAINER_AMBIGUOUS", "Membership cannot be changed through ambiguous depictions.");
                foreach (var kind in new[] { DiagramServiceMembershipKind.OutputDecision, DiagramServiceMembershipKind.EncapsulatedDecision })
                {
                    var change = new DmnDiagramSetServiceMembershipCommand(service.Handle, semantic.Handle,
                        kind, isDestination && membership == kind).Apply(candidate);
                    if (!change.IsSuccess) return change;
                    candidate = change.Document!;
                }
                if (isDestination && membership == DiagramServiceMembershipKind.EncapsulatedDecision
                    && serviceShape.DividerLine is null)
                {
                    var divider = DmnServiceGeometry.SetDivider(candidate, Diagram, serviceShape, DmnServiceGeometry.DividerY(serviceShape));
                    if (!divider.IsSuccess) return divider;
                    candidate = divider.Document!;
                }
            }
        }
        return DiagramCommandSupport.Commit(document, candidate);
    }

    /// <summary>
    /// Grow-only service auto-resize, as BPMN expands a container around its children: a new decision, or one that
    /// was already a member, may cross the service's outer border while staying wholly on one side of the divider.
    /// The service grows around it (divider height retained, stretched to the new width) and attached edges follow.
    /// </summary>
    private DmnEditResult Grow(DmnDocument document, DmnDocument candidate, Model.Di.DmnDiagram previousDiagram)
    {
        var previousHandles = previousDiagram.Elements.Select(element => element.Handle).ToHashSet();
        DiagramCommandSupport.TryDiagram(candidate, Diagram, out var diagram, out _);
        var placed = diagram.Elements.OfType<DmnShape>().Where(shape => DmnServiceGeometry.HasBounds(shape.Bounds)
            && (Shapes.Contains(shape.Handle) || IncludeNewShapes && !previousHandles.Contains(shape.Handle))).ToArray();
        var placedHandles = placed.Select(shape => shape.Handle).ToHashSet();
        var grown = new HashSet<DmnElementHandle>();
        foreach (var shape in placed)
        {
            var decision = candidate.DrgElements.OfType<DmnDecision>().FirstOrDefault(item =>
                DiagramCommandSupport.RefersTo(shape.DmnElementRef, item.Id, candidate.Definitions.Namespace));
            if (decision is null) continue;
            var bounds = shape.Bounds!;
            var overlaps = DmnServiceGeometry.Services(candidate, Diagram)
                .Where(item => DmnServiceGeometry.Overlaps(item.Shape.Bounds!, bounds)).ToArray();
            if (overlaps.Length != 1) continue;
            var (service, serviceShape) = overlaps[0];
            if (serviceShape.IsCollapsed == true || placedHandles.Contains(serviceShape.Handle)
                || DmnServiceGeometry.Compartment(serviceShape, bounds) is not null) continue;
            var previousService = document.DrgElements.OfType<DmnDecisionService>().FirstOrDefault(item => item.Handle == service.Handle);
            var member = previousService is not null && previousService.OutputDecisions.Concat(previousService.EncapsulatedDecisions)
                .Any(reference => DiagramCommandSupport.ReferencesId(reference, decision.Id!));
            if (!member && previousHandles.Contains(shape.Handle)) continue;
            var box = serviceShape.Bounds!;
            var split = DmnServiceGeometry.DividerY(serviceShape);
            var output = bounds.Y + bounds.Height <= split - DmnServiceGeometry.Padding;
            if (!output && bounds.Y < split + DmnServiceGeometry.Padding) continue;
            var left = Math.Min(box.X!.Value, bounds.X!.Value - DmnServiceGeometry.Padding);
            var right = Math.Max(box.X.Value + box.Width!.Value, bounds.X.Value + bounds.Width!.Value + DmnServiceGeometry.Padding);
            var top = output ? Math.Min(box.Y!.Value, bounds.Y!.Value - DmnServiceGeometry.TitleHeight) : box.Y!.Value;
            var bottom = output ? box.Y.Value + box.Height!.Value
                : Math.Max(box.Y.Value + box.Height!.Value, bounds.Y!.Value + bounds.Height!.Value + DmnServiceGeometry.Padding);
            var resized = new DmnDiagramResizeShapeCommand(Diagram, serviceShape.Handle, right - left, bottom - top, left, top).Apply(candidate);
            if (!resized.IsSuccess) return resized;
            candidate = resized.Document!;
            if (serviceShape.DividerLine is not null)
            {
                var divider = DmnServiceGeometry.SetDivider(candidate, Diagram,
                    serviceShape with { Bounds = box with { X = left, Y = top, Width = right - left, Height = bottom - top } }, split);
                if (!divider.IsSuccess) return divider;
                candidate = divider.Document!;
            }
            grown.Add(serviceShape.Handle);
        }
        return grown.Count == 0 ? DmnEditResult.Success(candidate) : Reanchor(candidate, grown);
    }

    /// <summary>Moves the ends of edges attached to grown services onto their new outlines.</summary>
    private DmnEditResult Reanchor(DmnDocument candidate, HashSet<DmnElementHandle> services)
    {
        var projection = DmnDiagramProjector.Project(candidate, Diagram);
        var keys = projection.View.Shapes.Where(shape => projection.Targets.TryGetValue(shape.Key, out var target)
            && target.DiagramElementHandle is { } handle && services.Contains(handle)).ToDictionary(shape => shape.Key, StringComparer.Ordinal);
        var drawn = projection.View.Shapes.Where(shape => shape.IsListedInputData != true && shape.Bounds is not null)
            .DistinctBy(shape => shape.Key).ToDictionary(shape => shape.Key, StringComparer.Ordinal);
        var alternative = projection.View.UseAlternativeInputDataShape;
        foreach (var edge in projection.View.Edges)
        {
            var grownSource = edge.SourceShapeKey is { } sourceKey && keys.ContainsKey(sourceKey);
            var grownTarget = edge.TargetShapeKey is { } targetKey && keys.ContainsKey(targetKey);
            if (!grownSource && !grownTarget || edge.Waypoints.Length < 2
                || projection.Targets[edge.Key].OriginalDiagramElement is not DmnEdge original
                || original.Waypoints.Length != edge.Waypoints.Length) continue;
            // Mirrors preview.ts anchoredEnds so the authoritative result equals the drag preview.
            var from = edge.SourceShapeKey is { } fromKey ? drawn.GetValueOrDefault(fromKey) : null;
            var to = edge.TargetShapeKey is { } toKey ? drawn.GetValueOrDefault(toKey) : null;
            var straight = edge.Waypoints.Length == 2 && from is not null && to is not null;
            var points = original.Waypoints;
            if ((grownSource || straight) && from is not null)
            {
                var toward = edge.Waypoints.Length > 2 ? edge.Waypoints[1] : to is not null ? Center(to) : edge.Waypoints[^1];
                var point = DmnDiagramBoundary.Point(from, toward, alternative);
                points = points.SetItem(0, points[0] with { X = point.X, Y = point.Y });
            }
            if ((grownTarget || straight) && to is not null)
            {
                var toward = edge.Waypoints.Length > 2 ? edge.Waypoints[^2] : from is not null ? Center(from) : edge.Waypoints[0];
                var point = DmnDiagramBoundary.Point(to, toward, alternative);
                points = points.SetItem(points.Length - 1, points[^1] with { X = point.X, Y = point.Y });
            }
            var moved = new DmnDiagramSetWaypointsCommand(Diagram, original.Handle, points).Apply(candidate);
            if (!moved.IsSuccess) return moved;
            candidate = moved.Document ?? candidate;
        }
        return DmnEditResult.Success(candidate);
    }

    private static DmnDiagramPoint Center(DmnDiagramShape shape) =>
        new(shape.Bounds!.Value.X + shape.Bounds.Value.Width / 2, shape.Bounds.Value.Y + shape.Bounds.Value.Height / 2);
}
