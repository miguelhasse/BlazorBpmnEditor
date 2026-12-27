namespace Hasseware.Bpmn.Simulation;

/// <summary>One scheduled unit of work. The agenda is first-in, first-out.</summary>
/// <param name="Kind">Whether the token arrives at or leaves its node.</param>
/// <param name="TokenId">The token the work moves.</param>
public sealed record SimulationWorkItem(SimulationWorkKind Kind, long TokenId);
