namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Runs optional expression syntax validation without evaluating expression text.</summary>
public static class DmnExpressionValidation
{
    /// <summary>Checks an expression or explicitly reports that no validator is configured.</summary>
    /// <param name="request">The exact expression and effective language to check.</param>
    /// <param name="validator">A host-supplied validator, or null when syntax is unchecked.</param>
    /// <param name="cancellationToken">Cancels obsolete validation work.</param>
    /// <returns>The adapter result, or <see cref="DmnExpressionValidationResult.NotChecked"/>.</returns>
    public static async ValueTask<DmnExpressionValidationResult> ValidateAsync(
        DmnExpressionValidationRequest request,
        IDmnExpressionValidator? validator,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Language);
        if (!Enum.IsDefined(request.Kind))
        {
            throw new ArgumentOutOfRangeException(nameof(request), "The expression kind is not supported.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (validator is null)
        {
            return DmnExpressionValidationResult.NotChecked;
        }

        var result = await validator.ValidateAsync(request, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result?.Diagnostics is null)
        {
            throw new InvalidOperationException("The DMN expression validator returned an invalid result.");
        }

        var snapshot = result with { Diagnostics = Array.AsReadOnly(result.Diagnostics.ToArray()) };
        ValidateResult(snapshot, request.Text);
        return snapshot;
    }

    private static void ValidateResult(DmnExpressionValidationResult? result, string text)
    {
        if (result is null || !Enum.IsDefined(result.Status) || result.Diagnostics is null)
        {
            throw new InvalidOperationException("The DMN expression validator returned an invalid result.");
        }

        var checkedSyntax = result.Status is DmnExpressionValidationStatus.Valid or DmnExpressionValidationStatus.Invalid;
        if (checkedSyntax && string.IsNullOrWhiteSpace(result.Profile))
        {
            throw new InvalidOperationException("The DMN expression validator did not identify its validation profile.");
        }

        if (result.Status == DmnExpressionValidationStatus.Unsupported && string.IsNullOrWhiteSpace(result.Detail))
        {
            throw new InvalidOperationException("The DMN expression validator did not explain why validation is unsupported.");
        }

        if ((result.Status == DmnExpressionValidationStatus.Invalid) != (result.Diagnostics.Count > 0))
        {
            throw new InvalidOperationException("The DMN expression validator returned inconsistent diagnostics.");
        }

        foreach (var diagnostic in result.Diagnostics)
        {
            if (diagnostic is null || string.IsNullOrWhiteSpace(diagnostic.Message)
                || diagnostic.Offset.HasValue != diagnostic.Length.HasValue)
            {
                throw new InvalidOperationException("The DMN expression validator returned an invalid diagnostic.");
            }

            if (diagnostic.Offset is { } offset && diagnostic.Length is { } length
                && (offset < 0 || offset > text.Length || length < 0 || length > text.Length - offset))
            {
                throw new InvalidOperationException("The DMN expression validator returned an out-of-range diagnostic.");
            }
        }
    }
}
