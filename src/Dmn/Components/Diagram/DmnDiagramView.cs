using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Immutable view data independent of the DMN document and editing APIs.</summary>
/// <remarks>
/// Include semantic elements without diagram geometry with null bounds or empty waypoints:
/// they remain inspectable without creating a layout.
/// </remarks>
public sealed record DmnDiagramView
{
    /// <summary>Original DMNDI diagram ID, when present.</summary>
    public string? DiagramId { get; init; }

    /// <summary>Original diagram name, when present.</summary>
    public string? Name { get; init; }

    /// <summary>Render the paper-sheet input notation requested by the diagram.</summary>
    public bool UseAlternativeInputDataShape { get; init; }

    /// <summary>An optional display viewport; it does not change diagram geometry.</summary>
    public DmnDiagramBounds? Viewport { get; init; }

    /// <summary>Semantic nodes and artifacts, including those without geometry.</summary>
    public ImmutableArray<DmnDiagramShape> Shapes { get; init; } = [];

    /// <summary>Semantic relationships, including those without geometry.</summary>
    public ImmutableArray<DmnDiagramEdge> Edges { get; init; } = [];
}
