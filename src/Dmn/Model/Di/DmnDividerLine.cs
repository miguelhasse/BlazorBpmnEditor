using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A decision-service divider line and its ordered points.</summary>
public sealed record DmnDividerLine : DmnNode
{
    /// <summary>Optional line id.</summary>
    public string? Id { get; init; }

    /// <summary>Optional shared style id reference.</summary>
    public string? SharedStyle { get; init; }

    /// <summary>Ordered divider points.</summary>
    public ImmutableArray<DmnPoint> Waypoints { get; init; } = [];
}
