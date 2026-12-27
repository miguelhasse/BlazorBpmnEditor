namespace Hasseware.Bpmn.Simulation;

/// <summary>
/// Bounds that stop a runaway simulation with an explicit fault instead of exhausting memory or
/// looping forever.
/// </summary>
public sealed record SimulationLimits
{
    /// <summary>The default limits.</summary>
    public static SimulationLimits Default { get; } = new();

    /// <summary>The most transitions an instance may perform.</summary>
    public int MaxTransitions { get; init; } = 100_000;

    /// <summary>The most tokens alive at once.</summary>
    public int MaxTokens { get; init; } = 10_000;

    /// <summary>The deepest scope nesting: Sub-Processes, Call Activities and loop bodies.</summary>
    public int MaxScopeDepth { get; init; } = 64;

    /// <summary>The most iterations a single multi-instance or standard-loop activity may run.</summary>
    public int MaxIterations { get; init; } = 10_000;
}
