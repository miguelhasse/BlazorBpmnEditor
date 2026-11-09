namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>An information, knowledge, or authority requirement owned by a DRG node.</summary>
public sealed record DmnRequirement : DmnElement
{
    /// <summary>Requirement kind.</summary>
    public DmnRequirementKind Kind { get; init; }

    /// <summary>The kind of referenced source.</summary>
    public DmnRequirementSourceKind SourceKind { get; init; }

    /// <summary>The source reference, or null in an incomplete draft.</summary>
    public DmnElementReference? Source { get; init; }
}
