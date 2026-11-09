namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>The decision logic a decision shape can drill down into.</summary>
public enum DmnDiagramDecisionLogicKind
{
    /// <summary>The shape is not a decision, or the decision has no logic.</summary>
    None,
    /// <summary>The decision logic is a decision table.</summary>
    DecisionTable,
    /// <summary>The decision logic is a literal expression.</summary>
    LiteralExpression,
    /// <summary>The decision logic is another boxed expression.</summary>
    Other,
}
