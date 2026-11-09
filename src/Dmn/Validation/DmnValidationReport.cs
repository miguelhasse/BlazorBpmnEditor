namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>A snapshot of configured validation checks and their findings.</summary>
public sealed class DmnValidationReport
{
    /// <summary>Creates a report, copying the supplied checks and findings.</summary>
    /// <param name="checks">The checks expected for this validation run.</param>
    /// <param name="diagnostics">The findings produced by those checks.</param>
    public DmnValidationReport(IEnumerable<DmnValidationCheck> checks, IEnumerable<DmnDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(checks);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var checkSnapshot = checks.ToArray();
        var diagnosticSnapshot = diagnostics.ToArray();
        if (checkSnapshot.Any(check => check is null || string.IsNullOrWhiteSpace(check.Key) || !Enum.IsDefined(check.Status)))
        {
            throw new ArgumentException("Every validation check must have a key and a known status.", nameof(checks));
        }

        if (diagnosticSnapshot.Any(diagnostic => diagnostic is null || string.IsNullOrWhiteSpace(diagnostic.Code)
            || string.IsNullOrWhiteSpace(diagnostic.Message) || !Enum.IsDefined(diagnostic.Severity)))
        {
            throw new ArgumentException("Every diagnostic must have a code, message, and known severity.", nameof(diagnostics));
        }

        Checks = Array.AsReadOnly(checkSnapshot);
        Diagnostics = Array.AsReadOnly(diagnosticSnapshot);
    }

    /// <summary>The checks expected for this validation run.</summary>
    public IReadOnlyList<DmnValidationCheck> Checks { get; }

    /// <summary>The invariant findings produced by the checks.</summary>
    public IReadOnlyList<DmnDiagnostic> Diagnostics { get; }

    /// <summary>Whether at least one check was run and every expected check completed.</summary>
    public bool IsComplete => Checks.Count > 0 && Checks.All(check => check.Status == DmnValidationCheckStatus.Completed);

    /// <summary>Whether any completed or partial check reported an error.</summary>
    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == DmnDiagnosticSeverity.Error);

    /// <summary>
    /// False when an error was found, true when all expected checks completed without errors,
    /// or null when no error was found but validation is incomplete.
    /// </summary>
    /// <remarks>This reports configured checks only; it is not a deployment or runtime conformance claim.</remarks>
    public bool? IsValid => HasErrors ? false : IsComplete ? true : null;
}
