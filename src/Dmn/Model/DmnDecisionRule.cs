using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision-table rule and its ordered cells.</summary>
public sealed record DmnDecisionRule : DmnElement
{
    /// <summary>Unary-test input entries.</summary>
    public ImmutableArray<DmnUnaryTests> InputEntries { get; init; } = [];

    /// <summary>Literal-expression output entries.</summary>
    public ImmutableArray<DmnLiteralExpression> OutputEntries { get; init; } = [];

    /// <summary>Annotation entries.</summary>
    public ImmutableArray<DmnRuleAnnotation> AnnotationEntries { get; init; } = [];
}
