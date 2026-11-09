namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Identifies the syntax requested from an expression validator.</summary>
public enum DmnExpressionKind
{
    /// <summary>A FEEL expression, including a decision-table input or output expression.</summary>
    Expression,

    /// <summary>A unary-test expression, such as a decision-table input entry.</summary>
    UnaryTests,
}
