using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A decision table, retaining explicit hit policy, orientation and ordered content.</summary>
public sealed record DmnDecisionTable : DmnExpression
{
    /// <summary>Hit policy as written, or null when omitted.</summary>
    public string? HitPolicy { get; init; }

    /// <summary>Collect aggregation as written, or null when omitted.</summary>
    public string? Aggregation { get; init; }

    /// <summary>Orientation as written, or null when omitted.</summary>
    public string? PreferredOrientation { get; init; }

    /// <summary>Optional output label.</summary>
    public string? OutputLabel { get; init; }

    /// <summary>Input clauses in order.</summary>
    public ImmutableArray<DmnInputClause> Inputs { get; init; } = [];

    /// <summary>Output clauses in order.</summary>
    public ImmutableArray<DmnOutputClause> Outputs { get; init; } = [];

    /// <summary>Annotation clauses in order.</summary>
    public ImmutableArray<DmnAnnotationClause> Annotations { get; init; } = [];

    /// <summary>Rules in order.</summary>
    public ImmutableArray<DmnDecisionRule> Rules { get; init; } = [];
}
