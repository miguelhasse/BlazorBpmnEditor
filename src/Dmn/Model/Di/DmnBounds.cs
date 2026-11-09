namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>DMNDI bounds. Missing or invalid coordinates remain null and are diagnosed.</summary>
public sealed record DmnBounds : DmnNode
{
    /// <summary>Horizontal position.</summary>
    public double? X { get; init; }

    /// <summary>Vertical position.</summary>
    public double? Y { get; init; }

    /// <summary>Width.</summary>
    public double? Width { get; init; }

    /// <summary>Height.</summary>
    public double? Height { get; init; }
}
