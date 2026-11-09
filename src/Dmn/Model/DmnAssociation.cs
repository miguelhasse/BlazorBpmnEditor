namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>An association artifact with explicit endpoint references.</summary>
public sealed record DmnAssociation : DmnArtifact
{
    /// <summary>Source endpoint.</summary>
    public DmnElementReference? Source { get; init; }

    /// <summary>Target endpoint.</summary>
    public DmnElementReference? Target { get; init; }

    /// <summary>Association direction as written, or null when omitted.</summary>
    public string? AssociationDirection { get; init; }
}
