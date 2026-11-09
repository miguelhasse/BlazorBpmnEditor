namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision with a supported expression or read-only opaque logic.</summary>
public sealed record DmnDecision : DmnDrgElement
{
    /// <summary>Optional question.</summary>
    public string? Question { get; init; }

    /// <summary>Optional allowed answers.</summary>
    public string? AllowedAnswers { get; init; }

    /// <summary>Optional decision variable.</summary>
    public DmnInformationItem? Variable { get; init; }

    /// <summary>Decision logic; unsupported expression kinds remain opaque.</summary>
    public DmnExpression? Logic { get; init; }
}
