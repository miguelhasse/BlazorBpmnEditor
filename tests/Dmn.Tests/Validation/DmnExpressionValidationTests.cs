using Hasseware.AspNetCore.Components.Dmn.Validation;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Validation;

public sealed class DmnExpressionValidationTests
{
    private const string FeelLanguage = "https://www.omg.org/spec/DMN/20240513/FEEL/";

    [Theory]
    [InlineData(DmnExpressionKind.Expression)]
    [InlineData(DmnExpressionKind.UnaryTests)]
    public async Task ValidateAsyncWithoutValidatorReportsUnchecked(DmnExpressionKind kind)
    {
        var request = new DmnExpressionValidationRequest("-", FeelLanguage, kind);

        var result = await DmnExpressionValidation.ValidateAsync(request, null, TestContext.Current.CancellationToken);

        Assert.Equal(DmnExpressionValidationStatus.NotChecked, result.Status);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData(DmnExpressionKind.Expression, " = value ")]
    [InlineData(DmnExpressionKind.UnaryTests, "[1..10], -")]
    public async Task ValidateAsyncWithValidatorPreservesTextAndSyntaxKind(DmnExpressionKind kind, string text)
    {
        var request = new DmnExpressionValidationRequest(text, FeelLanguage, kind);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Valid, [])
        {
            Profile = "Host FEEL 1.6",
        });

        var result = await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken);

        var observed = Assert.IsType<DmnExpressionValidationRequest>(validator.Request);
        Assert.Same(request, observed);
        Assert.Equal(text, observed.Text);
        Assert.Equal(kind, observed.Kind);
        Assert.Equal(FeelLanguage, observed.Language);
        Assert.Equal(DmnExpressionValidationStatus.Valid, result.Status);
        Assert.Equal("Host FEEL 1.6", result.Profile);
    }

    [Fact]
    public async Task ValidateAsyncUnsupportedLanguagePreservesAdapterExplanation()
    {
        var request = new DmnExpressionValidationRequest("x", "urn:other-language", DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Unsupported, [])
        {
            Detail = "Language is not supported.",
        });

        var result = await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken);

        Assert.Equal(DmnExpressionValidationStatus.Unsupported, result.Status);
        Assert.Equal("Language is not supported.", result.Detail);
    }

    [Fact]
    public async Task ValidateAsyncInvalidExpressionRetainsUtf16Diagnostic()
    {
        var request = new DmnExpressionValidationRequest("\U0001F600a", FeelLanguage, DmnExpressionKind.Expression);
        var diagnostic = new DmnExpressionDiagnostic("Unexpected name.", 2, 1);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Invalid, [diagnostic])
        {
            Profile = "Host FEEL 1.6",
        });

        var result = await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken);

        Assert.Equal(diagnostic, Assert.Single(result.Diagnostics));
    }

    [Fact]
    public async Task ValidateAsyncAdapterMutatesDiagnosticsResultKeepsValidatedSnapshot()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var diagnostics = new List<DmnExpressionDiagnostic> { new("Invalid.", 0, 1) };
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Invalid, diagnostics) { Profile = "FEEL" });

        var result = await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken);
        diagnostics.Clear();

        Assert.Single(result.Diagnostics);
    }

    [Fact]
    public async Task ValidateAsyncAdapterFailurePropagatesError()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => throw new InvalidOperationException("Validator unavailable."));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));

        Assert.Equal("Validator unavailable.", error.Message);
    }

    [Fact]
    public async Task ValidateAsyncCancelledRequestDoesNotCallAdapter()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Valid, []) { Profile = "FEEL" });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, cancellation.Token));

        Assert.Null(validator.Request);
    }

    [Fact]
    public async Task ValidateAsyncCancelledWhileAdapterRunsRejectsLateResult()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        using var cancellation = new CancellationTokenSource();
        var validator = new RecordingValidator(_ =>
        {
            cancellation.Cancel();
            return new(DmnExpressionValidationStatus.Valid, []) { Profile = "FEEL" };
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, cancellation.Token));
    }

    [Fact]
    public async Task ValidateAsyncValidResultWithoutProfileRejectsAdapterResult()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Valid, []));

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ValidateAsyncInvalidResultWithoutDiagnosticsRejectsAdapterResult()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Invalid, []) { Profile = "FEEL" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ValidateAsyncUnsupportedResultWithoutExplanationRejectsAdapterResult()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ => new(DmnExpressionValidationStatus.Unsupported, []));

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ValidateAsyncDiagnosticWithIncompleteLocationRejectsAdapterResult()
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ =>
            new(DmnExpressionValidationStatus.Invalid, [new("Invalid.", 0)]) { Profile = "FEEL" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, -1)]
    [InlineData(2, 1)]
    [InlineData(1, 1)]
    public async Task ValidateAsyncDiagnosticOutsideTextRejectsAdapterResult(int offset, int length)
    {
        var request = new DmnExpressionValidationRequest("x", FeelLanguage, DmnExpressionKind.Expression);
        var validator = new RecordingValidator(_ =>
            new(DmnExpressionValidationStatus.Invalid, [new("Invalid.", offset, length)]) { Profile = "FEEL" });

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnExpressionValidation.ValidateAsync(request, validator, TestContext.Current.CancellationToken));
    }

    private sealed class RecordingValidator(
        Func<DmnExpressionValidationRequest, DmnExpressionValidationResult> validate) : IDmnExpressionValidator
    {
        public DmnExpressionValidationRequest? Request { get; private set; }

        public ValueTask<DmnExpressionValidationResult> ValidateAsync(
            DmnExpressionValidationRequest request,
            CancellationToken cancellationToken = default)
        {
            Request = request;
            return ValueTask.FromResult(validate(request));
        }
    }
}
