using Hasseware.AspNetCore.Components.Dmn.Validation;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Validation;

public sealed class DmnValidationReportTests
{
    [Fact]
    public void EmptyChecksAreIncompleteRatherThanValid()
    {
        var report = new DmnValidationReport([], []);

        Assert.False(report.IsComplete);
        Assert.Null(report.IsValid);
    }

    [Theory]
    [InlineData(DmnValidationCheckStatus.NotChecked)]
    [InlineData(DmnValidationCheckStatus.Unsupported)]
    [InlineData(DmnValidationCheckStatus.Failed)]
    public void IncompleteCheckWithoutErrorsDoesNotClaimValidity(DmnValidationCheckStatus status)
    {
        var report = new DmnValidationReport([new("structure", DmnValidationCheckStatus.Completed), new("feel", status)], []);

        Assert.False(report.IsComplete);
        Assert.Null(report.IsValid);
    }

    [Fact]
    public void CompletedChecksWithOnlyWarningsAreValidForThoseChecks()
    {
        var report = new DmnValidationReport(
            [new("structure", DmnValidationCheckStatus.Completed)],
            [new("DMN-WARNING", DmnDiagnosticSeverity.Warning, "A warning.")]);

        Assert.True(report.IsComplete);
        Assert.False(report.HasErrors);
        Assert.True(report.IsValid);
    }

    [Fact]
    public void KnownErrorStillReportsInvalidWhenOtherChecksAreIncomplete()
    {
        var report = new DmnValidationReport(
            [new("structure", DmnValidationCheckStatus.Completed), new("feel", DmnValidationCheckStatus.NotChecked)],
            [new("DMN-ERROR", DmnDiagnosticSeverity.Error, "An error.")]);

        Assert.False(report.IsComplete);
        Assert.True(report.HasErrors);
        Assert.False(report.IsValid);
    }

    [Fact]
    public void ConstructorCopiesCollections()
    {
        var checks = new List<DmnValidationCheck> { new("structure", DmnValidationCheckStatus.Completed) };
        var diagnostics = new List<DmnDiagnostic> { new("DMN-WARNING", DmnDiagnosticSeverity.Warning, "A warning.") };

        var report = new DmnValidationReport(checks, diagnostics);
        checks.Clear();
        diagnostics.Clear();

        Assert.Single(report.Checks);
        Assert.Single(report.Diagnostics);
    }

    [Fact]
    public void ConstructorRejectsUnknownSeverityAndStatus()
    {
        Assert.Throws<ArgumentException>(() => new DmnValidationReport([new("invalid", (DmnValidationCheckStatus)99)], []));
        Assert.Throws<ArgumentException>(() => new DmnValidationReport(
            [new("structure", DmnValidationCheckStatus.Completed)],
            [new("invalid", (DmnDiagnosticSeverity)99, "Invalid severity.")]));
    }
}
