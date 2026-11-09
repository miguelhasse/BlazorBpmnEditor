namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>The outcome of one structural, import, diagram, or expression validation check.</summary>
/// <param name="Key">A stable check identifier, optionally qualified by the affected source handle.</param>
/// <param name="Status">Whether the check completed.</param>
/// <param name="Profile">The provider's language or validation profile, when applicable.</param>
/// <param name="Detail">Optional explanation for an incomplete check.</param>
public sealed record DmnValidationCheck(
    string Key,
    DmnValidationCheckStatus Status,
    string? Profile = null,
    string? Detail = null);
