namespace Hasseware.Bpmn.Simulation;

/// <summary>The outcome of re-executing every recorded transition from the beginning.</summary>
/// <param name="IsEquivalent">Whether every replayed transition recorded exactly the original journal entries and status.</param>
/// <param name="Snapshot">The snapshot the replay reached.</param>
/// <param name="TransitionsReplayed">How many transitions were replayed.</param>
/// <param name="FirstDivergence">The first transition that differed, when one did.</param>
public sealed record SimulationReplayResult(
    bool IsEquivalent,
    SimulationSnapshot Snapshot,
    long TransitionsReplayed,
    long? FirstDivergence = null);
