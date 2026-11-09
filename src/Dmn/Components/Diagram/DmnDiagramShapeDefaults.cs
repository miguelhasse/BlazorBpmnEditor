namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>The size a new DRD element is created at, so elements of the same type start the same size.</summary>
/// <remarks>
/// Canonical editor sizes. The canvas keeps a mirror in <c>Dmn.Scripts/src/shapes/constants.ts</c>
/// (<c>DEFAULT_SHAPE_SIZES</c>) for keyboard placement; an architecture test keeps the two in step.
/// </remarks>
public static class DmnDiagramShapeDefaults
{
    /// <summary>Returns the creation size of <paramref name="kind"/>, falling back to a decision's.</summary>
    /// <param name="kind">The shape kind being created.</param>
    /// <returns>The width and height in diagram units.</returns>
    public static (double Width, double Height) SizeOf(DmnDiagramShapeKind kind) => kind switch
    {
        DmnDiagramShapeKind.InputData => (160d, 50d),
        DmnDiagramShapeKind.BusinessKnowledgeModel => (160d, 60d),
        DmnDiagramShapeKind.KnowledgeSource => (160d, 60d),
        DmnDiagramShapeKind.DecisionService => (520d, 300d),
        DmnDiagramShapeKind.TextAnnotation => (160d, 50d),
        _ => (160d, 60d),
    };
}
