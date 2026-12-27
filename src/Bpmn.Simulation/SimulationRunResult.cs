namespace Hasseware.Bpmn.Simulation;

/// <summary>What a run did and why it stopped.</summary>
/// <param name="StopReason">Why the run returned.</param>
/// <param name="Snapshot">The snapshot it stopped at.</param>
/// <param name="TransitionsExecuted">How many transitions it recorded.</param>
public sealed record SimulationRunResult(
    SimulationStopReason StopReason,
    SimulationSnapshot Snapshot,
    int TransitionsExecuted);
