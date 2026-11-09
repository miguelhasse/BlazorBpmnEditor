namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>The result of checking an expression against an explicitly identified profile.</summary>
/// <param name="Status">Whether validation ran and what it found.</param>
/// <param name="Diagnostics">Syntax errors, which are present only for an invalid result.</param>
public sealed record DmnExpressionValidationResult(
    DmnExpressionValidationStatus Status,
    IReadOnlyList<DmnExpressionDiagnostic> Diagnostics)
{
    /// <summary>The validator's supported dialect and version for valid or invalid results.</summary>
    public string? Profile { get; init; }

    /// <summary>Why an expression is unsupported or has not been checked, when available.</summary>
    public string? Detail { get; init; }

    /// <summary>A result indicating that no validator was configured.</summary>
    public static DmnExpressionValidationResult NotChecked { get; } =
        new(DmnExpressionValidationStatus.NotChecked, []);
}
