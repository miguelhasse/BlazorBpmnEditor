namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Supported decision logic forms that may be explicitly authored.</summary>
public enum DmnDecisionLogicKind
{
    /// <summary>No decision logic.</summary>
    None,

    /// <summary>A literal expression.</summary>
    LiteralExpression,

    /// <summary>A decision table.</summary>
    DecisionTable,
}
