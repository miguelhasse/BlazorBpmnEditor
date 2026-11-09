namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>Decision logic or an expression in a decision table.</summary>
public abstract record DmnExpression : DmnElement
{
    /// <summary>Optional type reference, retaining its original lexical value.</summary>
    public string? TypeRef { get; init; }
}
