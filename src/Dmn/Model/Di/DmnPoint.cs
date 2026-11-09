namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>One waypoint, retaining its source position and optional coordinates.</summary>
public sealed record DmnPoint : DmnNode
{
    /// <summary>Horizontal coordinate.</summary>
    public double? X { get; init; }

    /// <summary>Vertical coordinate.</summary>
    public double? Y { get; init; }
}
