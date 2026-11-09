namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>
/// A host-provided syntax validator for DMN expressions and unary tests.
/// Implementations must not evaluate expressions.
/// </summary>
public interface IDmnExpressionValidator
{
    /// <summary>Checks an expression in the supplied language and syntax context.</summary>
    /// <param name="request">The exact expression text and its effective language.</param>
    /// <param name="cancellationToken">Cancels obsolete validation work.</param>
    /// <returns>A result identifying the validator's dialect or an explicit unsupported state.</returns>
    public ValueTask<DmnExpressionValidationResult> ValidateAsync(
        DmnExpressionValidationRequest request,
        CancellationToken cancellationToken = default);
}
