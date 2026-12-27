using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>The outcome of running a <see cref="SimulationScenario"/>.</summary>
/// <param name="Scenario">The scenario that ran.</param>
/// <param name="Snapshot">The final snapshot.</param>
/// <param name="Transitions">Every recorded transition; replayable with <see cref="SimulationSession.RestoreAsync"/>.</param>
/// <param name="Diagnostics">Compilation diagnostics plus every rejection that stopped the run.</param>
/// <param name="EventsApplied">How many scenario events were applied.</param>
public sealed record SimulationScenarioResult(
    SimulationScenario Scenario,
    SimulationSnapshot Snapshot,
    ImmutableArray<SimulationTransition> Transitions,
    ImmutableArray<SimulationDiagnostic> Diagnostics,
    int EventsApplied)
{
    /// <summary>Gets a value indicating whether the instance ended in the expected status with every event applied.</summary>
    public bool Succeeded => Snapshot.Status == (Scenario.ExpectedStatus ?? SimulationStatus.Completed)
        && EventsApplied == Scenario.Events.Length;

    /// <summary>Gets the journal entries of every transition.</summary>
    public IEnumerable<SimulationJournalEntry> Journal => Transitions.SelectMany(transition => transition.Entries);
}
