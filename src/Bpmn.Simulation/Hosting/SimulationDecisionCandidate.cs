namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>One outgoing Sequence Flow a decision may choose.</summary>
/// <param name="FlowId">The Sequence Flow id.</param>
/// <param name="TargetId">The flow node it leads to.</param>
/// <param name="Name">The flow label, when declared.</param>
/// <param name="Condition">The condition expression, when declared.</param>
/// <param name="IsDefault">Whether it is the source's default flow.</param>
public sealed record SimulationDecisionCandidate(
    string FlowId,
    string TargetId,
    string? Name,
    string? Condition,
    bool IsDefault);
