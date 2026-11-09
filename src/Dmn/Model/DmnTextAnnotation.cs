namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A text annotation artifact.</summary>
public sealed record DmnTextAnnotation : DmnArtifact
{
    /// <summary>Annotation text.</summary>
    public string? Text { get; init; }

    /// <summary>Explicit text format, or null when omitted.</summary>
    public string? TextFormat { get; init; }
}
