namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Identifies a view element without exposing or mutating a DMN document.</summary>
public sealed record DmnDiagramElementReference(
    DmnDiagramElementKind Kind,
    string Key,
    string? DiagramElementId,
    string? SemanticId);
