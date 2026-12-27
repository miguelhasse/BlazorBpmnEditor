namespace Hasseware.Bpmn.Simulation;

/// <summary>A compile-time or runtime finding reported by the simulation engine.</summary>
/// <param name="Code">A stable identifier from <see cref="SimulationDiagnosticCodes"/>.</param>
/// <param name="Severity">How much the finding matters.</param>
/// <param name="Message">What to show a reader.</param>
/// <param name="ElementId">The BPMN element the finding is about, when there is one.</param>
public sealed record SimulationDiagnostic(
    string Code,
    SimulationDiagnosticSeverity Severity,
    string Message,
    string? ElementId = null);
