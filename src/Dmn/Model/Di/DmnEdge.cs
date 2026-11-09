using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A DMNDI edge and its original ordered waypoints.</summary>
public sealed record DmnEdge : DmnDiagramElement
{
    /// <summary>Optional source diagram-element QName.</summary>
    public DmnQualifiedName? SourceElement { get; init; }

    /// <summary>Optional target diagram-element QName.</summary>
    public DmnQualifiedName? TargetElement { get; init; }

    /// <summary>Waypoints in source order; no points are synthesized.</summary>
    public ImmutableArray<DmnPoint> Waypoints { get; init; } = [];
}
