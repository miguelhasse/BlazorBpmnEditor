namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A DMNDI label with optional geometry and text.</summary>
public sealed record DmnDiagramLabel : DmnNode
{
    /// <summary>Optional label id.</summary>
    public string? Id { get; init; }

    /// <summary>Optional shared style id reference.</summary>
    public string? SharedStyle { get; init; }

    /// <summary>Optional label bounds.</summary>
    public DmnBounds? Bounds { get; init; }

    /// <summary>Optional label text.</summary>
    public string? Text { get; init; }
}
