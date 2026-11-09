namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Severity of a diagram projection diagnostic.</summary>
public enum DmnDiagramProjectionDiagnosticSeverity
{
    /// <summary>The view is intentionally incomplete or has no diagram.</summary>
    Information,
    /// <summary>Some information could not be represented or resolved safely.</summary>
    Warning,
    /// <summary>The explicitly requested diagram cannot be selected.</summary>
    Error,
}
