namespace Hasseware.Bpmn.Simulation;

/// <summary>A live activity instance.</summary>
/// <param name="Id">Session-unique identifier, assigned in creation order.</param>
/// <param name="ScopeId">The scope the activity executes in.</param>
/// <param name="NodeId">The activity's flow node.</param>
/// <param name="TokenId">The token held while the activity runs.</param>
/// <param name="State">Whether it is executing or waiting on the host.</param>
public sealed record SimulationActivityInstance(
    long Id,
    long ScopeId,
    string NodeId,
    long TokenId,
    SimulationActivityState State)
{
    /// <summary>The child scope of a Sub-Process, Call Activity or loop body, when there is one.</summary>
    public long? ChildScopeId { get; init; }

    /// <summary>Loop bookkeeping, when this instance is a multi-instance or standard-loop body.</summary>
    public SimulationLoopState? Loop { get; init; }
}
