namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A literal expression; imported values are read-only, not an empty text expression.</summary>
public sealed record DmnLiteralExpression : DmnExpression
{
    /// <summary>Text when a text child exists; null when absent.</summary>
    public string? Text { get; init; }

    /// <summary>Optional expression-language URI.</summary>
    public string? ExpressionLanguage { get; init; }

    /// <summary>The unsupported imported-values alternative, retained as original XML.</summary>
    public DmnOpaqueElement? ImportedValues { get; init; }
}
