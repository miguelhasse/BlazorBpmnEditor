using System.Collections.Immutable;

namespace Hasseware.Bpmn.Simulation;

/// <summary>A decision a token is waiting for before it can leave its node.</summary>
/// <param name="Kind">Whether exactly one or at least one flow must be chosen.</param>
/// <param name="CandidateFlowIds">The outgoing Sequence Flows that may be chosen, in document order.</param>
/// <param name="AlwaysTakenFlowIds">Unconditional flows an activity takes regardless of the decision.</param>
public sealed record SimulationPendingDecision(
    SimulationDecisionKind Kind,
    ImmutableArray<string> CandidateFlowIds,
    ImmutableArray<string> AlwaysTakenFlowIds);
