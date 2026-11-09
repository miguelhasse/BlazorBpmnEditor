using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>An immutable diagram presentation of a semantic node or artifact.</summary>
/// <remarks>
/// <see cref="Key"/> is a caller-owned, stable presentation handle. It can identify an
/// element whose source has no ID; it is never written to the DMN document.
/// </remarks>
public sealed record DmnDiagramShape
{
    /// <summary>Stable presentation handle, independent of source IDs.</summary>
    public required string Key { get; init; }

    /// <summary>Notation to render.</summary>
    public DmnDiagramShapeKind Kind { get; init; }

    /// <summary>Original DMNDI shape ID, when present.</summary>
    public string? ShapeId { get; init; }

    /// <summary>Original referenced semantic ID, when present.</summary>
    public string? SemanticId { get; init; }

    /// <summary>Semantic element name, when present.</summary>
    public string? Name { get; init; }

    /// <summary>Optional diagram label text overriding the name visually.</summary>
    public string? Label { get; init; }

    /// <summary>Original shape bounds; null means no usable shape was supplied.</summary>
    public DmnDiagramBounds? Bounds { get; init; }

    /// <summary>Original label bounds, when supplied.</summary>
    public DmnDiagramBounds? LabelBounds { get; init; }

    /// <summary>Selection supplied by the owning session.</summary>
    public bool IsSelected { get; init; }

    /// <summary>Whether input data is shown inside requiring decisions instead of as a separate shape.</summary>
    public bool? IsListedInputData { get; init; }

    /// <summary>Original collapsed flag for a decision-service shape, when present.</summary>
    public bool? IsCollapsed { get; init; }

    /// <summary>
    /// Whether an expanded decision service requires a divider. Null means the owner has
    /// not established whether its contained decisions require one.
    /// </summary>
    public bool? RequiresDecisionServiceDivider { get; init; }

    /// <summary>
    /// The source decision-service divider in source waypoint order. An empty array means
    /// no divider was supplied and does not request an inferred divider.
    /// </summary>
    public ImmutableArray<DmnDiagramPoint> DecisionServiceDividerWaypoints { get; init; } = [];

    /// <summary>Active depiction keys of the service's resolved output decisions.</summary>
    public ImmutableArray<string> OutputDecisionKeys { get; init; } = [];

    /// <summary>Active depiction keys of the service's resolved non-output encapsulated decisions.</summary>
    public ImmutableArray<string> InternalDecisionKeys { get; init; } = [];

    /// <summary>The decision logic available for drill-down; <see cref="DmnDiagramDecisionLogicKind.None"/> otherwise.</summary>
    public DmnDiagramDecisionLogicKind LogicKind { get; init; }
}
