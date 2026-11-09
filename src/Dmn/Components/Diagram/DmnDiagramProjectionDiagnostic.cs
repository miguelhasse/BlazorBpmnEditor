using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A loss, ambiguity, or incomplete item observed during diagram projection.</summary>
/// <param name="Code">The machine-readable diagnostic category.</param>
/// <param name="Severity">The diagnostic severity.</param>
/// <param name="Message">An explanatory message.</param>
/// <param name="SubjectHandle">The relevant source node, when available.</param>
/// <param name="PresentationKey">The affected presentation key, when available.</param>
/// <param name="Reference">The original reference or identifier, when available.</param>
/// <param name="WaypointIndex">The zero-based index of an invalid waypoint, when applicable.</param>
public sealed record DmnDiagramProjectionDiagnostic(
    DmnDiagramProjectionDiagnosticCode Code,
    DmnDiagramProjectionDiagnosticSeverity Severity,
    string Message,
    DmnElementHandle? SubjectHandle = null,
    string? PresentationKey = null,
    string? Reference = null,
    int? WaypointIndex = null);
