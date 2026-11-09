namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>Severity of an interchange diagnostic.</summary>
public enum DmnDiagnosticSeverity
{
    /// <summary>Informational notice.</summary>
    Info,
    /// <summary>Document content needs attention but remains preserved.</summary>
    Warning,
    /// <summary>The requested operation was refused.</summary>
    Error,
}
