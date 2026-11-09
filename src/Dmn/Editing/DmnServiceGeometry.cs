using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnServiceGeometry
{
    internal const double TitleHeight = 30;
    internal const double Padding = 10;
    internal const double MinimumRegion = 80;

    internal static List<(DmnDecisionService Service, DmnShape Shape)> Services(DmnDocument document, DmnElementHandle diagramHandle)
    {
        if (!DiagramCommandSupport.TryDiagram(document, diagramHandle, out var diagram, out _)) return [];
        return diagram.Elements.OfType<DmnShape>().Where(shape => HasBounds(shape.Bounds))
            .Select(shape => (Services: document.DrgElements.OfType<DmnDecisionService>().Where(service =>
                DiagramCommandSupport.RefersTo(shape.DmnElementRef, service.Id, document.Definitions.Namespace)).Take(2).ToArray(), Shape: shape))
            .Where(item => item.Services.Length == 1).Select(item => (item.Services[0], item.Shape)).ToList();
    }

    internal static bool HasBounds(DmnBounds? bounds) =>
        bounds is { X: { }, Y: { }, Width: > 0, Height: > 0 } && DiagramCommandSupport.ValidBounds(bounds);

    internal static bool Contains(DmnBounds outer, DmnBounds inner) =>
        HasBounds(outer) && HasBounds(inner)
        && inner.X >= outer.X && inner.Y >= outer.Y
        && inner.X + inner.Width <= outer.X + outer.Width && inner.Y + inner.Height <= outer.Y + outer.Height;

    internal static bool Overlaps(DmnBounds outer, DmnBounds inner) =>
        inner.X < outer.X + outer.Width && inner.X + inner.Width > outer.X
        && inner.Y < outer.Y + outer.Height && inner.Y + inner.Height > outer.Y;

    internal static double DividerY(DmnShape shape) =>
        shape.DividerLine?.Waypoints.FirstOrDefault()?.Y ?? shape.Bounds!.Y!.Value + shape.Bounds.Height!.Value / 2;

    internal static DiagramServiceMembershipKind? Compartment(DmnShape service, DmnBounds member)
    {
        var bounds = service.Bounds!;
        if (!Contains(bounds, member) || member.X < bounds.X + Padding
            || member.X + member.Width > bounds.X + bounds.Width - Padding) return null;
        var divider = DividerY(service);
        if (member.Y >= bounds.Y + TitleHeight && member.Y + member.Height <= divider - Padding)
            return DiagramServiceMembershipKind.OutputDecision;
        if (member.Y >= divider + Padding && member.Y + member.Height <= bounds.Y + bounds.Height - Padding)
            return DiagramServiceMembershipKind.EncapsulatedDecision;
        return null;
    }

    internal static ImmutableArray<(DmnShape Shape, bool Output)> Members(
        DmnDocument document, DmnElementHandle diagramHandle, DmnDecisionService service)
    {
        DiagramCommandSupport.TryDiagram(document, diagramHandle, out var diagram, out _);
        var outputs = service.OutputDecisions.Select(reference => DiagramCommandSupport.ResolveReference(document, reference))
            .OfType<DmnDecision>().Select(decision => decision.Id).ToHashSet();
        var internals = service.EncapsulatedDecisions.Select(reference => DiagramCommandSupport.ResolveReference(document, reference))
            .OfType<DmnDecision>().Select(decision => decision.Id).ToHashSet();
        return diagram.Elements.OfType<DmnShape>().Where(shape => HasBounds(shape.Bounds)
            && shape.DmnElementRef is { } reference
            && reference.NamespaceUri == document.Definitions.Namespace
            && (outputs.Contains(reference.LocalName) || internals.Contains(reference.LocalName)))
            .Select(shape => (shape, outputs.Contains(shape.DmnElementRef!.LocalName))).ToImmutableArray();
    }

    internal static DmnEditResult SetDivider(DmnDocument document, DmnElementHandle diagram, DmnShape shape, double y)
    {
        var bounds = shape.Bounds!;
        var old = shape.DividerLine?.Waypoints ?? [];
        var left = old.Length > 0 ? old[0] : new DmnPoint();
        var right = old.Length > 1 ? old[^1] : new DmnPoint();
        return new DmnDiagramSetDividerCommand(diagram, shape.Handle,
            [left with { X = bounds.X, Y = y }, right with { X = bounds.X + bounds.Width, Y = y }]).Apply(document);
    }
}
