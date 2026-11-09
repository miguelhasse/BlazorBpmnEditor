namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>A syntax error reported by an expression-validation adapter.</summary>
/// <param name="Message">An explanatory error message.</param>
/// <param name="Offset">Optional zero-based UTF-16 offset in the supplied text.</param>
/// <param name="Length">Optional UTF-16 length, supplied together with <paramref name="Offset"/>.</param>
public sealed record DmnExpressionDiagnostic(string Message, int? Offset = null, int? Length = null);
