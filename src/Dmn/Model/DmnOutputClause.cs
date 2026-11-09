namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision-table output clause.</summary>
public sealed record DmnOutputClause : DmnElement
{
    /// <summary>Optional output name.</summary>
    public string? Name { get; init; }

    /// <summary>Optional type reference as written.</summary>
    public string? TypeRef { get; init; }

    /// <summary>Optional permitted output values.</summary>
    public DmnUnaryTests? OutputValues { get; init; }

    /// <summary>Optional default output expression.</summary>
    public DmnLiteralExpression? DefaultOutputEntry { get; init; }
}
