namespace Hasseware.Bpmn.Simulation;

/// <summary>A token positioned at one flow node of one execution scope.</summary>
/// <param name="Id">Session-unique identifier, assigned in creation order.</param>
/// <param name="ScopeId">The execution scope that owns the token.</param>
/// <param name="NodeId">The flow node the token is at.</param>
/// <param name="State">What the token is doing there.</param>
/// <param name="ArrivedVia">The Sequence Flow it arrived by, when it arrived by one.</param>
public sealed record SimulationToken(
    long Id,
    long ScopeId,
    string NodeId,
    SimulationTokenState State,
    string? ArrivedVia = null)
{
    /// <summary>The decision the token waits for when <see cref="State"/> is <see cref="SimulationTokenState.AwaitingDecision"/>.</summary>
    public SimulationPendingDecision? PendingDecision { get; init; }
}
