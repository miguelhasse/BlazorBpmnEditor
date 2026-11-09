namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>Unary-test text, without evaluating it.</summary>
public sealed record DmnUnaryTests : DmnExpression
{
    /// <summary>Unary-test text, or null when the required text child is absent.</summary>
    public string? Text { get; init; }

    /// <summary>Optional expression-language URI.</summary>
    public string? ExpressionLanguage { get; init; }
}
