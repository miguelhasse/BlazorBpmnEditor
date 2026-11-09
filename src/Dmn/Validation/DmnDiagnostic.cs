namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>An invariant diagnostic from DMN validation.</summary>
/// <param name="Code">The stable rule or provider code.</param>
/// <param name="Severity">The severity of the finding.</param>
/// <param name="Message">The invariant diagnostic message, not a document value.</param>
public sealed record DmnDiagnostic(string Code, DmnDiagnosticSeverity Severity, string Message)
{
    /// <summary>The transient source handle, including for elements without an XML id.</summary>
    public string? ElementHandle { get; init; }

    /// <summary>The XML id, when present and unambiguous.</summary>
    public string? ElementId { get; init; }

    /// <summary>The affected property or expression, when known.</summary>
    public string? Property { get; init; }

    /// <summary>The one-based XML line, when known.</summary>
    public int? LineNumber { get; init; }

    /// <summary>The one-based XML position, when known.</summary>
    public int? LinePosition { get; init; }

    /// <summary>The zero-based UTF-16 expression offset, when known.</summary>
    public int? Offset { get; init; }

    /// <summary>The UTF-16 expression range length, when known.</summary>
    public int? Length { get; init; }
}
