using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Source identities for a diagram presentation.</summary>
/// <param name="SemanticHandle">
/// The represented semantic element, or null when its reference could not be resolved safely.
/// </param>
/// <param name="DiagramElementHandle">The source shape or edge, or null for an unplaced element.</param>
/// <param name="OriginalDiagramElement">
/// The immutable original shape or edge, including nullable coordinates and ordered waypoints.
/// It is null for an unplaced semantic element.
/// </param>
public sealed record DmnDiagramProjectionTarget(
    DmnElementHandle? SemanticHandle,
    DmnElementHandle? DiagramElementHandle,
    DmnDiagramElement? OriginalDiagramElement);
