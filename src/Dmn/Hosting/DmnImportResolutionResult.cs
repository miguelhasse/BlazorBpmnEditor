namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>The explicit result of resolving an imported document.</summary>
/// <param name="Status">The resolution outcome.</param>
/// <param name="Document">The imported document only when the outcome is <see cref="DmnImportResolutionStatus.Found"/>.</param>
/// <param name="Detail">Optional host-provided context for a finding.</param>
public sealed record DmnImportResolutionResult(
    DmnImportResolutionStatus Status,
    DmnResolvedImport? Document = null,
    string? Detail = null);
