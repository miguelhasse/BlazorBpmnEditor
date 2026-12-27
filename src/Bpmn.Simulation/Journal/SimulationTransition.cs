using System.Collections.Immutable;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>
/// One recorded transition: its cause, the host answers it consumed, and what it did.
/// </summary>
/// <remarks>
/// The input and host responses are everything needed to apply the transition again to the
/// snapshot before it. Replay and seek rely on that rather than on reversing operations.
/// </remarks>
/// <param name="Number">The transition number, starting at one and strictly increasing.</param>
/// <param name="Input">What caused it.</param>
/// <param name="HostResponses">Host answers consumed, in the order they were requested.</param>
/// <param name="Entries">What it did, in order.</param>
/// <param name="Status">The instance status after it.</param>
public sealed record SimulationTransition(
    long Number,
    SimulationInput Input,
    ImmutableArray<SimulationHostResponse> HostResponses,
    ImmutableArray<SimulationJournalEntry> Entries,
    SimulationStatus Status);
