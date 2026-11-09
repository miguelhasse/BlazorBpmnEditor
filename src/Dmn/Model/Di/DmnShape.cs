namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A DMNDI shape with optional exact source bounds.</summary>
public sealed record DmnShape : DmnDiagramElement
{
    /// <summary>Bounds, or null when no bounds were supplied.</summary>
    public DmnBounds? Bounds { get; init; }

    /// <summary>Explicit listed-input flag.</summary>
    public bool? IsListedInputData { get; init; }

    /// <summary>Explicit collapsed flag.</summary>
    public bool? IsCollapsed { get; init; }

    /// <summary>Optional decision-service divider line.</summary>
    public DmnDividerLine? DividerLine { get; init; }
}
