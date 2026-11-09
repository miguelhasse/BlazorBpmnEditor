using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>The resolution and verified parse of an imported DMN document.</summary>
/// <param name="Status">The content verification outcome.</param>
/// <param name="Resolution">The explicit host resolution, including copied source bytes when found.</param>
/// <param name="Import">The parsed document only when its namespace matches the requested namespace.</param>
/// <param name="Detail">Optional explanation for an unreadable or mismatched document.</param>
public sealed record DmnImportReadResult(
    DmnImportReadStatus Status,
    DmnImportResolutionResult Resolution,
    DmnImportResult? Import = null,
    string? Detail = null);
