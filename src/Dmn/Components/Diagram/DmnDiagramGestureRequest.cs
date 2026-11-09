namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A bounded gesture request for the owner to interpret and validate.</summary>
public sealed record DmnDiagramGestureRequest(
    DmnDiagramElementReference Element,
    DmnDiagramGestureKind Kind);
