namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A request to change selection; a null element requests a cleared selection.</summary>
public sealed record DmnDiagramSelectionRequest(
    DmnDiagramElementReference? Element,
    DmnDiagramSelectionMode Mode);
