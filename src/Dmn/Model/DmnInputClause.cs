namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision-table input clause.</summary>
public sealed record DmnInputClause : DmnElement
{
    /// <summary>Input expression, or null in an incomplete draft.</summary>
    public DmnLiteralExpression? InputExpression { get; init; }

    /// <summary>Optional allowed input values.</summary>
    public DmnUnaryTests? InputValues { get; init; }
}
