using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation;

/// <summary>What a command did.</summary>
/// <param name="Accepted">Whether the command applied. A rejected command records no transition.</param>
/// <param name="Snapshot">The current snapshot after the command.</param>
/// <param name="Transitions">The transitions the command recorded, in order.</param>
/// <param name="Diagnostics">Why the command was rejected, when it was.</param>
public sealed record SimulationCommandResult(
    bool Accepted,
    SimulationSnapshot Snapshot,
    ImmutableArray<SimulationTransition> Transitions,
    ImmutableArray<SimulationDiagnostic> Diagnostics)
{
    /// <summary>Every journal entry the command recorded, in order.</summary>
    public IEnumerable<SimulationJournalEntry> Entries => Transitions.SelectMany(transition => transition.Entries);
}
