namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>The severity of a DMN validation finding.</summary>
public enum DmnDiagnosticSeverity
{
    /// <summary>Information that does not make the document invalid.</summary>
    Information,

    /// <summary>A concern that does not itself make the document invalid.</summary>
    Warning,

    /// <summary>A constraint violation.</summary>
    Error,
}
