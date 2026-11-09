using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Adjusts a service splitter or bounds, clamping geometry around existing members without reclassification.</summary>
public sealed record DmnDiagramAdjustServiceCommand(
    DmnElementHandle Diagram, DmnElementHandle Shape, double DividerY, DmnBounds? Bounds = null) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        var matches = DmnServiceGeometry.Services(document, Diagram).Where(item => item.Shape.Handle == Shape).ToArray();
        if (matches.Length != 1) return DiagramCommandSupport.Missing();
        var (service, shape) = matches[0];
        if (shape.IsCollapsed == true)
            return DmnEditResult.Reject("DMN_DRD_CONTAINER_COLLAPSED", "Expand the service before editing its compartments.");
        if (!double.IsFinite(DividerY) || Bounds is not null && !DmnServiceGeometry.HasBounds(Bounds))
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Service bounds and divider must be finite.");
        var members = DmnServiceGeometry.Members(document, Diagram, service);
        var bounds = Bounds ?? shape.Bounds!;
        var x = bounds.X!.Value;
        var y = bounds.Y!.Value;
        var right = x + bounds.Width!.Value;
        var bottom = y + bounds.Height!.Value;
        if (Bounds is not null)
        {
            right = x + Math.Max(bounds.Width.Value, 2 * DmnServiceGeometry.Padding);
            bottom = y + Math.Max(bounds.Height.Value, 2 * DmnServiceGeometry.MinimumRegion + DmnServiceGeometry.TitleHeight);
            foreach (var (member, _) in members)
            {
                x = Math.Min(x, member.Bounds!.X!.Value - DmnServiceGeometry.Padding);
                y = Math.Min(y, member.Bounds.Y!.Value - DmnServiceGeometry.TitleHeight);
                right = Math.Max(right, member.Bounds.X.Value + member.Bounds.Width!.Value + DmnServiceGeometry.Padding);
                bottom = Math.Max(bottom, member.Bounds.Y.Value + member.Bounds.Height!.Value + DmnServiceGeometry.Padding);
            }
        }
        var minimum = y + DmnServiceGeometry.TitleHeight + DmnServiceGeometry.MinimumRegion;
        var maximum = bottom - DmnServiceGeometry.MinimumRegion;
        foreach (var (member, output) in members)
        {
            if (output) minimum = Math.Max(minimum, member.Bounds!.Y!.Value + member.Bounds.Height!.Value + DmnServiceGeometry.Padding);
            else maximum = Math.Min(maximum, member.Bounds!.Y!.Value - DmnServiceGeometry.Padding);
        }
        if (minimum > maximum)
            return DmnEditResult.Reject("DMN_DRD_CONTAINER_BOUNDS", "Existing members leave no valid divider position.");
        var candidate = document;
        if (Bounds is not null)
        {
            var resized = new DmnDiagramResizeShapeCommand(Diagram, Shape, right - x, bottom - y, x, y).Apply(document);
            if (!resized.IsSuccess) return resized;
            candidate = resized.Document!;
            shape = shape with { Bounds = bounds with { X = x, Y = y, Width = right - x, Height = bottom - y } };
        }
        if (Bounds is not null && shape.DividerLine is null && service.EncapsulatedDecisions.IsEmpty)
            return DiagramCommandSupport.Commit(document, candidate);
        var divider = DmnServiceGeometry.SetDivider(candidate, Diagram, shape, Math.Clamp(DividerY, minimum, maximum));
        return divider.IsSuccess ? DiagramCommandSupport.Commit(document, divider.Document!) : divider;
    }
}
