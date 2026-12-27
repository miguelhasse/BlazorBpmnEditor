using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>One structured fact recorded by a transition.</summary>
/// <param name="Sequence">Session-wide, strictly increasing entry number starting at one.</param>
/// <param name="Transition">The transition that recorded the entry.</param>
/// <param name="Time">The virtual clock when the entry was recorded.</param>
/// <param name="Kind">What the entry records.</param>
public sealed record SimulationJournalEntry(
    long Sequence,
    long Transition,
    DateTimeOffset Time,
    SimulationJournalEntryKind Kind)
{
    /// <summary>The BPMN element involved.</summary>
    public string? ElementId { get; init; }

    /// <summary>The token involved.</summary>
    public long? TokenId { get; init; }

    /// <summary>The execution scope involved.</summary>
    public long? ScopeId { get; init; }

    /// <summary>The activity instance involved.</summary>
    public long? ActivityId { get; init; }

    /// <summary>The event subscription involved.</summary>
    public long? SubscriptionId { get; init; }

    /// <summary>The Sequence Flows involved, in document order.</summary>
    public ImmutableArray<string>? FlowIds { get; init; }

    /// <summary>A short machine-readable qualifier, such as an error code or decision source.</summary>
    public string? Detail { get; init; }

    /// <summary>Variables written, for <see cref="SimulationJournalEntryKind.VariablesChanged"/>.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }
}
