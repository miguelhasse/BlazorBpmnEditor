using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>A machine-readable import or export finding.</summary>
/// <param name="Code">Stable diagnostic code.</param>
/// <param name="Severity">Severity.</param>
/// <param name="Message">Human-readable explanation.</param>
/// <param name="Handle">Affected transient handle when available.</param>
public sealed record DmnInterchangeDiagnostic(
    string Code,
    DmnDiagnosticSeverity Severity,
    string Message,
    DmnElementHandle? Handle = null);
