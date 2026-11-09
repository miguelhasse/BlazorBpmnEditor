using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>An immutable diagram presentation of a semantic relationship.</summary>
public sealed record DmnDiagramEdge
{
    /// <summary>Stable presentation handle, independent of source IDs.</summary>
    public required string Key { get; init; }

    /// <summary>Relationship notation to render.</summary>
    public DmnDiagramEdgeKind Kind { get; init; }

    /// <summary>Original DMNDI edge ID, when present.</summary>
    public string? EdgeId { get; init; }

    /// <summary>Original referenced semantic ID, when present.</summary>
    public string? SemanticId { get; init; }

    /// <summary>
    /// Optional stable shape keys for the source and target. These do not replace the edge's
    /// supplied waypoints and allow listed input data to be shown in requiring decisions.
    /// </summary>
    public string? SourceShapeKey { get; init; }

    /// <summary>Optional stable presentation key of the target shape.</summary>
    public string? TargetShapeKey { get; init; }

    /// <summary>Semantic relationship name, when present.</summary>
    public string? Name { get; init; }

    /// <summary>Optional diagram label text overriding the name visually.</summary>
    public string? Label { get; init; }

    /// <summary>Original label bounds, when supplied.</summary>
    public DmnDiagramBounds? LabelBounds { get; init; }

    /// <summary>Selection supplied by the owning session.</summary>
    public bool IsSelected { get; init; }

    /// <summary>Arrowhead direction for associations.</summary>
    public DmnDiagramAssociationDirection AssociationDirection { get; init; }

    /// <summary>Exact source waypoints, ordered from the first end to the last.</summary>
    public ImmutableArray<DmnDiagramPoint> Waypoints { get; init; } = [];
}
