namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>The outcome of checking a relationship's semantic endpoint types.</summary>
/// <param name="IsAllowed">Whether the endpoint types are permitted.</param>
/// <param name="Owner">Where an allowed relationship belongs in the semantic model.</param>
/// <param name="RequiredReferenceElement">The requirement child naming the source reference, or null for an association.</param>
/// <param name="Code">A stable diagnostic code when the relationship is refused.</param>
/// <param name="Reason">An invariant explanation when the relationship is refused.</param>
public sealed record DmnRelationshipCheck(
    bool IsAllowed,
    DmnRelationshipOwner? Owner,
    string? RequiredReferenceElement,
    string? Code = null,
    string? Reason = null)
{
    /// <summary>The shared catalog rule id that refused the relationship, when rejected.</summary>
    public string? RuleId { get; init; }
}
