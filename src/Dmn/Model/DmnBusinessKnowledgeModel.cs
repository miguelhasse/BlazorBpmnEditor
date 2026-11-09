namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A business knowledge model; its encapsulated function is retained read-only.</summary>
public sealed record DmnBusinessKnowledgeModel : DmnDrgElement
{
    /// <summary>Optional model variable.</summary>
    public DmnInformationItem? Variable { get; init; }

    /// <summary>Original encapsulated function, when present.</summary>
    public DmnOpaqueElement? EncapsulatedLogic { get; init; }
}
