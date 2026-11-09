namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>Optional DMNDI diagram size.</summary>
public sealed record DmnSize : DmnNode
{
    /// <summary>Width.</summary>
    public double? Width { get; init; }

    /// <summary>Height.</summary>
    public double? Height { get; init; }
}
