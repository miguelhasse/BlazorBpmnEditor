namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Severity of a profile binding diagnostic.</summary>
public enum BpmnDecisionDiagnosticSeverity
{
    /// <summary>The binding may be applied, but needs attention.</summary>
    Warning,

    /// <summary>The binding cannot be applied.</summary>
    Error,
}

/// <summary>A profile validation or guarded-edit diagnostic.</summary>
/// <param name="Code">Stable, profile-specific diagnostic code.</param>
/// <param name="Message">Human-readable explanation.</param>
/// <param name="Field">Affected engine field, when applicable.</param>
/// <param name="Severity">Whether the issue prevents the edit.</param>
public sealed record BpmnDecisionDiagnostic(
    string Code,
    string Message,
    string? Field = null,
    BpmnDecisionDiagnosticSeverity Severity = BpmnDecisionDiagnosticSeverity.Error);
